Imports System.Data.OleDb
Imports System.IO
Imports CommonLibrary.Commons

''' <summary>
''' Milestone 4: a backup of the company database that ends up as a file on this computer (or a drive of the
''' user's choice), also when the database is on a cloud or office server.
''' </summary>
Module GtiBackup

    ''' <summary>Result of a backup run.</summary>
    Public Class GtiBackupResult
        Public Success As Boolean
        ''' <summary>The backup file on this computer, or empty when it could only be made on the server.</summary>
        Public LocalFile As String = ""
        ''' <summary>The backup file on the database server.</summary>
        Public ServerFile As String = ""
        Public Message As String = ""
    End Class

    Public Function GtiBackupFolder() As String
        Return GtiLocalSetting("BackupFolder", GtiDefaultFolder("Backups"))
    End Function

    ''' <summary>Date and time of the last backup that was recorded for this company, or Nothing.</summary>
    Public Function GtiLastBackup() As Date?
        Try
            If Not GtiTableExists("SystemBackupCatalogue") Then Return Nothing
            Return GtiToDate(GtiScalar("SELECT MAX(BackupDate) FROM SystemBackupCatalogue"))
        Catch ex As Exception
            Return Nothing
        End Try
    End Function

    Private Function ServerBackupFolder() As String
        Dim folder As String = ""
        Try
            folder = Trim(Convert.ToString(GtiScalar("SELECT CONVERT(NVARCHAR(400), SERVERPROPERTY('InstanceDefaultBackupPath'))")))
        Catch ex As Exception
            folder = ""
        End Try
        If folder = "" Then
            ' Older servers: the folder of the database file itself.
            Dim file As String = Trim(Convert.ToString(GtiScalar("SELECT TOP 1 physical_name FROM sys.database_files WHERE type = 0")))
            Dim index As Integer = file.LastIndexOf("\"c)
            If index > 0 Then folder = file.Substring(0, index)
        End If
        Return folder.TrimEnd("\"c)
    End Function

    ''' <summary>
    ''' Makes a full backup. The database server writes the backup file; the file is then brought to the folder on this
    ''' computer: copied when the server is this computer, downloaded through the database connection otherwise.
    ''' </summary>
    Public Function GtiRunBackup(ByVal folder As String) As GtiBackupResult
        Dim result As New GtiBackupResult()
        Dim database As String = cnn.Database
        Dim name As String = GtiSafeFileName(database) & "_" & Date.Now.ToString("yyyyMMdd_HHmmss") & ".bak"
        Try
            If Not Directory.Exists(folder) Then Directory.CreateDirectory(folder)
        Catch ex As Exception
            result.Message = "The backup folder cannot be used: " & folder & vbCrLf & ex.Message
            Return result
        End Try

        ' 1. The server writes the backup.
        Try
            Dim serverFolder As String = ServerBackupFolder()
            If serverFolder = "" Then Throw New InvalidOperationException("The backup folder of the database server could not be found.")
            result.ServerFile = serverFolder & "\" & name
            Using cmd As New OleDbCommand("BACKUP DATABASE [" & database.Replace("]", "]]") & "] TO DISK = N'" & result.ServerFile.Replace("'", "''") _
                    & "' WITH INIT, COPY_ONLY, CHECKSUM, NAME = N'Light8 backup'", cnn)
                cmd.CommandTimeout = 1800
                cmd.ExecuteNonQuery()
            End Using
        Catch ex As Exception
            result.Message = "The database server could not make the backup." & vbCrLf & ex.Message & vbCrLf & vbCrLf _
                & "The database login of this program needs the right to back up the database (role db_backupoperator)."
            Return result
        End Try

        ' 2. Bring the file to this computer.
        Dim target As String = Path.Combine(folder, name)
        Dim fetched As Boolean = False
        Dim fetchProblem As String = ""
        Try
            If File.Exists(result.ServerFile) Then
                If Not String.Equals(Path.GetFullPath(result.ServerFile), Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase) Then
                    File.Copy(result.ServerFile, target, True)
                    Try
                        File.Delete(result.ServerFile)
                    Catch ex As Exception
                        ' The copy on the server stays; that does no harm.
                    End Try
                End If
                fetched = True
            End If
        Catch ex As Exception
            fetchProblem = ex.Message
        End Try
        If Not fetched Then
            Try
                Download(result.ServerFile, target)
                fetched = True
                Try
                    GtiExecute("EXEC master.sys.xp_delete_file 0, ?", result.ServerFile)
                Catch ex As Exception
                End Try
            Catch ex As Exception
                fetchProblem = ex.Message
                Try
                    If File.Exists(target) Then File.Delete(target)
                Catch
                End Try
            End Try
        End If

        Try
            GtiExecute("INSERT INTO SystemBackupCatalogue (BackupName, BackupDate, UserName) VALUES (?, GETDATE(), ?)", name, strUserName & "")
        Catch ex As Exception
        End Try
        GtiLogActivity("Backup", "Backup " & name & If(fetched, " saved to this computer", " made on the server"))

        result.Success = True
        If fetched Then
            result.LocalFile = target
            result.Message = "The backup was saved to:" & vbCrLf & target
        Else
            result.Message = "The backup was made on the database server:" & vbCrLf & result.ServerFile & vbCrLf & vbCrLf _
                & "It could not be copied to this computer (" & fetchProblem & "). Ask the person who manages the server to copy the file, " _
                & "or to give the database login the right to read backup files (bulk admin)."
        End If
        Return result
    End Function

    ' Reads a file from the server's disk through the database connection, in pieces.
    Private Sub Download(ByVal serverFile As String, ByVal target As String)
        Using cmd As New OleDbCommand("SELECT BulkColumn FROM OPENROWSET(BULK N'" & serverFile.Replace("'", "''") & "', SINGLE_BLOB) AS b", cnn)
            cmd.CommandTimeout = 1800
            Using reader As OleDbDataReader = cmd.ExecuteReader(CommandBehavior.SequentialAccess)
                If Not reader.Read() Then Throw New IOException("The server returned no data.")
                Using output As New FileStream(target, FileMode.Create, FileAccess.Write)
                    Dim buffer(1024 * 256 - 1) As Byte
                    Dim offset As Long = 0
                    Do
                        Dim read As Long = reader.GetBytes(0, offset, buffer, 0, buffer.Length)
                        If read <= 0 Then Exit Do
                        output.Write(buffer, 0, CInt(read))
                        offset += read
                    Loop
                End Using
            End Using
        End Using
    End Sub

    ''' <summary>Deletes the oldest backup files of this database in the folder, so that at most 'keep' stay.</summary>
    Public Sub GtiTrimBackups(ByVal folder As String, ByVal keep As Integer)
        If keep <= 0 Then Exit Sub
        Try
            Dim files As New List(Of String)(Directory.GetFiles(folder, GtiSafeFileName(cnn.Database) & "_????????_??????.bak"))
            files.Sort(StringComparer.OrdinalIgnoreCase)
            For i As Integer = 0 To files.Count - keep - 1
                File.Delete(files(i))
            Next
        Catch ex As Exception
        End Try
    End Sub

    Private closingHandled As Boolean

    ''' <summary>
    ''' Called when the program is closed: makes the automatic daily backup, or reminds the user when the last
    ''' backup is too old. Only for the Office Manager and the Owner.
    ''' </summary>
    Public Sub GtiBackupOnClose(ByVal owner As Form)
        If closingHandled Then Exit Sub
        closingHandled = True
        Try
            If cnn Is Nothing OrElse cnn.State <> ConnectionState.Open Then Exit Sub
            If Not (GtiIsOwner() OrElse GtiCurrentAccessLevel = GtiLevelManager) Then Exit Sub
            Dim last As Date? = GtiLastBackup()
            Dim automatic As Boolean = GtiLocalSetting("BackupAutomatic", "N") = "Y"
            If automatic Then
                If last.HasValue AndAlso last.Value.Date = Date.Today Then Exit Sub
                owner.Cursor = Cursors.WaitCursor
                Dim result As GtiBackupResult = GtiRunBackup(GtiBackupFolder())
                owner.Cursor = Cursors.Default
                If result.Success AndAlso result.LocalFile <> "" Then
                    GtiTrimBackups(GtiBackupFolder(), CInt(GtiNumber(GtiLocalSetting("BackupKeep", "14"))))
                Else
                    MessageBox.Show(owner, "The automatic backup did not complete." & vbCrLf & vbCrLf & result.Message, "Backup", MessageBoxButtons.OK, MessageBoxIcon.Warning)
                End If
                Exit Sub
            End If
            Dim days As Integer = CInt(GtiNumber(GtiLocalSetting("BackupReminderDays", "7")))
            If days <= 0 Then Exit Sub
            If last.HasValue AndAlso (Date.Today - last.Value.Date).TotalDays < days Then Exit Sub
            Dim text As String = If(last.HasValue, "The last backup was made on " & last.Value.ToString("dd-MM-yyyy") & ".", "No backup has been made yet.")
            If MessageBox.Show(owner, text & vbCrLf & vbCrLf & "Do you want to make a backup now, before the program closes?", "Backup",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) = DialogResult.Yes Then
                Using frm As New frmGtiBackup()
                    frm.ShowDialog(owner)
                End Using
            End If
        Catch ex As Exception
            ' Closing the program must never be stopped by the backup.
        End Try
    End Sub

End Module

''' <summary>The backup screen: back up now, the folder, how many files to keep, the reminder and the automatic backup.</summary>
Public Class frmGtiBackup
    Inherits Form

    Private ReadOnly lblLast As New Label()
    Private ReadOnly txtFolder As New TextBox()
    Private ReadOnly numKeep As New NumericUpDown()
    Private ReadOnly numRemind As New NumericUpDown()
    Private ReadOnly chkAutomatic As New CheckBox()
    Private ReadOnly grid As New DataGridView()

    Public Sub New()
        Me.Name = "frmGtiBackup"
        Me.Text = "Backup"
        Me.Font = New Font("Segoe UI", 9.0F)
        Me.BackColor = Color.White
        Me.StartPosition = FormStartPosition.CenterParent
        Me.FormBorderStyle = FormBorderStyle.FixedDialog
        Me.ClientSize = New Size(640, 500)
        Me.MaximizeBox = False
        Me.MinimizeBox = False
        Me.ShowInTaskbar = False
        Me.ShowIcon = False

        Dim lblDatabase As New Label() With {.AutoSize = True, .Font = New Font(Me.Font, FontStyle.Bold)}
        lblDatabase.Location = New Point(14, 14)
        Try
            lblDatabase.Text = "Database " & cnn.Database & " on " & cnn.DataSource
        Catch ex As Exception
        End Try
        lblLast.AutoSize = True
        lblLast.Location = New Point(14, 36)

        Dim lblFolder As New Label() With {.Text = "Save backups in", .AutoSize = True}
        lblFolder.Location = New Point(14, 72)
        txtFolder.Name = "txtFolder"
        txtFolder.SetBounds(120, 68, 410, 23)
        Dim btnBrowse As New Button() With {.Name = "btnBrowse", .Text = "Browse..."}
        btnBrowse.SetBounds(536, 66, 90, 27)

        Dim lblKeep As New Label() With {.Text = "Keep the newest", .AutoSize = True}
        lblKeep.Location = New Point(14, 104)
        numKeep.Name = "numKeep"
        numKeep.Minimum = 1
        numKeep.Maximum = 365
        numKeep.SetBounds(120, 100, 56, 23)
        Dim lblKeep2 As New Label() With {.Text = "backup files in this folder; older ones are deleted.", .AutoSize = True}
        lblKeep2.Location = New Point(182, 104)

        chkAutomatic.Name = "chkAutomatic"
        chkAutomatic.Text = "Back up automatically when the program is closed (once a day)"
        chkAutomatic.SetBounds(14, 132, 600, 22)

        Dim lblRemind As New Label() With {.Text = "Otherwise remind me when the last backup is older than", .AutoSize = True}
        lblRemind.Location = New Point(14, 162)
        numRemind.Name = "numRemind"
        numRemind.Minimum = 0
        numRemind.Maximum = 90
        numRemind.SetBounds(336, 158, 50, 23)
        Dim lblRemind2 As New Label() With {.Text = "days (0 = never).", .AutoSize = True}
        lblRemind2.Location = New Point(392, 162)

        Dim btnBackup As New Button() With {.Name = "btnBackupNow", .Text = "Back up now", .Font = New Font(Me.Font, FontStyle.Bold)}
        btnBackup.SetBounds(14, 196, 130, 32)
        Dim btnOpen As New Button() With {.Name = "btnOpenFolder", .Text = "Open the folder"}
        btnOpen.SetBounds(150, 196, 120, 32)

        Dim lblHistory As New Label() With {.Text = "Backups made so far", .AutoSize = True, .Font = New Font(Me.Font, FontStyle.Bold)}
        lblHistory.Location = New Point(14, 244)
        grid.Name = "gridBackups"
        GtiStyleListGrid(grid)
        grid.SetBounds(14, 264, 612, 180)
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill

        Dim btnRestore As New Button() With {.Name = "btnRestore", .Text = "Restore a backup..."}
        btnRestore.SetBounds(14, 456, 140, 30)
        btnRestore.Enabled = GtiIsOwner()
        Dim btnServer As New Button() With {.Name = "btnServerBackup", .Text = "Backup on the server..."}
        btnServer.SetBounds(160, 456, 160, 30)
        Dim btnClose As New Button() With {.Name = "btnClose", .Text = "Close"}
        btnClose.SetBounds(536, 456, 90, 30)
        Me.CancelButton = btnClose

        Me.Controls.AddRange(New Control() {lblDatabase, lblLast, lblFolder, txtFolder, btnBrowse, lblKeep, numKeep, lblKeep2, chkAutomatic,
            lblRemind, numRemind, lblRemind2, btnBackup, btnOpen, lblHistory, grid, btnRestore, btnServer, btnClose})

        AddHandler btnClose.Click, Sub() Me.Close()
        AddHandler btnBrowse.Click, Sub()
                                        Using dialog As New FolderBrowserDialog()
                                            dialog.Description = "Folder for the backup files (for example an external drive)"
                                            If Directory.Exists(txtFolder.Text) Then dialog.SelectedPath = txtFolder.Text
                                            If dialog.ShowDialog(Me) = DialogResult.OK Then txtFolder.Text = dialog.SelectedPath
                                        End Using
                                    End Sub
        AddHandler btnBackup.Click, Sub() BackupNow()
        AddHandler btnOpen.Click, Sub()
                                      Try
                                          If Not Directory.Exists(txtFolder.Text) Then Directory.CreateDirectory(txtFolder.Text)
                                          Process.Start(txtFolder.Text)
                                      Catch ex As Exception
                                          MessageBox.Show("The folder could not be opened." & vbCrLf & vbCrLf & ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Exclamation)
                                      End Try
                                  End Sub
        AddHandler btnRestore.Click, Sub()
                                         If MessageBox.Show("Restoring a backup replaces ALL data of this company with the data of the backup file." & vbCrLf & vbCrLf _
                                                 & "Everybody else must have closed the program. Do you want to go on?", "Restore a backup",
                                                 MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) <> DialogResult.Yes Then Exit Sub
                                         Dim common As New CommonLibrary.Commons.CommonFunctions
                                         common.RestoreDatabase()
                                     End Sub
        AddHandler btnServer.Click, Sub()
                                        Dim common As New CommonLibrary.Commons.CommonFunctions
                                        common.BackupDatabase()
                                        LoadHistory()
                                    End Sub
    End Sub

    Protected Overrides Sub OnLoad(ByVal e As EventArgs)
        MyBase.OnLoad(e)
        txtFolder.Text = GtiBackupFolder()
        numKeep.Value = CDec(Math.Max(1, Math.Min(365, GtiNumber(GtiLocalSetting("BackupKeep", "14")))))
        numRemind.Value = CDec(Math.Max(0, Math.Min(90, GtiNumber(GtiLocalSetting("BackupReminderDays", "7")))))
        chkAutomatic.Checked = GtiLocalSetting("BackupAutomatic", "N") = "Y"
        LoadHistory()
    End Sub

    Protected Overrides Sub OnFormClosing(ByVal e As FormClosingEventArgs)
        MyBase.OnFormClosing(e)
        SaveSettings()
    End Sub

    Private Sub SaveSettings()
        Try
            If Trim(txtFolder.Text) <> "" Then GtiSaveLocalSetting("BackupFolder", Trim(txtFolder.Text))
            GtiSaveLocalSetting("BackupKeep", CInt(numKeep.Value).ToString())
            GtiSaveLocalSetting("BackupReminderDays", CInt(numRemind.Value).ToString())
            GtiSaveLocalSetting("BackupAutomatic", If(chkAutomatic.Checked, "Y", "N"))
        Catch ex As Exception
        End Try
    End Sub

    Private Sub LoadHistory()
        Dim last As Date? = GtiLastBackup()
        lblLast.Text = If(last.HasValue, "Last backup: " & last.Value.ToString("dd-MM-yyyy HH:mm"), "No backup has been made yet.")
        lblLast.ForeColor = If(last.HasValue AndAlso (Date.Today - last.Value.Date).TotalDays <= 7, Color.DarkGreen, Color.Firebrick)
        Try
            grid.DataSource = GtiTable("SELECT TOP 50 BackupDate AS [Date], BackupName AS [File], UserName AS [Made by] FROM SystemBackupCatalogue ORDER BY BackupDate DESC, TransactionId DESC")
            If grid.Columns.Contains("Date") Then grid.Columns("Date").DefaultCellStyle.Format = "dd-MM-yyyy HH:mm"
        Catch ex As Exception
        End Try
    End Sub

    Private Sub BackupNow()
        If Trim(txtFolder.Text) = "" Then
            MessageBox.Show("Please choose the folder for the backup files.", Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Exclamation)
            Exit Sub
        End If
        SaveSettings()
        Cursor = Cursors.WaitCursor
        Dim result As GtiBackupResult = GtiRunBackup(Trim(txtFolder.Text))
        If result.Success AndAlso result.LocalFile <> "" Then GtiTrimBackups(Trim(txtFolder.Text), CInt(numKeep.Value))
        Cursor = Cursors.Default
        LoadHistory()
        MessageBox.Show(result.Message, Me.Text, MessageBoxButtons.OK, If(result.Success AndAlso result.LocalFile <> "", MessageBoxIcon.Information, MessageBoxIcon.Warning))
    End Sub

End Class
