Imports System.IO
Imports System.Drawing.Drawing2D
Imports CommonLibrary.Commons

''' <summary>
''' Pictures that belong to the story of an invoice, a quotation or a pro forma invoice. They are kept in the company
''' database and are printed as small pictures under the notes of the document, each with its own caption.
''' </summary>
Module GtiDocumentPictures

    ''' <summary>Most pictures one document can carry.</summary>
    Public Const GtiMaxDocumentPictures As Integer = 12
    ''' <summary>Longest side of a stored picture, in pixels.</summary>
    Public Const GtiDocumentPictureSide As Integer = 1200

    Public Class GtiDocumentPicture
        Public PictureId As Integer
        Public Caption As String = ""
        Public Bytes As Byte()
    End Class

    ''' <summary>True for the documents that can carry pictures.</summary>
    Public Function GtiDocumentHasPictures(ByVal documentType As String) As Boolean
        Dim type As String = UCase(Trim(documentType & ""))
        Return type = GtiDocInvoice OrElse type = GtiDocQuotation OrElse type = GtiDocProforma
    End Function

    Public Sub GtiEnsureDocumentPictureSchema()
        If GtiTableExists("GtiDocumentPictures") Then Exit Sub
        GtiExecute("CREATE TABLE GtiDocumentPictures (" _
            & "PictureId INT IDENTITY(1,1) NOT NULL PRIMARY KEY, " _
            & "DocumentType NVARCHAR(20) NOT NULL, " _
            & "DocumentNumber INT NOT NULL, " _
            & "SortOrder INT NOT NULL DEFAULT 0, " _
            & "Caption NVARCHAR(200) NOT NULL DEFAULT '', " _
            & "Picture VARBINARY(MAX) NOT NULL, " _
            & "AddedOn DATETIME NOT NULL DEFAULT GETDATE(), " _
            & "AddedBy NVARCHAR(100) NOT NULL DEFAULT '')")
        GtiExecute("CREATE INDEX IX_GtiDocumentPictures_Document ON GtiDocumentPictures (DocumentType, DocumentNumber)")
    End Sub

    Public Function GtiDocumentPictureCount(ByVal documentType As String, ByVal documentNumber As Long) As Integer
        Try
            Return CInt(GtiNumber(GtiScalar("SELECT COUNT(*) FROM GtiDocumentPictures WHERE DocumentType = ? AND DocumentNumber = ?", UCase(documentType), CInt(documentNumber))))
        Catch ex As Exception
            Return 0
        End Try
    End Function

    ''' <summary>The pictures of a document, in the order they are printed.</summary>
    Public Function GtiLoadDocumentPictures(ByVal documentType As String, ByVal documentNumber As Long) As List(Of GtiDocumentPicture)
        Dim list As New List(Of GtiDocumentPicture)
        Dim table As DataTable = GtiTable("SELECT PictureId, Caption, Picture FROM GtiDocumentPictures WHERE DocumentType = ? AND DocumentNumber = ? " _
            & "ORDER BY SortOrder, PictureId", UCase(documentType), CInt(documentNumber))
        For Each row As DataRow In table.Rows
            Dim bytes As Byte() = TryCast(row("Picture"), Byte())
            If bytes Is Nothing OrElse bytes.Length = 0 Then Continue For
            list.Add(New GtiDocumentPicture() With {.PictureId = CInt(row("PictureId")), .Caption = Trim(Convert.ToString(row("Caption"))), .Bytes = bytes})
        Next
        Return list
    End Function

    ''' <summary>Adds a picture file to a document. Returns an empty text, or the reason why it was not added.</summary>
    Public Function GtiAddDocumentPicture(ByVal documentType As String, ByVal documentNumber As Long, ByVal fileName As String, Optional ByVal caption As String = "") As String
        If GtiDocumentPictureCount(documentType, documentNumber) >= GtiMaxDocumentPictures Then
            Return "A document can carry at most " & GtiMaxDocumentPictures & " pictures."
        End If
        Dim bytes As Byte()
        Try
            Using picture As Image = GtiLoadPicture(File.ReadAllBytes(fileName))
                bytes = GtiResizeToJpeg(picture, GtiDocumentPictureSide, 85)
            End Using
        Catch ex As Exception
            Return "This file is not a picture the program can read."
        End Try
        If caption.Length > 200 Then caption = caption.Substring(0, 200)
        Dim order As Integer = CInt(GtiNumber(GtiScalar("SELECT ISNULL(MAX(SortOrder), 0) FROM GtiDocumentPictures WHERE DocumentType = ? AND DocumentNumber = ?",
            UCase(documentType), CInt(documentNumber)))) + 1
        GtiRunLong(Nothing, "INSERT INTO GtiDocumentPictures (DocumentType, DocumentNumber, SortOrder, Caption, Picture, AddedBy) VALUES (?, ?, ?, ?, ?, ?)",
            UCase(documentType), CInt(documentNumber), order, caption, bytes, strUserName & "")
        GtiLogActivity("GtiDocumentPictures", "Picture added to " & LCase(documentType) & " " & documentNumber)
        Return ""
    End Function

    ''' <summary>Keeps only a part of a stored picture. The area is given in pixels of the stored picture.</summary>
    Public Sub GtiCropDocumentPicture(ByVal pictureId As Integer, ByVal area As Rectangle)
        Dim stored As Byte() = TryCast(GtiScalar("SELECT Picture FROM GtiDocumentPictures WHERE PictureId = ?", pictureId), Byte())
        If stored Is Nothing Then Exit Sub
        Dim bytes As Byte()
        Using source As Image = GtiImageFromBytes(stored)
            If source Is Nothing Then Exit Sub
            area.Intersect(New Rectangle(0, 0, source.Width, source.Height))
            If area.Width < 8 OrElse area.Height < 8 Then Exit Sub
            Using part As New Bitmap(area.Width, area.Height, Imaging.PixelFormat.Format24bppRgb)
                Using g As Graphics = Graphics.FromImage(part)
                    g.DrawImage(source, New Rectangle(0, 0, area.Width, area.Height), area, GraphicsUnit.Pixel)
                End Using
                bytes = GtiResizeToJpeg(part, GtiDocumentPictureSide, 90)
            End Using
        End Using
        GtiRunLong(Nothing, "UPDATE GtiDocumentPictures SET Picture = ? WHERE PictureId = ?", bytes, pictureId)
    End Sub

    ''' <summary>Copies the pictures of one document to another, for example from a quote to the pro forma made from it.</summary>
    Public Sub GtiCopyDocumentPictures(ByVal fromType As String, ByVal fromNumber As Long, ByVal toType As String, ByVal toNumber As Long)
        If fromNumber <= 0 OrElse toNumber <= 0 Then Exit Sub
        If GtiDocumentPictureCount(toType, toNumber) > 0 Then Exit Sub
        GtiExecute("INSERT INTO GtiDocumentPictures (DocumentType, DocumentNumber, SortOrder, Caption, Picture, AddedBy) " _
            & "SELECT ?, ?, SortOrder, Caption, Picture, ? FROM GtiDocumentPictures WHERE DocumentType = ? AND DocumentNumber = ? ORDER BY SortOrder, PictureId",
            UCase(toType), CInt(toNumber), strUserName & "", UCase(fromType), CInt(fromNumber))
    End Sub

    ''' <summary>Shows the pictures of a document: add, crop, caption, order, remove. Returns True when something was changed.</summary>
    Public Function GtiShowDocumentPictures(ByVal owner As Form, ByVal documentType As String, ByVal documentNumber As Long, ByVal caption As String) As Boolean
        Using window As New frmGtiDocumentPictures(documentType, documentNumber, caption)
            window.ShowDialog(owner)
            Return window.Changed
        End Using
    End Function

End Module

''' <summary>The pictures of one document.</summary>
Public Class frmGtiDocumentPictures
    Inherits Form

    Private ReadOnly documentType As String
    Private ReadOnly documentNumber As Long
    Private ReadOnly list As New ListView()
    Private ReadOnly thumbnails As New ImageList()
    Private ReadOnly txtCaption As New TextBox()
    Private ReadOnly lblCount As New Label()
    Private pictures As New List(Of GtiDocumentPictures.GtiDocumentPicture)
    Private showing As Boolean

    ''' <summary>True when a picture was added, changed or removed.</summary>
    Public Changed As Boolean

    Public Sub New(ByVal type As String, ByVal number As Long, ByVal caption As String)
        documentType = UCase(type)
        documentNumber = number
        Me.Name = "frmGtiDocumentPictures"
        Me.Text = "Pictures - " & caption
        Me.Font = New Font("Segoe UI", 9.0F)
        Me.StartPosition = FormStartPosition.CenterParent
        Me.ClientSize = New Size(780, 470)
        Me.MinimumSize = New Size(700, 400)
        Me.MinimizeBox = False
        Me.ShowInTaskbar = False
        Me.ShowIcon = False
        Me.AllowDrop = True

        Dim note As New Label() With {.Dock = DockStyle.Top, .Height = 30, .Padding = New Padding(8, 8, 8, 0), .ForeColor = Color.DimGray,
            .Text = "Pictures printed under the notes of this document. Select a picture to crop it or to type its caption."}

        thumbnails.ImageSize = New Size(150, 110)
        thumbnails.ColorDepth = ColorDepth.Depth24Bit
        list.Name = "listPictures"
        list.Dock = DockStyle.Fill
        list.View = View.LargeIcon
        list.LargeImageList = thumbnails
        list.MultiSelect = False
        list.HideSelection = False

        Dim captionBar As New Panel() With {.Width = Me.ClientSize.Width, .Dock = DockStyle.Bottom, .Height = 36}
        Dim lblCaption As New Label() With {.Text = "Caption", .AutoSize = True, .Location = New Point(10, 10)}
        txtCaption.Name = "txtCaption"
        txtCaption.MaxLength = 200
        txtCaption.Anchor = AnchorStyles.Top Or AnchorStyles.Left Or AnchorStyles.Right
        txtCaption.SetBounds(66, 6, Me.ClientSize.Width - 76, 23)
        captionBar.Controls.AddRange(New Control() {lblCaption, txtCaption})

        Dim bottom As New Panel() With {.Width = Me.ClientSize.Width, .Dock = DockStyle.Bottom, .Height = 44}
        Dim left As Integer = 10
        Dim add As Func(Of String, String, Integer, Button) =
            Function(name As String, text As String, width As Integer) As Button
                Dim button As New Button() With {.Name = name, .Text = text}
                button.SetBounds(left, 8, width, 28)
                bottom.Controls.Add(button)
                left += width + 6
                Return button
            End Function
        Dim btnAdd As Button = add("btnAdd", "Add pictures...", 110)
        Dim btnCrop As Button = add("btnCrop", "Crop...", 76)
        Dim btnUp As Button = add("btnEarlier", "Move earlier", 96)
        Dim btnDown As Button = add("btnLater", "Move later", 90)
        Dim btnRemove As Button = add("btnRemove", "Remove", 76)
        lblCount.Name = "lblCount"
        lblCount.AutoSize = True
        lblCount.ForeColor = Color.DimGray
        lblCount.Location = New Point(left + 6, 14)
        bottom.Controls.Add(lblCount)
        Dim btnClose As New Button() With {.Name = "btnClose", .Text = "Close", .Anchor = AnchorStyles.Top Or AnchorStyles.Right}
        btnClose.SetBounds(Me.ClientSize.Width - 100, 8, 90, 28)
        bottom.Controls.Add(btnClose)

        Me.Controls.Add(list)
        Me.Controls.Add(note)
        Me.Controls.Add(captionBar)
        Me.Controls.Add(bottom)
        Me.CancelButton = btnClose

        AddHandler btnClose.Click, Sub() Me.Close()
        AddHandler btnAdd.Click, Sub()
                                     Using dialog As New OpenFileDialog()
                                         dialog.Title = "Add pictures"
                                         dialog.Multiselect = True
                                         dialog.Filter = "Pictures (*.jpg;*.jpeg;*.png;*.bmp;*.gif)|*.jpg;*.jpeg;*.png;*.bmp;*.gif"
                                         If dialog.ShowDialog(Me) = DialogResult.OK Then AddFiles(dialog.FileNames)
                                     End Using
                                 End Sub
        AddHandler btnCrop.Click, Sub() CropSelected()
        AddHandler list.ItemActivate, Sub() CropSelected()
        AddHandler btnUp.Click, Sub() MoveSelected(-1)
        AddHandler btnDown.Click, Sub() MoveSelected(1)
        AddHandler btnRemove.Click, Sub() RemoveSelected()
        AddHandler list.SelectedIndexChanged, Sub() ShowCaption()
        AddHandler txtCaption.Leave, Sub() SaveCaption()
        AddHandler Me.DragEnter, Sub(sender As Object, e As DragEventArgs)
                                     If e.Data.GetDataPresent(DataFormats.FileDrop) Then e.Effect = DragDropEffects.Copy
                                 End Sub
        AddHandler Me.DragDrop, Sub(sender As Object, e As DragEventArgs)
                                    Dim files As String() = TryCast(e.Data.GetData(DataFormats.FileDrop), String())
                                    If files IsNot Nothing Then AddFiles(files)
                                End Sub
    End Sub

    Protected Overrides Sub OnLoad(ByVal e As EventArgs)
        MyBase.OnLoad(e)
        LoadPictures(0)
    End Sub

    Protected Overrides Sub OnFormClosing(ByVal e As FormClosingEventArgs)
        SaveCaption()
        MyBase.OnFormClosing(e)
    End Sub

    Public ReadOnly Property SelectedIndex As Integer
        Get
            If list.SelectedIndices.Count = 0 Then Return -1
            Return list.SelectedIndices(0)
        End Get
    End Property

    ''' <summary>Reads the pictures again and selects one of them.</summary>
    Public Sub LoadPictures(ByVal selectIndex As Integer)
        showing = True
        pictures = GtiLoadDocumentPictures(documentType, documentNumber)
        list.BeginUpdate()
        list.Items.Clear()
        thumbnails.Images.Clear()
        For i As Integer = 0 To pictures.Count - 1
            Using picture As Image = GtiImageFromBytes(pictures(i).Bytes)
                thumbnails.Images.Add(MakeThumbnail(picture))
            End Using
            list.Items.Add(New ListViewItem(If(pictures(i).Caption = "", "Picture " & (i + 1), pictures(i).Caption), i))
        Next
        list.EndUpdate()
        lblCount.Text = pictures.Count & " of " & GtiMaxDocumentPictures
        showing = False
        If pictures.Count > 0 Then
            list.Items(Math.Max(0, Math.Min(pictures.Count - 1, selectIndex))).Selected = True
        End If
        ShowCaption()
    End Sub

    Private Function MakeThumbnail(ByVal picture As Image) As Bitmap
        Dim size As Size = thumbnails.ImageSize
        Dim bmp As New Bitmap(size.Width, size.Height)
        Using g As Graphics = Graphics.FromImage(bmp)
            g.Clear(Color.White)
            If picture IsNot Nothing Then
                g.InterpolationMode = InterpolationMode.HighQualityBicubic
                Dim scale As Single = Math.Min(CSng(size.Width) / picture.Width, CSng(size.Height) / picture.Height)
                Dim width As Single = picture.Width * scale
                Dim height As Single = picture.Height * scale
                g.DrawImage(picture, (size.Width - width) / 2, (size.Height - height) / 2, width, height)
            End If
        End Using
        Return bmp
    End Function

    Private shownId As Integer

    Private Sub ShowCaption()
        If showing Then Exit Sub
        SaveCaption()
        Dim index As Integer = SelectedIndex
        showing = True
        If index < 0 Then
            shownId = 0
            txtCaption.Text = ""
            txtCaption.Enabled = False
        Else
            shownId = pictures(index).PictureId
            txtCaption.Text = pictures(index).Caption
            txtCaption.Enabled = True
        End If
        showing = False
    End Sub

    ''' <summary>Stores the caption that was typed for the picture it was typed for.</summary>
    Public Sub SaveCaption()
        If showing OrElse shownId = 0 Then Exit Sub
        Dim text As String = Trim(txtCaption.Text)
        For i As Integer = 0 To pictures.Count - 1
            If pictures(i).PictureId <> shownId Then Continue For
            If pictures(i).Caption = text Then Exit Sub
            Try
                GtiExecute("UPDATE GtiDocumentPictures SET Caption = ? WHERE PictureId = ?", text, shownId)
                pictures(i).Caption = text
                If i < list.Items.Count Then list.Items(i).Text = If(text = "", "Picture " & (i + 1), text)
                Changed = True
            Catch ex As Exception
                MessageBox.Show(Me, "The caption could not be saved." & vbCrLf & vbCrLf & ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
            End Try
            Exit Sub
        Next
    End Sub

    ''' <summary>Adds picture files (also used by the tests).</summary>
    Public Sub AddFiles(ByVal files As String())
        SaveCaption()
        Dim problems As New List(Of String)
        Cursor = Cursors.WaitCursor
        For Each fileName As String In files
            Try
                Dim problem As String = GtiAddDocumentPicture(documentType, documentNumber, fileName)
                If problem = "" Then Changed = True Else problems.Add(Path.GetFileName(fileName) & ": " & problem)
            Catch ex As Exception
                problems.Add(Path.GetFileName(fileName) & ": " & ex.Message)
            End Try
        Next
        Cursor = Cursors.Default
        LoadPictures(Integer.MaxValue)
        If problems.Count > 0 Then
            MessageBox.Show(Me, "Not added:" & vbCrLf & vbCrLf & String.Join(vbCrLf, problems.ToArray()), Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Exclamation)
        End If
    End Sub

    Private Sub CropSelected()
        Dim index As Integer = SelectedIndex
        If index < 0 Then Exit Sub
        SaveCaption()
        Using picture As Image = GtiImageFromBytes(pictures(index).Bytes)
            If picture Is Nothing Then Exit Sub
            Using dialog As New frmGtiCropPicture(picture)
                If dialog.ShowDialog(Me) <> DialogResult.OK Then Exit Sub
                Try
                    GtiCropDocumentPicture(pictures(index).PictureId, dialog.Selection)
                    Changed = True
                Catch ex As Exception
                    MessageBox.Show(Me, "The picture could not be cropped." & vbCrLf & vbCrLf & ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
                End Try
            End Using
        End Using
        LoadPictures(index)
    End Sub

    ''' <summary>Moves the selected picture one place earlier (-1) or later (1).</summary>
    Public Sub MoveSelected(ByVal by As Integer)
        Dim index As Integer = SelectedIndex
        Dim target As Integer = index + by
        If index < 0 OrElse target < 0 OrElse target >= pictures.Count Then Exit Sub
        SaveCaption()
        Dim moved As GtiDocumentPictures.GtiDocumentPicture = pictures(index)
        pictures.RemoveAt(index)
        pictures.Insert(target, moved)
        For i As Integer = 0 To pictures.Count - 1
            GtiExecute("UPDATE GtiDocumentPictures SET SortOrder = ? WHERE PictureId = ?", i + 1, pictures(i).PictureId)
        Next
        Changed = True
        LoadPictures(target)
    End Sub

    Private Sub RemoveSelected()
        Dim index As Integer = SelectedIndex
        If index < 0 Then Exit Sub
        If MessageBox.Show(Me, "Remove this picture from the document?", Me.Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2) <> DialogResult.Yes Then Exit Sub
        RemoveAt(index)
    End Sub

    ''' <summary>Removes a picture without asking (also used by the tests).</summary>
    Public Sub RemoveAt(ByVal index As Integer)
        If index < 0 OrElse index >= pictures.Count Then Exit Sub
        shownId = 0
        GtiExecute("DELETE FROM GtiDocumentPictures WHERE PictureId = ?", pictures(index).PictureId)
        GtiLogActivity("GtiDocumentPictures", "Picture removed from " & LCase(documentType) & " " & documentNumber)
        Changed = True
        LoadPictures(index)
    End Sub

End Class

''' <summary>Crop window: the part of the picture to keep is drawn with the mouse.</summary>
Public Class frmGtiCropPicture
    Inherits Form

    Private ReadOnly picture As Image
    Private ReadOnly canvas As New Panel()
    Private dragStart As Point
    Private dragging As Boolean
    Private marked As Rectangle       ' on the canvas

    ''' <summary>The chosen part, in pixels of the picture.</summary>
    Public Selection As Rectangle

    Public Sub New(ByVal source As Image)
        picture = source
        Me.Name = "frmGtiCropPicture"
        Me.Text = "Crop picture"
        Me.Font = New Font("Segoe UI", 9.0F)
        Me.StartPosition = FormStartPosition.CenterParent
        Me.ClientSize = New Size(820, 620)
        Me.MinimizeBox = False
        Me.ShowInTaskbar = False
        Me.ShowIcon = False

        Dim note As New Label() With {.Dock = DockStyle.Top, .Height = 28, .Padding = New Padding(8, 7, 8, 0), .ForeColor = Color.DimGray,
            .Text = "Drag with the mouse over the part of the picture you want to keep, then click Crop."}
        Dim bottom As New Panel() With {.Width = Me.ClientSize.Width, .Dock = DockStyle.Bottom, .Height = 44}
        Dim btnOk As New Button() With {.Name = "btnCrop", .Text = "Crop", .Anchor = AnchorStyles.Top Or AnchorStyles.Right}
        btnOk.SetBounds(Me.ClientSize.Width - 196, 8, 90, 28)
        Dim btnCancel As New Button() With {.Name = "btnCancel", .Text = "Cancel", .Anchor = AnchorStyles.Top Or AnchorStyles.Right, .DialogResult = DialogResult.Cancel}
        btnCancel.SetBounds(Me.ClientSize.Width - 100, 8, 90, 28)
        bottom.Controls.AddRange(New Control() {btnOk, btnCancel})
        canvas.Name = "canvas"
        canvas.Dock = DockStyle.Fill
        canvas.BackColor = Color.FromArgb(60, 60, 60)
        canvas.Cursor = Cursors.Cross
        GetType(Panel).GetProperty("DoubleBuffered", Reflection.BindingFlags.Instance Or Reflection.BindingFlags.NonPublic).SetValue(canvas, True, Nothing)
        Me.Controls.Add(canvas)
        Me.Controls.Add(note)
        Me.Controls.Add(bottom)
        Me.CancelButton = btnCancel
        Me.AcceptButton = btnOk

        AddHandler canvas.Paint, AddressOf PaintCanvas
        AddHandler canvas.Resize, Sub()
                                      marked = Rectangle.Empty
                                      canvas.Invalidate()
                                  End Sub
        AddHandler canvas.MouseDown, Sub(sender As Object, e As MouseEventArgs)
                                         If e.Button <> MouseButtons.Left Then Exit Sub
                                         dragging = True
                                         dragStart = e.Location
                                         marked = Rectangle.Empty
                                         canvas.Invalidate()
                                     End Sub
        AddHandler canvas.MouseMove, Sub(sender As Object, e As MouseEventArgs)
                                         If Not dragging Then Exit Sub
                                         MarkArea(dragStart, e.Location)
                                     End Sub
        AddHandler canvas.MouseUp, Sub(sender As Object, e As MouseEventArgs)
                                       dragging = False
                                   End Sub
        AddHandler btnOk.Click, Sub()
                                    Selection = PictureArea()
                                    If Selection.Width < 8 OrElse Selection.Height < 8 Then
                                        MessageBox.Show(Me, "Please drag over the part of the picture you want to keep first.", Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Information)
                                        Exit Sub
                                    End If
                                    Me.DialogResult = DialogResult.OK
                                End Sub
    End Sub

    ' Where the picture is drawn on the canvas.
    Private Function Shown() As RectangleF
        Dim room As New RectangleF(10, 10, Math.Max(20, canvas.ClientSize.Width - 20), Math.Max(20, canvas.ClientSize.Height - 20))
        Dim scale As Single = Math.Min(room.Width / picture.Width, room.Height / picture.Height)
        Dim width As Single = picture.Width * scale
        Dim height As Single = picture.Height * scale
        Return New RectangleF(room.Left + (room.Width - width) / 2, room.Top + (room.Height - height) / 2, width, height)
    End Function

    ''' <summary>Marks the area between two points of the canvas (also used by the tests).</summary>
    Public Sub MarkArea(ByVal first As Point, ByVal second As Point)
        Dim area As Rectangle = Rectangle.FromLTRB(Math.Min(first.X, second.X), Math.Min(first.Y, second.Y), Math.Max(first.X, second.X), Math.Max(first.Y, second.Y))
        area.Intersect(Rectangle.Round(Shown()))
        marked = area
        canvas.Invalidate()
    End Sub

    ''' <summary>Marks a part of the picture given as fractions of its width and height (used by the tests).</summary>
    Public Sub MarkFraction(ByVal left As Single, ByVal top As Single, ByVal right As Single, ByVal bottom As Single)
        Dim s As RectangleF = Shown()
        MarkArea(New Point(CInt(s.Left + s.Width * left), CInt(s.Top + s.Height * top)), New Point(CInt(s.Left + s.Width * right), CInt(s.Top + s.Height * bottom)))
    End Sub

    ''' <summary>The marked area in pixels of the picture.</summary>
    Public Function PictureArea() As Rectangle
        If marked.Width <= 0 OrElse marked.Height <= 0 Then Return Rectangle.Empty
        Dim s As RectangleF = Shown()
        Dim scale As Single = picture.Width / s.Width
        Dim area As New Rectangle(CInt(Math.Round((marked.Left - s.Left) * scale)), CInt(Math.Round((marked.Top - s.Top) * scale)),
            CInt(Math.Round(marked.Width * scale)), CInt(Math.Round(marked.Height * scale)))
        area.Intersect(New Rectangle(0, 0, picture.Width, picture.Height))
        Return area
    End Function

    Private Sub PaintCanvas(ByVal sender As Object, ByVal e As PaintEventArgs)
        Dim s As RectangleF = Shown()
        e.Graphics.InterpolationMode = InterpolationMode.HighQualityBilinear
        e.Graphics.DrawImage(picture, s)
        If marked.Width > 0 AndAlso marked.Height > 0 Then
            ' Everything outside the marked part is darkened.
            Using shade As New SolidBrush(Color.FromArgb(140, 0, 0, 0))
                Using region As New Region(s)
                    region.Exclude(marked)
                    e.Graphics.FillRegion(shade, region)
                End Using
            End Using
            Using pen As New Pen(Color.White, 1.5F) With {.DashStyle = DashStyle.Dash}
                e.Graphics.DrawRectangle(pen, marked)
            End Using
        End If
    End Sub

End Class
