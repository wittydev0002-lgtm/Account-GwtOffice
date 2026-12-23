Imports System.IO
Imports CommonLibrary.Commons

''' <summary>
''' Milestone 4: files (Excel sheets, PDF files, scans, pictures) attached to a record. The files are kept in
''' the company database, so they are available on every computer and are part of the backup.
''' </summary>
Module GtiAttachments

    ' Record types
    Public Const GtiAttachCustomer As String = "CUSTOMER"
    Public Const GtiAttachSupplier As String = "SUPPLIER"
    Public Const GtiAttachSupplierInvoice As String = "SUPPLIER INVOICE"
    Public Const GtiAttachProject As String = "PROJECT"
    Public Const GtiAttachJobSheet As String = "JOB SHEET"
    Public Const GtiAttachOrder As String = "PURCHASE ORDER"
    Public Const GtiAttachEquipment As String = "EQUIPMENT"

    ''' <summary>Largest file that can be attached.</summary>
    Public Const GtiMaxAttachmentBytes As Integer = 25 * 1024 * 1024

    Public Function GtiAttachmentCount(ByVal recordType As String, ByVal recordKey As String) As Integer
        Try
            Return CInt(GtiNumber(GtiScalar("SELECT COUNT(*) FROM GtiAttachments WHERE RecordType = ? AND RecordKey = ?", UCase(recordType), recordKey)))
        Catch ex As Exception
            Return 0
        End Try
    End Function

    ''' <summary>Stores a file with a record. Returns an empty text, or the reason why it was not stored.</summary>
    Public Function GtiAddAttachment(ByVal recordType As String, ByVal recordKey As String, ByVal fileName As String, Optional ByVal note As String = "") As String
        Dim info As New FileInfo(fileName)
        If Not info.Exists Then Return "The file was not found."
        If info.Length = 0 Then Return "The file is empty."
        If info.Length > GtiMaxAttachmentBytes Then Return "The file is larger than " & (GtiMaxAttachmentBytes \ (1024 * 1024)) & " MB."
        Dim content As Byte() = File.ReadAllBytes(fileName)
        If note.Length > 200 Then note = note.Substring(0, 200)
        GtiRunLong(Nothing, "INSERT INTO GtiAttachments (RecordType, RecordKey, FileName, FileSize, Note, Content, AddedBy) VALUES (?, ?, ?, ?, ?, ?, ?)",
            UCase(recordType), recordKey, info.Name, content.Length, note, content, strUserName & "")
        GtiLogActivity("GtiAttachments", "File " & info.Name & " attached to " & LCase(recordType) & " " & recordKey)
        Return ""
    End Function

    ''' <summary>Writes an attachment to a folder and returns the full file name.</summary>
    Public Function GtiExportAttachment(ByVal attachmentId As Integer, ByVal folder As String, Optional ByVal fileName As String = Nothing) As String
        Dim table As DataTable = GtiTable("SELECT FileName, Content FROM GtiAttachments WHERE AttachmentId = ?", attachmentId)
        If table.Rows.Count = 0 Then Throw New InvalidOperationException("The attachment no longer exists.")
        If Not Directory.Exists(folder) Then Directory.CreateDirectory(folder)
        Dim target As String = Path.Combine(folder, GtiSafeFileName(If(fileName, Convert.ToString(table.Rows(0)("FileName")))))
        File.WriteAllBytes(target, DirectCast(table.Rows(0)("Content"), Byte()))
        Return target
    End Function

    Private Function SizeText(ByVal bytes As Double) As String
        If bytes >= 1024 * 1024 Then Return (bytes / (1024 * 1024)).ToString("0.0") & " MB"
        Return Math.Max(1, Math.Round(bytes / 1024)).ToString("0") & " KB"
    End Function

    ''' <summary>Shows the files of a record: add, open, save a copy, remove.</summary>
    Public Sub GtiShowAttachments(ByVal owner As Form, ByVal recordType As String, ByVal recordKey As String, ByVal caption As String)
        If Trim(recordKey & "") = "" Then Exit Sub
        Using window As New Form()
            window.Name = "frmGtiAttachments"
            window.Text = "Attachments - " & caption
            window.Font = New Font("Segoe UI", 9.0F)
            window.StartPosition = FormStartPosition.CenterParent
            window.ClientSize = New Size(760, 400)
            window.MinimizeBox = False
            window.ShowInTaskbar = False
            window.ShowIcon = False
            window.AllowDrop = True

            Dim note As New Label() With {.Dock = DockStyle.Top, .Height = 30, .Padding = New Padding(8, 8, 8, 0), .ForeColor = Color.DimGray,
                .Text = "Excel sheets, PDF files, scans and pictures that belong to this record. You can also drag files into this window."}
            Dim grid As New DataGridView() With {.Name = "gridAttachments", .Dock = DockStyle.Fill}
            GtiStyleListGrid(grid)
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
            Dim bottom As New Panel() With {.Width = window.ClientSize.Width, .Dock = DockStyle.Bottom, .Height = 44}
            Dim btnAdd As New Button() With {.Name = "btnAdd", .Text = "Add file..."}
            btnAdd.SetBounds(10, 8, 90, 28)
            Dim btnOpen As New Button() With {.Name = "btnOpen", .Text = "Open"}
            btnOpen.SetBounds(106, 8, 80, 28)
            Dim btnSave As New Button() With {.Name = "btnSaveCopy", .Text = "Save a copy..."}
            btnSave.SetBounds(192, 8, 110, 28)
            Dim btnRemove As New Button() With {.Name = "btnRemove", .Text = "Remove"}
            btnRemove.SetBounds(308, 8, 80, 28)
            Dim btnClose As New Button() With {.Name = "btnClose", .Text = "Close", .Anchor = AnchorStyles.Top Or AnchorStyles.Right}
            btnClose.SetBounds(window.ClientSize.Width - 100, 8, 90, 28)
            bottom.Controls.AddRange(New Control() {btnAdd, btnOpen, btnSave, btnRemove, btnClose})
            window.Controls.Add(grid)
            window.Controls.Add(note)
            window.Controls.Add(bottom)
            window.CancelButton = btnClose

            Dim load As Action = Sub()
                                     Dim table As DataTable = GtiTable("SELECT AttachmentId, FileName AS [File], FileSize, Note, AddedOn AS [Added on], AddedBy AS [Added by] " _
                                         & "FROM GtiAttachments WHERE RecordType = ? AND RecordKey = ? ORDER BY AttachmentId", UCase(recordType), recordKey)
                                     table.Columns.Add("Size", GetType(String))
                                     For Each row As DataRow In table.Rows
                                         row("Size") = SizeText(GtiNumber(row("FileSize")))
                                     Next
                                     table.Columns("Size").SetOrdinal(3)
                                     grid.DataSource = table
                                     If grid.Columns.Contains("AttachmentId") Then grid.Columns("AttachmentId").Visible = False
                                     If grid.Columns.Contains("FileSize") Then grid.Columns("FileSize").Visible = False
                                     If grid.Columns.Contains("Added on") Then grid.Columns("Added on").DefaultCellStyle.Format = "dd-MM-yyyy HH:mm"
                                 End Sub
            Dim selectedId As Func(Of Integer) = Function() As Integer
                                                     Dim text As String = GtiSelectedCell(grid, "AttachmentId")
                                                     If text = "" Then Return 0
                                                     Return CInt(text)
                                                 End Function
            Dim addFiles As Action(Of String()) =
                Sub(files As String())
                    Dim problems As New List(Of String)
                    window.Cursor = Cursors.WaitCursor
                    For Each file As String In files
                        Try
                            Dim problem As String = GtiAddAttachment(recordType, recordKey, file)
                            If problem <> "" Then problems.Add(Path.GetFileName(file) & ": " & problem)
                        Catch ex As Exception
                            problems.Add(Path.GetFileName(file) & ": " & ex.Message)
                        End Try
                    Next
                    window.Cursor = Cursors.Default
                    load()
                    If problems.Count > 0 Then
                        MessageBox.Show(window, "Not attached:" & vbCrLf & vbCrLf & String.Join(vbCrLf, problems.ToArray()), window.Text, MessageBoxButtons.OK, MessageBoxIcon.Exclamation)
                    End If
                End Sub
            Dim open As Action = Sub()
                                     Dim id As Integer = selectedId()
                                     If id = 0 Then Exit Sub
                                     Try
                                         Dim folder As String = Path.Combine(Path.Combine(Path.GetTempPath(), "GtiAirAttachments"), id.ToString())
                                         Process.Start(GtiExportAttachment(id, folder))
                                     Catch ex As Exception
                                         MessageBox.Show(window, "The file could not be opened." & vbCrLf & vbCrLf & ex.Message, window.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
                                     End Try
                                 End Sub

            AddHandler btnClose.Click, Sub() window.Close()
            AddHandler btnAdd.Click, Sub()
                                         Using dialog As New OpenFileDialog()
                                             dialog.Title = "Attach files"
                                             dialog.Multiselect = True
                                             dialog.Filter = "All files (*.*)|*.*|Excel (*.xls;*.xlsx;*.csv)|*.xls;*.xlsx;*.csv|PDF (*.pdf)|*.pdf|Pictures (*.jpg;*.jpeg;*.png)|*.jpg;*.jpeg;*.png"
                                             If dialog.ShowDialog(window) = DialogResult.OK Then addFiles(dialog.FileNames)
                                         End Using
                                     End Sub
            AddHandler btnOpen.Click, Sub() open()
            AddHandler grid.CellDoubleClick, Sub(sender As Object, e As DataGridViewCellEventArgs)
                                                 If e.RowIndex >= 0 Then open()
                                             End Sub
            AddHandler btnSave.Click, Sub()
                                          Dim id As Integer = selectedId()
                                          If id = 0 Then Exit Sub
                                          Using dialog As New SaveFileDialog()
                                              dialog.FileName = GtiSelectedCell(grid, "File")
                                              dialog.Filter = "All files (*.*)|*.*"
                                              If dialog.ShowDialog(window) <> DialogResult.OK Then Exit Sub
                                              Try
                                                  GtiExportAttachment(id, Path.GetDirectoryName(dialog.FileName), Path.GetFileName(dialog.FileName))
                                              Catch ex As Exception
                                                  MessageBox.Show(window, "The file could not be saved." & vbCrLf & vbCrLf & ex.Message, window.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
                                              End Try
                                          End Using
                                      End Sub
            AddHandler btnRemove.Click, Sub()
                                            Dim id As Integer = selectedId()
                                            If id = 0 Then Exit Sub
                                            Dim name As String = GtiSelectedCell(grid, "File")
                                            If MessageBox.Show(window, "Remove " & name & " from this record?" & vbCrLf & vbCrLf & "The stored file is deleted.", window.Text,
                                                    MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) <> DialogResult.Yes Then Exit Sub
                                            GtiExecute("DELETE FROM GtiAttachments WHERE AttachmentId = ?", id)
                                            GtiLogActivity("GtiAttachments", "File " & name & " removed from " & LCase(recordType) & " " & recordKey)
                                            load()
                                        End Sub
            AddHandler window.DragEnter, Sub(sender As Object, e As DragEventArgs)
                                             If e.Data.GetDataPresent(DataFormats.FileDrop) Then e.Effect = DragDropEffects.Copy
                                         End Sub
            AddHandler window.DragDrop, Sub(sender As Object, e As DragEventArgs)
                                            Dim files As String() = TryCast(e.Data.GetData(DataFormats.FileDrop), String())
                                            If files IsNot Nothing Then addFiles(files)
                                        End Sub
            load()
            window.ShowDialog(owner)
        End Using
    End Sub

End Module
