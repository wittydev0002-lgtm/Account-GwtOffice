Imports System.Collections.Generic
Imports System.IO
Imports System.Net
Imports System.Security.Cryptography
Imports System.Text
Imports System.Threading
Imports System.Web.Script.Serialization

''' <summary>
''' The small web server behind the mobile job sheet page. It serves one page and a handful of data calls,
''' all of which need a login with the user's Light8 name and password.
''' </summary>
Public Class MobileServer

    Private Class Session
        Public User As MobileDb.MobileUser
        Public LastUsed As Date
    End Class

    Private Class Attempts
        Public Count As Integer
        Public Since As Date
    End Class

    Private Const CookieName As String = "l8m"
    Private Const MaxBody As Integer = 12 * 1024 * 1024
    Private Shared ReadOnly SessionLife As TimeSpan = TimeSpan.FromHours(12)
    Private Const MaxAttempts As Integer = 5
    Private Shared ReadOnly LockTime As TimeSpan = TimeSpan.FromMinutes(5)

    Private listener As HttpListener
    Private ReadOnly sessions As New Dictionary(Of String, Session)
    Private ReadOnly failed As New Dictionary(Of String, Attempts)(StringComparer.OrdinalIgnoreCase)
    Private ReadOnly gate As New Object()
    Private ReadOnly page As Byte()

    Public Event Message(ByVal text As String)

    ''' <summary>The address the server listens on, for example http://+:8085/ (all addresses) or http://localhost:8085/.</summary>
    Public Property Prefix As String = ""

    Public ReadOnly Property IsRunning As Boolean
        Get
            Return listener IsNot Nothing AndAlso listener.IsListening
        End Get
    End Property

    Public Sub New()
        Using stream As Stream = GetType(MobileServer).Assembly.GetManifestResourceStream("Light8Mobile.mobile.html")
            If stream Is Nothing Then Throw New InvalidOperationException("The mobile page is missing from the program.")
            Using reader As New StreamReader(stream, Encoding.UTF8)
                page = Encoding.UTF8.GetBytes(reader.ReadToEnd())
            End Using
        End Using
    End Sub

    ''' <summary>Starts listening. Throws HttpListenerException (error 5) when Windows does not allow this address yet.</summary>
    Public Sub Start(ByVal listenPrefix As String)
        [Stop]()
        Dim l As New HttpListener()
        l.Prefixes.Add(listenPrefix)
        l.Start()
        listener = l
        Prefix = listenPrefix
        l.BeginGetContext(AddressOf OnContext, l)
    End Sub

    Public Sub [Stop]()
        Dim l As HttpListener = listener
        listener = Nothing
        If l IsNot Nothing Then
            Try
                l.Close()
            Catch ex As Exception
            End Try
        End If
        SyncLock gate
            sessions.Clear()
        End SyncLock
    End Sub

    Private Sub OnContext(ByVal result As IAsyncResult)
        Dim l As HttpListener = DirectCast(result.AsyncState, HttpListener)
        Dim context As HttpListenerContext = Nothing
        Try
            context = l.EndGetContext(result)
        Catch ex As Exception
            Exit Sub        ' the server was stopped
        End Try
        Try
            l.BeginGetContext(AddressOf OnContext, l)
        Catch ex As Exception
        End Try
        Try
            Handle(context)
        Catch ex As Exception
            Try
                context.Response.Abort()
            Catch
            End Try
        End Try
    End Sub

#Region "Requests"

    Private Sub Handle(ByVal context As HttpListenerContext)
        Dim request As HttpListenerRequest = context.Request
        Dim response As HttpListenerResponse = context.Response
        response.Headers("X-Content-Type-Options") = "nosniff"
        response.Headers("X-Frame-Options") = "DENY"
        response.Headers("Referrer-Policy") = "no-referrer"
        response.Headers("Cache-Control") = "no-store"
        Dim path As String = request.Url.AbsolutePath.ToLowerInvariant()
        Try
            If request.HttpMethod = "GET" AndAlso (path = "/" OrElse path = "/index.html") Then
                response.Headers("Content-Security-Policy") = "default-src 'self'; img-src 'self' data: blob:; style-src 'unsafe-inline'; script-src 'unsafe-inline'; frame-ancestors 'none'"
                Send(response, 200, "text/html; charset=utf-8", page)
                Exit Sub
            End If
            If path = "/favicon.ico" Then
                Send(response, 204, "image/x-icon", New Byte() {})
                Exit Sub
            End If

            If path = "/api/login" AndAlso request.HttpMethod = "POST" Then
                Login(context)
                Exit Sub
            End If

            ' Everything below needs a login.
            Dim token As String = ""
            Dim user As MobileDb.MobileUser = CurrentUser(request, token)
            If user Is Nothing Then
                SendJson(response, 401, Fail("Please log in."))
                Exit Sub
            End If

            If request.HttpMethod = "GET" Then
                Select Case path
                    Case "/api/me"
                        SendJson(response, 200, Ok("user", user.Name, "technician", user.IsTechnician))
                    Case "/api/jobs"
                        SendJson(response, 200, Ok("jobs", MobileDb.JobList(user)))
                    Case "/api/job"
                        SendJson(response, 200, Ok("job", MobileDb.JobDetail(user, QueryInt(request, "n"))))
                    Case "/photo"
                        Dim bytes As Byte() = MobileDb.PhotoBytes(user, QueryInt(request, "n"), QueryInt(request, "id"), request.QueryString("thumb") = "1")
                        If bytes Is Nothing Then Send(response, 404, "text/plain", Encoding.UTF8.GetBytes("not found")) Else Send(response, 200, "image/jpeg", bytes)
                    Case "/signature"
                        Dim bytes As Byte() = MobileDb.SignatureBytes(user, QueryInt(request, "n"))
                        If bytes Is Nothing Then Send(response, 404, "text/plain", Encoding.UTF8.GetBytes("not found")) Else Send(response, 200, "image/png", bytes)
                    Case Else
                        Send(response, 404, "text/plain", Encoding.UTF8.GetBytes("not found"))
                End Select
                Exit Sub
            End If

            If request.HttpMethod <> "POST" Then
                Send(response, 405, "text/plain", Encoding.UTF8.GetBytes("method not allowed"))
                Exit Sub
            End If
            ' A page of another site cannot add this header, so it cannot make a logged-in phone change data.
            If request.Headers("X-Requested-With") <> "l8m" Then
                SendJson(response, 403, Fail("The request was refused."))
                Exit Sub
            End If

            Dim data As Dictionary(Of String, Object) = ReadJson(request)
            Dim jobNumber As Integer = DataInt(data, "n")
            Select Case path
                Case "/api/logout"
                    SyncLock gate
                        sessions.Remove(token)
                    End SyncLock
                    response.Headers.Add("Set-Cookie", CookieName & "=; Path=/; Max-Age=0; HttpOnly; SameSite=Strict")
                    SendJson(response, 200, Ok())
                Case "/api/job/save"
                    Dim action As String = Convert.ToString(If(data.ContainsKey("action"), data("action"), ""))
                    If action <> "" AndAlso action <> "start" AndAlso action <> "complete" Then action = ""
                    MobileDb.SaveJob(user, jobNumber, data, action)
                    SendJson(response, 200, Ok("job", MobileDb.JobDetail(user, jobNumber)))
                    If action <> "" Then RaiseEvent Message(user.Name & ": job sheet " & jobNumber & If(action = "start", " started", " completed"))
                Case "/api/photo/add"
                    Dim id As Integer = MobileDb.AddPhoto(user, jobNumber, DataBytes(data, "data"), DataText(data, "caption"))
                    SendJson(response, 200, Ok("id", id))
                    RaiseEvent Message(user.Name & ": photo added to job sheet " & jobNumber)
                Case "/api/photo/delete"
                    MobileDb.DeletePhoto(user, jobNumber, DataInt(data, "id"))
                    SendJson(response, 200, Ok())
                Case "/api/photo/caption"
                    MobileDb.SetCaption(user, jobNumber, DataInt(data, "id"), DataText(data, "caption"))
                    SendJson(response, 200, Ok())
                Case "/api/signature/save"
                    MobileDb.SaveSignature(user, jobNumber, DataBytes(data, "data"), DataText(data, "name"))
                    SendJson(response, 200, Ok())
                    RaiseEvent Message(user.Name & ": job sheet " & jobNumber & " signed by " & DataText(data, "name"))
                Case "/api/signature/clear"
                    MobileDb.ClearSignature(user, jobNumber)
                    SendJson(response, 200, Ok())
                Case Else
                    Send(response, 404, "text/plain", Encoding.UTF8.GetBytes("not found"))
            End Select

        Catch ex As MobileDb.UserException
            SendJson(response, 400, Fail(ex.Message))
        Catch ex As Exception
            ' Details stay on the server; the phone gets a plain message.
            RaiseEvent Message("Error on " & path & ": " & ex.Message)
            SendJson(response, 500, Fail("Something went wrong on the server. Please try again."))
        End Try
    End Sub

    Private Sub Login(ByVal context As HttpListenerContext)
        Dim request As HttpListenerRequest = context.Request
        Dim response As HttpListenerResponse = context.Response
        Dim data As Dictionary(Of String, Object) = ReadJson(request)
        Dim name As String = DataText(data, "user").Trim()
        Dim password As String = DataText(data, "password")
        Dim address As String = If(request.RemoteEndPoint Is Nothing, "", request.RemoteEndPoint.Address.ToString())
        Dim keys As String() = {"u:" & name, "a:" & address}

        ' After five wrong passwords the name (and the phone's address) must wait five minutes.
        SyncLock gate
            For Each key As String In keys
                If failed.ContainsKey(key) Then
                    Dim attempt As Attempts = failed(key)
                    If Date.UtcNow - attempt.Since > LockTime Then
                        failed.Remove(key)
                    ElseIf attempt.Count >= MaxAttempts Then
                        SendJson(response, 429, Fail("Too many wrong passwords. Please wait 5 minutes and try again."))
                        Exit Sub
                    End If
                End If
            Next
        End SyncLock

        Dim user As MobileDb.MobileUser = If(name = "" OrElse name.Length > 150 OrElse password.Length > 200, Nothing, MobileDb.CheckLogin(name, password))
        If user Is Nothing Then
            SyncLock gate
                For Each key As String In keys
                    If Not failed.ContainsKey(key) Then failed(key) = New Attempts() With {.Since = Date.UtcNow}
                    failed(key).Count += 1
                Next
            End SyncLock
            RaiseEvent Message("Wrong login for '" & If(name.Length > 40, name.Substring(0, 40), name) & "' from " & address)
            SendJson(response, 401, Fail("The user name or password is not correct."))
            Exit Sub
        End If

        Dim bytes(31) As Byte
        Using random As RandomNumberGenerator = RandomNumberGenerator.Create()
            random.GetBytes(bytes)
        End Using
        Dim token As String = BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant()
        SyncLock gate
            failed.Remove(keys(0))
            ' forget sessions that are no longer used
            Dim old As New List(Of String)
            For Each pair As KeyValuePair(Of String, Session) In sessions
                If Date.UtcNow - pair.Value.LastUsed > SessionLife Then old.Add(pair.Key)
            Next
            For Each key As String In old
                sessions.Remove(key)
            Next
            sessions(token) = New Session() With {.User = user, .LastUsed = Date.UtcNow}
        End SyncLock
        response.Headers.Add("Set-Cookie", CookieName & "=" & token & "; Path=/; HttpOnly; SameSite=Strict" & If(request.IsSecureConnection, "; Secure", ""))
        RaiseEvent Message(user.Name & " logged in from " & address)
        SendJson(response, 200, Ok("user", user.Name, "technician", user.IsTechnician))
    End Sub

    Private Function CurrentUser(ByVal request As HttpListenerRequest, ByRef token As String) As MobileDb.MobileUser
        Dim cookie As Cookie = request.Cookies(CookieName)
        If cookie Is Nothing OrElse String.IsNullOrEmpty(cookie.Value) Then Return Nothing
        SyncLock gate
            Dim session As Session = Nothing
            If Not sessions.TryGetValue(cookie.Value, session) Then Return Nothing
            If Date.UtcNow - session.LastUsed > SessionLife Then
                sessions.Remove(cookie.Value)
                Return Nothing
            End If
            session.LastUsed = Date.UtcNow
            token = cookie.Value
            Return session.User
        End SyncLock
    End Function

#End Region

#Region "Helpers"

    Private Shared Function NewSerializer() As JavaScriptSerializer
        Return New JavaScriptSerializer() With {.MaxJsonLength = MaxBody * 2}
    End Function

    Private Shared Function ReadJson(ByVal request As HttpListenerRequest) As Dictionary(Of String, Object)
        If request.ContentLength64 > MaxBody Then Throw New MobileDb.UserException("That is too much to send at once. A photo may be at most about 8 MB.")
        Dim buffer As New MemoryStream()
        Dim chunk(65535) As Byte
        Dim read As Integer
        Do
            read = request.InputStream.Read(chunk, 0, chunk.Length)
            If read <= 0 Then Exit Do
            buffer.Write(chunk, 0, read)
            If buffer.Length > MaxBody Then Throw New MobileDb.UserException("That is too much to send at once. A photo may be at most about 8 MB.")
        Loop
        Dim text As String = Encoding.UTF8.GetString(buffer.ToArray())
        If text.Trim() = "" Then Return New Dictionary(Of String, Object)
        Try
            Dim data As Dictionary(Of String, Object) = TryCast(NewSerializer().DeserializeObject(text), Dictionary(Of String, Object))
            Return If(data, New Dictionary(Of String, Object))
        Catch ex As Exception
            Throw New MobileDb.UserException("The request could not be read.")
        End Try
    End Function

    Private Shared Function DataText(ByVal data As Dictionary(Of String, Object), ByVal name As String) As String
        If Not data.ContainsKey(name) OrElse data(name) Is Nothing Then Return ""
        Return Convert.ToString(data(name), Globalization.CultureInfo.InvariantCulture)
    End Function

    Private Shared Function DataInt(ByVal data As Dictionary(Of String, Object), ByVal name As String) As Integer
        Dim value As Integer
        Integer.TryParse(DataText(data, name), value)
        Return value
    End Function

    ''' <summary>A picture sent as base64 text, with or without the "data:image/...;base64," start.</summary>
    Private Shared Function DataBytes(ByVal data As Dictionary(Of String, Object), ByVal name As String) As Byte()
        Dim text As String = DataText(data, name)
        Dim comma As Integer = text.IndexOf(","c)
        If text.StartsWith("data:", StringComparison.OrdinalIgnoreCase) AndAlso comma > 0 Then text = text.Substring(comma + 1)
        Try
            Dim bytes As Byte() = Convert.FromBase64String(text)
            If bytes.Length = 0 Then Throw New FormatException()
            Return bytes
        Catch ex As FormatException
            Throw New MobileDb.UserException("The picture could not be read.")
        End Try
    End Function

    Private Shared Function QueryInt(ByVal request As HttpListenerRequest, ByVal name As String) As Integer
        Dim value As Integer
        Integer.TryParse(request.QueryString(name), value)
        Return value
    End Function

    Private Shared Function Ok(ByVal ParamArray pairs As Object()) As Dictionary(Of String, Object)
        Dim result As New Dictionary(Of String, Object)
        result("ok") = True
        For i As Integer = 0 To pairs.Length - 2 Step 2
            result(Convert.ToString(pairs(i))) = pairs(i + 1)
        Next
        Return result
    End Function

    Private Shared Function Fail(ByVal message As String) As Dictionary(Of String, Object)
        Dim result As New Dictionary(Of String, Object)
        result("ok") = False
        result("error") = message
        Return result
    End Function

    Private Shared Sub SendJson(ByVal response As HttpListenerResponse, ByVal status As Integer, ByVal data As Object)
        Send(response, status, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(NewSerializer().Serialize(data)))
    End Sub

    Private Shared Sub Send(ByVal response As HttpListenerResponse, ByVal status As Integer, ByVal contentType As String, ByVal body As Byte())
        response.StatusCode = status
        response.ContentType = contentType
        response.ContentLength64 = body.Length
        If body.Length > 0 Then response.OutputStream.Write(body, 0, body.Length)
        response.OutputStream.Close()
    End Sub

#End Region

End Class
