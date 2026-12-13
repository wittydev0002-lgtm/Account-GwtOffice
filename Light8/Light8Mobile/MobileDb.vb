Imports System.Data.OleDb
Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Drawing.Imaging
Imports System.IO
Imports System.Security.Cryptography
Imports System.Text

''' <summary>
''' Database access of the mobile job sheet page. It uses the same database connection as the desktop program
''' (Data\ActiveConnection.txt) and the same tables, so what a technician saves on the phone is on the office screens at once.
''' Every request opens its own connection; all values are passed as parameters.
''' </summary>
Public Module MobileDb

    Public Const LevelTechnician As String = "Technician"
    Public Const StatusNew As String = "New"
    Public Const StatusAssigned As String = "Assigned"
    Public Const StatusInProgress As String = "In progress"
    Public Const StatusCompleted As String = "Completed"
    Public Const MaxPhotos As Integer = 5

    Private Const ProtectedPrefix As String = "gti1:"
    Private ReadOnly Entropy As Byte() = Encoding.UTF8.GetBytes("GTI.Light8.Connection")
    Private connectionString As String = ""

    ''' <summary>A problem the user can do something about; its text is shown on the phone.</summary>
    Public Class UserException
        Inherits Exception
        Public Sub New(ByVal message As String)
            MyBase.New(message)
        End Sub
    End Class

#Region "Connection"

    ''' <summary>Reads the connection the desktop program uses. Returns the name of the database.</summary>
    Public Function LoadConnection(ByVal dataFolder As String) As String
        Dim file As String = Path.Combine(dataFolder, "ActiveConnection.txt")
        If Not System.IO.File.Exists(file) Then
            Throw New UserException("No database connection was found." & vbCrLf & "Start Light8 on this computer, connect it to the database once, then start this program again.")
        End If
        Dim stored As String = ""
        For Each line As String In System.IO.File.ReadAllLines(file)
            If line.Trim() <> "" Then
                stored = line.Trim()
                Exit For
            End If
        Next
        If stored = "" Then Throw New UserException("The saved database connection is empty. Connect Light8 to the database first.")
        If stored.StartsWith(ProtectedPrefix, StringComparison.OrdinalIgnoreCase) Then
            Try
                Dim data As Byte() = Convert.FromBase64String(stored.Substring(ProtectedPrefix.Length))
                stored = Encoding.UTF8.GetString(ProtectedData.Unprotect(data, Entropy, DataProtectionScope.LocalMachine))
            Catch ex As Exception
                Throw New UserException("The saved database connection cannot be read on this computer." & vbCrLf _
                    & "Open Light8 here and enter the connection again under 'Database connection'.")
            End Try
        End If
        connectionString = stored
        Using cnn As OleDbConnection = Open()
            If CInt(Scalar(cnn, Nothing, "SELECT COUNT(*) FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'GtiJobSheets'")) = 0 Then
                Throw New UserException("This database has no job sheets yet." & vbCrLf & "Log in to Light8 (Milestone 3 version or later) once; that adds them.")
            End If
            Return cnn.Database
        End Using
    End Function

    Public Function Open() As OleDbConnection
        Dim cnn As New OleDbConnection(connectionString)
        cnn.Open()
        Return cnn
    End Function

    Private Function Command(ByVal cnn As OleDbConnection, ByVal transaction As OleDbTransaction, ByVal sql As String, ByVal args As Object()) As OleDbCommand
        Dim cmd As New OleDbCommand(sql, cnn, transaction)
        If args IsNot Nothing Then
            For Each arg As Object In args
                If TypeOf arg Is Byte() Then
                    Dim bytes As Byte() = DirectCast(arg, Byte())
                    cmd.Parameters.Add("?", OleDbType.LongVarBinary, Math.Max(1, bytes.Length)).Value = bytes
                ElseIf TypeOf arg Is String AndAlso DirectCast(arg, String).Length > 2000 Then
                    cmd.Parameters.Add("?", OleDbType.LongVarWChar, DirectCast(arg, String).Length).Value = arg
                Else
                    cmd.Parameters.AddWithValue("?", If(arg, DBNull.Value))
                End If
            Next
        End If
        Return cmd
    End Function

    Public Function Scalar(ByVal cnn As OleDbConnection, ByVal transaction As OleDbTransaction, ByVal sql As String, ByVal ParamArray args As Object()) As Object
        Using cmd As OleDbCommand = Command(cnn, transaction, sql, args)
            Return cmd.ExecuteScalar()
        End Using
    End Function

    Public Function Run(ByVal cnn As OleDbConnection, ByVal transaction As OleDbTransaction, ByVal sql As String, ByVal ParamArray args As Object()) As Integer
        Using cmd As OleDbCommand = Command(cnn, transaction, sql, args)
            Return cmd.ExecuteNonQuery()
        End Using
    End Function

    Public Function Table(ByVal cnn As OleDbConnection, ByVal transaction As OleDbTransaction, ByVal sql As String, ByVal ParamArray args As Object()) As DataTable
        Dim result As New DataTable()
        Using cmd As OleDbCommand = Command(cnn, transaction, sql, args)
            Using adapter As New OleDbDataAdapter(cmd)
                adapter.Fill(result)
            End Using
        End Using
        Return result
    End Function

    Private Function Text(ByVal value As Object) As String
        If value Is Nothing OrElse IsDBNull(value) Then Return ""
        Return Convert.ToString(value)
    End Function

    Private Function Number(ByVal value As Object) As Double
        If value Is Nothing OrElse IsDBNull(value) Then Return 0
        Dim result As Double
        If Double.TryParse(Convert.ToString(value), result) Then Return result
        Return 0
    End Function

    Private Function DateText(ByVal value As Object, ByVal format As String) As String
        If value Is Nothing OrElse IsDBNull(value) Then Return ""
        Return CDate(value).ToString(format)
    End Function

#End Region

#Region "Users"

    Public Class MobileUser
        Public Name As String = ""
        Public Level As String = ""
        Public ReadOnly Property IsTechnician As Boolean
            Get
                Return Level = LevelTechnician
            End Get
        End Property
    End Class

    ''' <summary>The desktop program stores the password as the MD5 text of what was typed.</summary>
    Private Function PasswordHash(ByVal password As String) As String
        Using md5 As MD5 = MD5.Create()
            Dim sb As New StringBuilder()
            For Each b As Byte In md5.ComputeHash(Encoding.UTF8.GetBytes(password))
                sb.Append(b.ToString("x2"))
            Next
            Return sb.ToString()
        End Using
    End Function

    ''' <summary>Checks a login. Returns nothing when the name or password is wrong.</summary>
    Public Function CheckLogin(ByVal userName As String, ByVal password As String) As MobileUser
        If String.IsNullOrEmpty(userName) OrElse password Is Nothing Then Return Nothing
        Using cnn As OleDbConnection = Open()
            Dim found As DataTable = Table(cnn, Nothing, "SELECT UserName, UserPassword, UserLevel, AccessLevel FROM Users WHERE UserName = ?", userName.Trim())
            If found.Rows.Count <> 1 Then Return Nothing
            Dim stored As String = Text(found.Rows(0)("UserPassword"))
            If stored = "" OrElse Not String.Equals(stored, PasswordHash(password.Trim()), StringComparison.OrdinalIgnoreCase) Then Return Nothing
            Dim user As New MobileUser()
            user.Name = Text(found.Rows(0)("UserName"))
            user.Level = Text(found.Rows(0)("AccessLevel")).Trim()
            If user.Level = "" Then
                ' Older user record: same mapping as the desktop program
                Select Case Text(found.Rows(0)("UserLevel")).Trim().ToUpperInvariant()
                    Case "ADMINISTRATOR" : user.Level = "Level 3 - Owner"
                    Case "MANAGER" : user.Level = "Level 2 - Office Manager"
                End Select
            End If
            Return user
        End Using
    End Function

#End Region

#Region "Job sheets"

    ''' <summary>
    ''' The job sheets of a technician; office users see the job sheets of everybody.
    ''' Open job sheets come first. Completed job sheets stay listed (and can still be corrected) until the office has reviewed them.
    ''' </summary>
    Public Function JobList(ByVal user As MobileUser) As List(Of Dictionary(Of String, Object))
        Dim result As New List(Of Dictionary(Of String, Object))
        Using cnn As OleDbConnection = Open()
            Dim sql As String = "SELECT JobNumber, JobDate, ScheduledDate, CustomerName, SiteName, SiteAddress, JobType, Technician, Status FROM GtiJobSheets " _
                & "WHERE Status IN (?, ?, ?, ?) "
            Dim order As String = "ORDER BY CASE WHEN Status = ? THEN 0 WHEN Status = ? THEN 2 ELSE 1 END, ISNULL(ScheduledDate, JobDate), JobNumber"
            Dim rows As DataTable
            If user.IsTechnician Then
                rows = Table(cnn, Nothing, sql & "AND Technician = ? AND Status <> ? " & order,
                    StatusNew, StatusAssigned, StatusInProgress, StatusCompleted, user.Name, StatusNew, StatusInProgress, StatusCompleted)
            Else
                rows = Table(cnn, Nothing, sql & order,
                    StatusNew, StatusAssigned, StatusInProgress, StatusCompleted, StatusInProgress, StatusCompleted)
            End If
            For Each row As DataRow In rows.Rows
                Dim item As New Dictionary(Of String, Object)
                item("n") = CInt(row("JobNumber"))
                item("date") = DateText(row("JobDate"), "dd-MM-yyyy")
                item("scheduled") = DateText(row("ScheduledDate"), "dd-MM-yyyy")
                item("customer") = Text(row("CustomerName"))
                item("site") = Text(row("SiteName"))
                item("address") = Text(row("SiteAddress"))
                item("type") = Text(row("JobType"))
                item("technician") = Text(row("Technician"))
                item("status") = Text(row("Status"))
                result.Add(item)
            Next
        End Using
        Return result
    End Function

    ''' <summary>Reads the header of a job sheet the user may see. Throws when it does not exist or belongs to somebody else.</summary>
    Private Function JobRow(ByVal cnn As OleDbConnection, ByVal transaction As OleDbTransaction, ByVal user As MobileUser, ByVal jobNumber As Integer) As DataRow
        Dim rows As DataTable = Table(cnn, transaction, "SELECT JobNumber, JobDate, ScheduledDate, CustomerName, ProjectNumber, SiteName, SiteAddress, ContactName, ContactPhone, " _
            & "JobType, Description, Technician, Status, WorkDone, Notes, StartedOn, CompletedOn, Latitude, Longitude, LocationText, SignedBy, SignedOn, " _
            & "CASE WHEN Signature IS NULL THEN 0 ELSE 1 END AS HasSignature FROM GtiJobSheets WHERE JobNumber = ? AND Status <> 'Deleted'", jobNumber)
        If rows.Rows.Count = 0 Then Throw New UserException("Job sheet " & jobNumber & " was not found.")
        Dim row As DataRow = rows.Rows(0)
        If user.IsTechnician AndAlso Not String.Equals(Text(row("Technician")), user.Name, StringComparison.OrdinalIgnoreCase) Then
            Throw New UserException("Job sheet " & jobNumber & " is not assigned to you.")
        End If
        Return row
    End Function

    ''' <summary>A job sheet can be changed on the phone, also after it is completed, until the office has reviewed it.</summary>
    Private Function CanChange(ByVal status As String) As Boolean
        Return status = StatusNew OrElse status = StatusAssigned OrElse status = StatusInProgress OrElse status = StatusCompleted
    End Function

    Private Sub RequireOpen(ByVal row As DataRow)
        Dim status As String = Text(row("Status"))
        If Not CanChange(status) Then
            Throw New UserException("Job sheet " & Text(row("JobNumber")) & " is " & status.ToLower() & " and can no longer be changed here. Ask the office if something must be corrected.")
        End If
    End Sub

    Public Function JobDetail(ByVal user As MobileUser, ByVal jobNumber As Integer) As Dictionary(Of String, Object)
        Using cnn As OleDbConnection = Open()
            Dim row As DataRow = JobRow(cnn, Nothing, user, jobNumber)
            Dim job As New Dictionary(Of String, Object)
            job("n") = jobNumber
            job("date") = DateText(row("JobDate"), "dd-MM-yyyy")
            job("scheduled") = DateText(row("ScheduledDate"), "dd-MM-yyyy")
            job("customer") = Text(row("CustomerName"))
            Dim projectNumber As Integer = CInt(Number(row("ProjectNumber")))
            job("project") = If(projectNumber > 0, projectNumber & " - " & Text(Scalar(cnn, Nothing, "SELECT ContractName FROM ProjectsMain WHERE ContractNumber = ?", projectNumber)), "")
            job("site") = Text(row("SiteName"))
            job("address") = Text(row("SiteAddress"))
            job("contact") = Text(row("ContactName"))
            job("phone") = Text(row("ContactPhone"))
            job("type") = Text(row("JobType"))
            job("description") = Text(row("Description"))
            job("technician") = Text(row("Technician"))
            job("status") = Text(row("Status"))
            job("workDone") = Text(row("WorkDone"))
            job("notes") = Text(row("Notes"))
            job("started") = DateText(row("StartedOn"), "dd-MM-yyyy HH:mm")
            job("completed") = DateText(row("CompletedOn"), "dd-MM-yyyy HH:mm")
            job("location") = Text(row("LocationText"))
            job("lat") = If(IsDBNull(row("Latitude")), Nothing, CObj(CDbl(row("Latitude"))))
            job("lng") = If(IsDBNull(row("Longitude")), Nothing, CObj(CDbl(row("Longitude"))))
            job("signedBy") = Text(row("SignedBy"))
            job("signedOn") = DateText(row("SignedOn"), "dd-MM-yyyy HH:mm")
            job("hasSignature") = CInt(row("HasSignature")) = 1
            Dim status As String = Text(row("Status"))
            job("canEdit") = CanChange(status)

            Dim labour As New List(Of Dictionary(Of String, Object))
            For Each l As DataRow In Table(cnn, Nothing, "SELECT WorkDate, Person, Hours, Notes FROM GtiJobLabour WHERE JobNumber = ? ORDER BY LabourId", jobNumber).Rows
                Dim item As New Dictionary(Of String, Object)
                item("date") = DateText(l("WorkDate"), "yyyy-MM-dd")
                item("person") = Text(l("Person"))
                item("hours") = Number(l("Hours"))
                item("notes") = Text(l("Notes"))
                labour.Add(item)
            Next
            job("labour") = labour

            Dim materials As New List(Of Dictionary(Of String, Object))
            For Each m As DataRow In Table(cnn, Nothing, "SELECT Description, Quantity, Unit, Notes FROM GtiJobMaterials WHERE JobNumber = ? ORDER BY MaterialId", jobNumber).Rows
                Dim item As New Dictionary(Of String, Object)
                item("description") = Text(m("Description"))
                item("quantity") = Number(m("Quantity"))
                item("unit") = Text(m("Unit"))
                item("notes") = Text(m("Notes"))
                materials.Add(item)
            Next
            job("materials") = materials

            Dim photos As New List(Of Dictionary(Of String, Object))
            For Each p As DataRow In Table(cnn, Nothing, "SELECT PhotoId, Caption FROM GtiJobPhotos WHERE JobNumber = ? ORDER BY PhotoId", jobNumber).Rows
                Dim item As New Dictionary(Of String, Object)
                item("id") = CInt(p("PhotoId"))
                item("caption") = Text(p("Caption"))
                photos.Add(item)
            Next
            job("photos") = photos
            job("maxPhotos") = MaxPhotos

            ' Names offered for the labour lines: employees first, then the users of the program
            Dim people As New List(Of String)
            Try
                For Each e As DataRow In Table(cnn, Nothing, "SELECT LTRIM(RTRIM(ISNULL(FirstName, '') + ' ' + ISNULL(LastName, ''))) FROM EmployeeMaster " _
                        & "WHERE ISNULL(Status, 'ACTIVE') <> 'DISCHARGED' ORDER BY FirstName, LastName").Rows
                    If Text(e(0)).Trim() <> "" AndAlso Not people.Contains(Text(e(0)).Trim()) Then people.Add(Text(e(0)).Trim())
                Next
            Catch ex As Exception
                ' no employee table: the user names are enough
            End Try
            For Each u As DataRow In Table(cnn, Nothing, "SELECT UserName FROM Users ORDER BY UserName").Rows
                If Not people.Contains(Text(u(0))) Then people.Add(Text(u(0)))
            Next
            job("people") = people
            Return job
        End Using
    End Function

    Private Function Field(ByVal data As Dictionary(Of String, Object), ByVal name As String) As String
        If data Is Nothing OrElse Not data.ContainsKey(name) OrElse data(name) Is Nothing Then Return ""
        Return Convert.ToString(data(name), Globalization.CultureInfo.InvariantCulture)
    End Function

    Private Function Limit(ByVal value As String, ByVal length As Integer) As String
        value = If(value, "").Trim()
        If value.Length > length Then value = value.Substring(0, length)
        Return value
    End Function

    Private Function ParseNumber(ByVal value As String, ByRef result As Double) As Boolean
        Return Double.TryParse(If(value, "").Trim().Replace(",", "."), Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, result)
    End Function

    ''' <summary>
    ''' Saves what the technician filled in: work done, notes, location, labour and materials.
    ''' action: "" = save only, "start" = also set In progress, "complete" = also set Completed.
    ''' </summary>
    Public Sub SaveJob(ByVal user As MobileUser, ByVal jobNumber As Integer, ByVal data As Dictionary(Of String, Object), ByVal action As String)
        Dim workDone As String = If(Field(data, "workDone"), "")
        Dim notes As String = If(Field(data, "notes"), "")
        Dim location As String = Limit(Field(data, "location"), 300)
        If workDone.Length > 20000 OrElse notes.Length > 20000 Then Throw New UserException("The text is too long.")
        Dim latitude As Object = DBNull.Value
        Dim longitude As Object = DBNull.Value
        Dim lat As Double, lng As Double
        If ParseNumber(Field(data, "lat"), lat) AndAlso ParseNumber(Field(data, "lng"), lng) AndAlso Math.Abs(lat) <= 90 AndAlso Math.Abs(lng) <= 180 AndAlso Not (lat = 0 AndAlso lng = 0) Then
            latitude = lat
            longitude = lng
        End If

        ' Labour lines
        Dim labour As New List(Of Object())
        Dim index As Integer = 0
        For Each raw As Object In Lines(data, "labour")
            index += 1
            Dim line As Dictionary(Of String, Object) = TryCast(raw, Dictionary(Of String, Object))
            If line Is Nothing Then Continue For
            Dim workDate As Date
            If Not Date.TryParseExact(Field(line, "date"), "yyyy-MM-dd", Globalization.CultureInfo.InvariantCulture, Globalization.DateTimeStyles.None, workDate) Then
                Throw New UserException("Labour line " & index & ": please choose the date.")
            End If
            If workDate > Date.Today.AddDays(1) OrElse workDate.Year < 2000 Then Throw New UserException("Labour line " & index & ": the date is not valid.")
            Dim person As String = Limit(Field(line, "person"), 150)
            If person = "" Then Throw New UserException("Labour line " & index & ": please choose the person.")
            Dim hours As Double
            If Not ParseNumber(Field(line, "hours"), hours) OrElse hours <= 0 OrElse hours > 24 Then Throw New UserException("Labour line " & index & ": the hours must be a number between 0 and 24.")
            labour.Add(New Object() {workDate.ToString("yyyy-MM-dd"), person, hours, Limit(Field(line, "notes"), 300)})
        Next
        If labour.Count > 100 Then Throw New UserException("There are too many labour lines.")

        ' Material lines
        Dim materials As New List(Of Object())
        index = 0
        For Each raw As Object In Lines(data, "materials")
            index += 1
            Dim line As Dictionary(Of String, Object) = TryCast(raw, Dictionary(Of String, Object))
            If line Is Nothing Then Continue For
            Dim description As String = Limit(Field(line, "description"), 300)
            If description = "" Then Throw New UserException("Materials line " & index & ": please type the description.")
            Dim quantity As Double
            If Not ParseNumber(Field(line, "quantity"), quantity) OrElse quantity <= 0 Then Throw New UserException("Materials line " & index & ": the quantity must be a number above 0.")
            materials.Add(New Object() {description, quantity, Limit(Field(line, "unit"), 20), Limit(Field(line, "notes"), 300)})
        Next
        If materials.Count > 200 Then Throw New UserException("There are too many material lines.")

        If action = "complete" AndAlso workDone.Trim() = "" Then Throw New UserException("Please describe the work done before the job sheet is completed.")

        Using cnn As OleDbConnection = Open()
            Using transaction As OleDbTransaction = cnn.BeginTransaction()
                Try
                    Dim row As DataRow = JobRow(cnn, transaction, user, jobNumber)
                    RequireOpen(row)
                    Dim status As String = Text(row("Status"))
                    Dim now As String = Date.Now.ToString("yyyy-MM-dd HH:mm:ss")
                    Dim started As Object = If(IsDBNull(row("StartedOn")), DBNull.Value, CObj(CDate(row("StartedOn")).ToString("yyyy-MM-dd HH:mm:ss")))
                    Dim completed As Object = DBNull.Value
                    If status = StatusCompleted Then
                        ' A correction to a completed job sheet: it stays completed, with its first completion time.
                        completed = If(IsDBNull(row("CompletedOn")), CObj(now), CObj(CDate(row("CompletedOn")).ToString("yyyy-MM-dd HH:mm:ss")))
                        If IsDBNull(started) Then started = completed
                        action = ""
                    End If
                    If action = "start" OrElse action = "complete" Then
                        If IsDBNull(started) Then started = now
                        status = StatusInProgress
                    End If
                    If action = "complete" Then
                        status = StatusCompleted
                        completed = now
                    End If
                    Run(cnn, transaction, "UPDATE GtiJobSheets SET WorkDone = ?, Notes = ?, LocationText = ?, Latitude = ?, Longitude = ?, Status = ?, " _
                        & "StartedOn = CONVERT(DATETIME, ?, 120), CompletedOn = CONVERT(DATETIME, ?, 120), ChangedBy = ?, ChangedOn = GETDATE() WHERE JobNumber = ?",
                        workDone, notes, location, latitude, longitude, status, started, completed, user.Name, jobNumber)
                    Run(cnn, transaction, "DELETE FROM GtiJobLabour WHERE JobNumber = ?", jobNumber)
                    For Each line As Object() In labour
                        Run(cnn, transaction, "INSERT INTO GtiJobLabour (JobNumber, WorkDate, Person, Hours, Notes) VALUES (?, CONVERT(SMALLDATETIME, ?, 120), ?, ?, ?)",
                            jobNumber, line(0), line(1), line(2), line(3))
                    Next
                    Run(cnn, transaction, "DELETE FROM GtiJobMaterials WHERE JobNumber = ?", jobNumber)
                    For Each line As Object() In materials
                        Run(cnn, transaction, "INSERT INTO GtiJobMaterials (JobNumber, Description, Quantity, Unit, Notes) VALUES (?, ?, ?, ?, ?)",
                            jobNumber, line(0), line(1), line(2), line(3))
                    Next
                    Dim what As String = "saved"
                    If action = "start" Then what = "started"
                    If action = "complete" Then what = "completed"
                    Log(cnn, transaction, user, "Job sheet " & jobNumber & " " & what & " on the phone")
                    transaction.Commit()
                Catch
                    Try
                        transaction.Rollback()
                    Catch
                    End Try
                    Throw
                End Try
            End Using
        End Using
    End Sub

    Private Function Lines(ByVal data As Dictionary(Of String, Object), ByVal name As String) As IEnumerable
        If data Is Nothing OrElse Not data.ContainsKey(name) Then Return New Object() {}
        Dim list As IEnumerable = TryCast(data(name), IEnumerable)
        If list Is Nothing OrElse TypeOf data(name) Is String Then Return New Object() {}
        Return list
    End Function

    Private Sub Log(ByVal cnn As OleDbConnection, ByVal transaction As OleDbTransaction, ByVal user As MobileUser, ByVal activity As String)
        Run(cnn, transaction, "INSERT INTO ActivityTrek ([TransDate],[UserName],[Branch],[TableName],[Activity]) VALUES (GETDATE(), ?, ?, ?, ?)",
            user.Name, "Mobile", "GtiJobSheets", activity)
    End Sub

#End Region

#Region "Photos and signature"

    Private Function ResizeToJpeg(ByVal source As Image, ByVal maxSide As Integer, ByVal quality As Long) As Byte()
        Dim scale As Double = Math.Min(1.0, maxSide / CDbl(Math.Max(source.Width, source.Height)))
        Dim width As Integer = Math.Max(1, CInt(Math.Round(source.Width * scale)))
        Dim height As Integer = Math.Max(1, CInt(Math.Round(source.Height * scale)))
        Using bmp As New Bitmap(width, height, PixelFormat.Format24bppRgb)
            Using g As Graphics = Graphics.FromImage(bmp)
                g.Clear(Color.White)
                g.InterpolationMode = InterpolationMode.HighQualityBicubic
                g.DrawImage(source, 0, 0, width, height)
            End Using
            Using stream As New MemoryStream()
                Dim codec As ImageCodecInfo = Nothing
                For Each c As ImageCodecInfo In ImageCodecInfo.GetImageEncoders()
                    If c.FormatID = ImageFormat.Jpeg.Guid Then codec = c
                Next
                Using parameters As New EncoderParameters(1)
                    parameters.Param(0) = New EncoderParameter(Imaging.Encoder.Quality, quality)
                    bmp.Save(stream, codec, parameters)
                End Using
                Return stream.ToArray()
            End Using
        End Using
    End Function

    ''' <summary>Opens what the phone sent as a picture, turned the right way up. Anything that is not a picture is refused.</summary>
    Private Function LoadPicture(ByVal bytes As Byte()) As Image
        Try
            Using stream As New MemoryStream(bytes)
                Using loaded As Image = Image.FromStream(stream, False, True)
                    If loaded.Width > 12000 OrElse loaded.Height > 12000 Then Throw New UserException("The picture is too large.")
                    Dim copy As New Bitmap(loaded)
                    Const orientationId As Integer = &H112
                    If Array.IndexOf(loaded.PropertyIdList, orientationId) >= 0 Then
                        Select Case loaded.GetPropertyItem(orientationId).Value(0)
                            Case 3 : copy.RotateFlip(RotateFlipType.Rotate180FlipNone)
                            Case 6 : copy.RotateFlip(RotateFlipType.Rotate90FlipNone)
                            Case 8 : copy.RotateFlip(RotateFlipType.Rotate270FlipNone)
                        End Select
                    End If
                    Return copy
                End Using
            End Using
        Catch ex As UserException
            Throw
        Catch ex As Exception
            Throw New UserException("The file is not a picture that can be used.")
        End Try
    End Function

    ''' <summary>Adds a photo to a job sheet (at most five). Returns the id of the new photo.</summary>
    Public Function AddPhoto(ByVal user As MobileUser, ByVal jobNumber As Integer, ByVal picture As Byte(), ByVal caption As String) As Integer
        Dim photo As Byte()
        Dim thumbnail As Byte()
        Using image As Image = LoadPicture(picture)
            photo = ResizeToJpeg(image, 1600, 82)
            thumbnail = ResizeToJpeg(image, 320, 75)
        End Using
        Using cnn As OleDbConnection = Open()
            Using transaction As OleDbTransaction = cnn.BeginTransaction()
                Try
                    Dim row As DataRow = JobRow(cnn, transaction, user, jobNumber)
                    RequireOpen(row)
                    ' The count is read with a lock, so two phones cannot both add the fifth photo.
                    Dim count As Integer = CInt(Scalar(cnn, transaction, "SELECT COUNT(*) FROM GtiJobPhotos WITH (UPDLOCK, HOLDLOCK) WHERE JobNumber = ?", jobNumber))
                    If count >= MaxPhotos Then Throw New UserException("A job sheet holds at most " & MaxPhotos & " photos. Remove one first.")
                    Run(cnn, transaction, "INSERT INTO GtiJobPhotos (JobNumber, Caption, Photo, Thumbnail, UploadedBy) VALUES (?, ?, ?, ?, ?)",
                        jobNumber, Limit(caption, 200), photo, thumbnail, user.Name)
                    Dim id As Integer = CInt(Scalar(cnn, transaction, "SELECT MAX(PhotoId) FROM GtiJobPhotos WHERE JobNumber = ?", jobNumber))
                    transaction.Commit()
                    Return id
                Catch
                    Try
                        transaction.Rollback()
                    Catch
                    End Try
                    Throw
                End Try
            End Using
        End Using
    End Function

    Public Sub DeletePhoto(ByVal user As MobileUser, ByVal jobNumber As Integer, ByVal photoId As Integer)
        Using cnn As OleDbConnection = Open()
            RequireOpen(JobRow(cnn, Nothing, user, jobNumber))
            Run(cnn, Nothing, "DELETE FROM GtiJobPhotos WHERE PhotoId = ? AND JobNumber = ?", photoId, jobNumber)
        End Using
    End Sub

    Public Sub SetCaption(ByVal user As MobileUser, ByVal jobNumber As Integer, ByVal photoId As Integer, ByVal caption As String)
        Using cnn As OleDbConnection = Open()
            RequireOpen(JobRow(cnn, Nothing, user, jobNumber))
            Run(cnn, Nothing, "UPDATE GtiJobPhotos SET Caption = ? WHERE PhotoId = ? AND JobNumber = ?", Limit(caption, 200), photoId, jobNumber)
        End Using
    End Sub

    ''' <summary>The bytes of a photo (or its thumbnail) of a job sheet the user may see; nothing when there is none.</summary>
    Public Function PhotoBytes(ByVal user As MobileUser, ByVal jobNumber As Integer, ByVal photoId As Integer, ByVal thumbnail As Boolean) As Byte()
        Using cnn As OleDbConnection = Open()
            JobRow(cnn, Nothing, user, jobNumber)
            Dim value As Object = Scalar(cnn, Nothing, "SELECT " & If(thumbnail, "Thumbnail", "Photo") & " FROM GtiJobPhotos WHERE PhotoId = ? AND JobNumber = ?", photoId, jobNumber)
            Return TryCast(value, Byte())
        End Using
    End Function

    Public Function SignatureBytes(ByVal user As MobileUser, ByVal jobNumber As Integer) As Byte()
        Using cnn As OleDbConnection = Open()
            JobRow(cnn, Nothing, user, jobNumber)
            Return TryCast(Scalar(cnn, Nothing, "SELECT Signature FROM GtiJobSheets WHERE JobNumber = ?", jobNumber), Byte())
        End Using
    End Function

    ''' <summary>Stores the customer's signature (drawn on the phone) with the name of who signed.</summary>
    Public Sub SaveSignature(ByVal user As MobileUser, ByVal jobNumber As Integer, ByVal picture As Byte(), ByVal signedBy As String)
        signedBy = Limit(signedBy, 150)
        If signedBy = "" Then Throw New UserException("Please type the name of the person who signs.")
        Dim png As Byte()
        Using image As Image = LoadPicture(picture)
            ' Stored on white and no larger than needed for the printed job sheet.
            Dim scale As Double = Math.Min(1.0, 900 / CDbl(Math.Max(image.Width, image.Height)))
            Using bmp As New Bitmap(Math.Max(1, CInt(image.Width * scale)), Math.Max(1, CInt(image.Height * scale)), PixelFormat.Format24bppRgb)
                Using g As Graphics = Graphics.FromImage(bmp)
                    g.Clear(Color.White)
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic
                    g.DrawImage(image, 0, 0, bmp.Width, bmp.Height)
                End Using
                Using stream As New MemoryStream()
                    bmp.Save(stream, ImageFormat.Png)
                    png = stream.ToArray()
                End Using
            End Using
        End Using
        Using cnn As OleDbConnection = Open()
            RequireOpen(JobRow(cnn, Nothing, user, jobNumber))
            Run(cnn, Nothing, "UPDATE GtiJobSheets SET Signature = ?, SignedBy = ?, SignedOn = CONVERT(DATETIME, ?, 120), ChangedBy = ?, ChangedOn = GETDATE() WHERE JobNumber = ?",
                png, signedBy, Date.Now.ToString("yyyy-MM-dd HH:mm:ss"), user.Name, jobNumber)
        End Using
    End Sub

    Public Sub ClearSignature(ByVal user As MobileUser, ByVal jobNumber As Integer)
        Using cnn As OleDbConnection = Open()
            RequireOpen(JobRow(cnn, Nothing, user, jobNumber))
            Run(cnn, Nothing, "UPDATE GtiJobSheets SET Signature = NULL, SignedBy = '', SignedOn = NULL, ChangedBy = ?, ChangedOn = GETDATE() WHERE JobNumber = ?", user.Name, jobNumber)
        End Using
    End Sub

#End Region

End Module
