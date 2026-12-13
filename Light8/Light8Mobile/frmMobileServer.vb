Imports System.Diagnostics
Imports System.Drawing
Imports System.IO
Imports System.Net
Imports System.Net.NetworkInformation
Imports System.Net.Sockets
Imports System.Windows.Forms

''' <summary>
''' The window of the mobile job sheet server: it shows whether the page is running, the address to open on a phone,
''' and what happened (logins, completed job sheets). The page is available while this program is open.
''' </summary>
Public Class frmMobileServer
    Inherits Form

    Private ReadOnly server As New MobileServer()
    Private ReadOnly dataFolder As String
    Private ReadOnly settingsFile As String
    Private lblStatus As New Label()
    Private lblDatabase As New Label()
    Private numPort As New NumericUpDown()
    Private WithEvents btnStart As New Button()
    Private WithEvents btnStop As New Button()
    Private WithEvents btnOpen As New Button()
    Private WithEvents btnAllow As New Button()
    Private lstAddresses As New ListBox()
    Private lstLog As New ListBox()
    Private lblHint As New Label()

    Public Sub New()
        dataFolder = Path.Combine(Application.StartupPath, "Data")
        settingsFile = Path.Combine(dataFolder, "MobileServer.txt")
        Me.Name = "frmMobileServer"
        Me.Text = "Light8 - Mobile Job Sheets"
        Me.Font = New Font("Segoe UI", 9.0F)
        Me.BackColor = Color.White
        Me.ClientSize = New Size(560, 470)
        Me.FormBorderStyle = FormBorderStyle.FixedSingle
        Me.MaximizeBox = False
        Me.StartPosition = FormStartPosition.CenterScreen

        lblStatus.Name = "lblStatus"
        lblStatus.SetBounds(14, 12, 530, 24)
        lblStatus.Font = New Font("Segoe UI", 11.0F, FontStyle.Bold)
        lblDatabase.Name = "lblDatabase"
        lblDatabase.SetBounds(14, 38, 530, 18)
        lblDatabase.ForeColor = Color.DimGray

        Dim portCaption As New Label() With {.Text = "Port", .AutoSize = True}
        portCaption.Location = New Point(14, 70)
        numPort.Name = "numPort"
        numPort.Minimum = 1 : numPort.Maximum = 65535 : numPort.Value = 8085
        numPort.SetBounds(50, 66, 70, 23)
        btnStart.Name = "btnStart" : btnStart.Text = "Start" : btnStart.SetBounds(134, 64, 80, 27)
        btnStop.Name = "btnStop" : btnStop.Text = "Stop" : btnStop.SetBounds(220, 64, 80, 27)
        btnOpen.Name = "btnOpen" : btnOpen.Text = "Open on this PC" : btnOpen.SetBounds(306, 64, 116, 27)
        btnAllow.Name = "btnAllow" : btnAllow.Text = "Allow phones..." : btnAllow.SetBounds(428, 64, 116, 27)

        Dim addressCaption As New Label() With {.Text = "On the phone, open one of these addresses in the browser:", .AutoSize = True}
        addressCaption.Location = New Point(14, 104)
        lstAddresses.Name = "lstAddresses"
        lstAddresses.SetBounds(14, 124, 530, 64)
        lstAddresses.Font = New Font("Consolas", 10.0F)
        lblHint.Name = "lblHint"
        lblHint.SetBounds(14, 192, 530, 50)
        lblHint.ForeColor = Color.DimGray

        Dim logCaption As New Label() With {.Text = "Activity", .AutoSize = True}
        logCaption.Location = New Point(14, 246)
        lstLog.Name = "lstLog"
        lstLog.SetBounds(14, 266, 530, 190)
        lstLog.HorizontalScrollbar = True

        Me.Controls.AddRange(New Control() {lblStatus, lblDatabase, portCaption, numPort, btnStart, btnStop, btnOpen, btnAllow,
            addressCaption, lstAddresses, lblHint, logCaption, lstLog})
        AddHandler server.Message, AddressOf OnServerMessage
    End Sub

    Protected Overrides Sub OnShown(ByVal e As EventArgs)
        MyBase.OnShown(e)
        Try
            If File.Exists(settingsFile) Then
                Dim port As Integer
                If Integer.TryParse(File.ReadAllText(settingsFile).Trim(), port) AndAlso port >= 1 AndAlso port <= 65535 Then numPort.Value = port
            End If
        Catch ex As Exception
        End Try
        For Each arg As String In Environment.GetCommandLineArgs()
            Dim port As Integer
            If arg.StartsWith("/port:", StringComparison.OrdinalIgnoreCase) AndAlso Integer.TryParse(arg.Substring(6), port) AndAlso port >= 1 AndAlso port <= 65535 Then numPort.Value = port
        Next
        Try
            lblDatabase.Text = "Database: " & MobileDb.LoadConnection(dataFolder)
            StartServer()
        Catch ex As Exception
            lblDatabase.Text = "Database: not connected"
            ShowStatus(False, "Not running")
            AddLog(ex.Message.Replace(vbCrLf, " "))
            MessageBox.Show(ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Exclamation)
            btnStart.Enabled = False
        End Try
    End Sub

    Private Sub StartServer()
        Dim port As Integer = CInt(numPort.Value)
        Dim phones As Boolean = True
        Try
            server.Start("http://+:" & port & "/")
        Catch ex As HttpListenerException When ex.ErrorCode = 5
            ' Windows has not been told yet that this program may answer other devices: this PC only for now.
            phones = False
            Try
                server.Start("http://localhost:" & port & "/")
            Catch inner As Exception
                ShowStatus(False, "Not running")
                AddLog("Could not start: " & inner.Message)
                Exit Sub
            End Try
        Catch ex As Exception
            ShowStatus(False, "Not running")
            AddLog("Could not start on port " & port & ": " & ex.Message)
            MessageBox.Show("The page could not be started on port " & port & "." & vbCrLf & vbCrLf & ex.Message & vbCrLf & vbCrLf _
                & "Another program may be using this port. Choose another port and click Start.", Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Exclamation)
            Exit Sub
        End Try
        Try
            Directory.CreateDirectory(dataFolder)
            File.WriteAllText(settingsFile, port.ToString())
        Catch ex As Exception
        End Try
        lstAddresses.Items.Clear()
        If phones Then
            For Each address As String In LocalAddresses()
                lstAddresses.Items.Add("http://" & address & ":" & port & "/")
            Next
            If lstAddresses.Items.Count = 0 Then lstAddresses.Items.Add("http://localhost:" & port & "/")
            ShowStatus(True, "Running - phones can connect")
            lblHint.Text = "The phone must be on the same network (office Wi-Fi), or this PC must be reachable from the internet." & vbCrLf _
                & "Keep this window open: the page works while this program is running."
        Else
            lstAddresses.Items.Add("http://localhost:" & port & "/   (this PC only)")
            ShowStatus(True, "Running on this PC only")
            lblHint.Text = "Phones cannot connect yet. Click 'Allow phones...' once (it asks for an administrator), then click Stop and Start."
        End If
        AddLog("Started on port " & port & If(phones, "", " (this PC only)"))
    End Sub

    Private Shared Function LocalAddresses() As List(Of String)
        Dim result As New List(Of String)
        Try
            For Each adapter As NetworkInterface In NetworkInterface.GetAllNetworkInterfaces()
                If adapter.OperationalStatus <> OperationalStatus.Up OrElse adapter.NetworkInterfaceType = NetworkInterfaceType.Loopback Then Continue For
                For Each info As UnicastIPAddressInformation In adapter.GetIPProperties().UnicastAddresses
                    If info.Address.AddressFamily = AddressFamily.InterNetwork AndAlso Not IPAddress.IsLoopback(info.Address) Then
                        If Not result.Contains(info.Address.ToString()) Then result.Add(info.Address.ToString())
                    End If
                Next
            Next
        Catch ex As Exception
        End Try
        Return result
    End Function

    Private Sub ShowStatus(ByVal running As Boolean, ByVal text As String)
        lblStatus.Text = text
        lblStatus.ForeColor = If(running, Color.ForestGreen, Color.Firebrick)
        btnStart.Enabled = Not running
        btnStop.Enabled = running
        btnOpen.Enabled = running
        numPort.Enabled = Not running
    End Sub

    Private Sub AddLog(ByVal text As String)
        lstLog.Items.Insert(0, Date.Now.ToString("dd-MM HH:mm:ss") & "  " & text)
        While lstLog.Items.Count > 500
            lstLog.Items.RemoveAt(lstLog.Items.Count - 1)
        End While
    End Sub

    ' Messages of the server arrive on other threads.
    Private Sub OnServerMessage(ByVal text As String)
        If Me.IsDisposed OrElse Not Me.IsHandleCreated Then Exit Sub
        Try
            Me.BeginInvoke(New Action(Of String)(AddressOf AddLog), text)
        Catch ex As Exception
        End Try
    End Sub

    Private Sub btnStart_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnStart.Click
        StartServer()
    End Sub

    Private Sub btnStop_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnStop.Click
        server.Stop()
        lstAddresses.Items.Clear()
        ShowStatus(False, "Stopped")
        lblHint.Text = ""
        AddLog("Stopped")
    End Sub

    Private Sub btnOpen_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnOpen.Click
        Try
            Process.Start("http://localhost:" & CInt(numPort.Value) & "/")
        Catch ex As Exception
            MessageBox.Show("The browser could not be opened." & vbCrLf & vbCrLf & ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Exclamation)
        End Try
    End Sub

    ' Tells Windows (once per PC and port) that this page may be reached from other devices, and opens the firewall for the port.
    Private Sub btnAllow_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnAllow.Click
        Dim port As Integer = CInt(numPort.Value)
        If MessageBox.Show("This lets phones on the network open the job sheet page on port " & port & " of this PC." & vbCrLf & vbCrLf _
                & "Windows will ask for an administrator. It is needed once per PC.", Me.Text, MessageBoxButtons.OKCancel, MessageBoxIcon.Information) <> DialogResult.OK Then Exit Sub
        Try
            Dim commands As String = "netsh http add urlacl url=http://+:" & port & "/ sddl=D:(A;;GX;;;WD) & " _
                & "netsh advfirewall firewall delete rule name=""Light8 Mobile Job Sheets"" & " _
                & "netsh advfirewall firewall add rule name=""Light8 Mobile Job Sheets"" dir=in action=allow protocol=TCP localport=" & port
            Dim info As New ProcessStartInfo("cmd.exe", "/c " & commands)
            info.Verb = "runas"
            info.UseShellExecute = True
            info.WindowStyle = ProcessWindowStyle.Hidden
            Using process As Process = Process.Start(info)
                process.WaitForExit(30000)
            End Using
            AddLog("Phones allowed on port " & port)
            If server.IsRunning Then server.Stop()
            StartServer()
        Catch ex As Exception
            MessageBox.Show("It was not changed." & vbCrLf & vbCrLf & ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Exclamation)
        End Try
    End Sub

    Protected Overrides Sub OnFormClosing(ByVal e As FormClosingEventArgs)
        If server.IsRunning AndAlso e.CloseReason = CloseReason.UserClosing Then
            If MessageBox.Show("When this window is closed, the job sheet page stops working on the phones." & vbCrLf & vbCrLf & "Close it?", Me.Text,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) <> DialogResult.Yes Then
                e.Cancel = True
                Exit Sub
            End If
        End If
        server.Stop()
        MyBase.OnFormClosing(e)
    End Sub

End Class

Module Program

    <STAThread()>
    Public Sub Main()
        Dim created As Boolean
        Using mutex As New Threading.Mutex(True, "Light8MobileJobSheets", created)
            If Not created Then
                MessageBox.Show("Mobile Job Sheets is already running on this PC.", "Light8 - Mobile Job Sheets", MessageBoxButtons.OK, MessageBoxIcon.Information)
                Exit Sub
            End If
            Application.EnableVisualStyles()
            Application.SetCompatibleTextRenderingDefault(False)
            Application.Run(New frmMobileServer())
        End Using
    End Sub

End Module
