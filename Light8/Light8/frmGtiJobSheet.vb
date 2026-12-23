Imports System.Data.OleDb
Imports System.IO
Imports CommonLibrary.Commons

''' <summary>
''' One job sheet: who it is for, what has to be done, the work done, labour hours, materials used,
''' up to five photos, and the customer's sign-off with the place where it was signed.
''' </summary>
Public Class frmGtiJobSheet
    Inherits Form

    Private Class PhotoItem
        Public PhotoId As Integer
        Public Caption As String = ""
        Public Photo As Byte()          ' only filled for a photo that was added on this screen
        Public Thumbnail As Byte()
        Public Tile As Panel
        Public CaptionBox As TextBox
    End Class

    Private jobNumber As Integer
    Private ReadOnly photos As New List(Of PhotoItem)
    Private ReadOnly removedPhotoIds As New List(Of Integer)
    Private selectedPhoto As PhotoItem
    Private signature As Byte()
    Private signatureChanged As Boolean = False
    Private signedOn As Date?
    Private startedOn As Date?
    Private completedOn As Date?
    Private latitude As Double?
    Private longitude As Double?
    Private loadedStatus As String = ""
    Private dirty As Boolean = False
    Private loading As Boolean = True
    Private customerNumbers As New List(Of String)
    Private customerNames As New List(Of String)
    Private customerTip As ToolTip
    ' The site address that was filled in from the customer's own address (not typed by the user).
    Private defaultedAddress As String = ""

    Private lblNumber As New Label()
    Private dpDate As New DateTimePicker()
    Private WithEvents cboStatus As New ComboBox()
    Private cboType As New ComboBox()
    Private cboTechnician As New ComboBox()
    Private dpScheduled As New DateTimePicker()
    Private tabs As New TabControl()

    Private WithEvents cboCustomer As New ComboBox()
    Private WithEvents cboProject As New ComboBox()
    Private txtSiteName As New TextBox()
    Private txtSiteAddress As New TextBox()
    Private txtContact As New TextBox()
    Private txtPhone As New TextBox()
    Private txtDescription As New TextBox()

    Private txtWorkDone As New TextBox()
    Private txtNotes As New TextBox()
    Private WithEvents gridLabour As New DataGridView()
    Private lblHours As New Label()
    Private WithEvents btnAddLabour As New Button()
    Private WithEvents btnRemoveLabour As New Button()

    Private WithEvents gridMaterials As New DataGridView()
    Private WithEvents btnAddMaterial As New Button()
    Private WithEvents btnRemoveMaterial As New Button()

    Private flowPhotos As New FlowLayoutPanel()
    Private WithEvents btnAddPhoto As New Button()
    Private WithEvents btnRemovePhoto As New Button()
    Private WithEvents btnViewPhoto As New Button()
    Private lblPhotoCount As New Label()

    Private txtSignedBy As New TextBox()
    Private picSignature As New PictureBox()
    Private lblSignedOn As New Label()
    Private WithEvents btnSign As New Button()
    Private WithEvents btnClearSignature As New Button()
    Private txtLocation As New TextBox()
    Private lblCoordinates As New Label()
    Private WithEvents btnMap As New Button()
    Private lblTimes As New Label()

    Private WithEvents btnSave As New Button()
    Private WithEvents btnSaveClose As New Button()
    Private WithEvents btnPrint As New Button()
    Private WithEvents btnClose As New Button()

    Private Const NoProject As String = "(no project)"

    Public Sub New(ByVal number As Integer)
        jobNumber = number
        Me.Name = "frmGtiJobSheet"
        Me.Text = "Job Sheet"
        Me.Font = New Font("Segoe UI", 9.0F)
        Me.BackColor = Color.White
        Me.ClientSize = New Size(900, 640)
        Me.FormBorderStyle = FormBorderStyle.FixedDialog
        Me.MaximizeBox = False : Me.MinimizeBox = False
        Me.ShowInTaskbar = False
        Me.StartPosition = FormStartPosition.CenterParent

        ' --- header -------------------------------------------------------------
        lblNumber.Name = "lblJobNumber"
        lblNumber.SetBounds(12, 10, 300, 24)
        lblNumber.Font = New Font("Segoe UI", 12.0F, FontStyle.Bold)
        Me.Controls.Add(lblNumber)

        Caption(Me, "Date", 12, 46)
        dpDate.Name = "dpJobDate"
        dpDate.SetBounds(60, 42, 110, 23) : dpDate.Format = DateTimePickerFormat.Custom : dpDate.CustomFormat = "dd-MM-yyyy"
        Caption(Me, "Type", 186, 46)
        cboType.Name = "cboJobType"
        cboType.SetBounds(224, 42, 120, 23) : cboType.DropDownStyle = ComboBoxStyle.DropDownList
        cboType.Items.AddRange(GtiJobTypes)
        Caption(Me, "Technician", 360, 46)
        cboTechnician.Name = "cboTechnician"
        cboTechnician.SetBounds(430, 42, 150, 23) : cboTechnician.DropDownStyle = ComboBoxStyle.DropDownList
        Caption(Me, "Scheduled", 596, 46)
        dpScheduled.Name = "dpScheduled"
        dpScheduled.SetBounds(662, 42, 126, 23) : dpScheduled.Format = DateTimePickerFormat.Custom : dpScheduled.CustomFormat = "dd-MM-yyyy"
        dpScheduled.ShowCheckBox = True : dpScheduled.Checked = False
        Caption(Me, "Status", 596, 14)
        cboStatus.Name = "cboJobStatus"
        cboStatus.SetBounds(662, 10, 126, 23) : cboStatus.DropDownStyle = ComboBoxStyle.DropDownList
        cboStatus.Items.AddRange(GtiJobStatuses)
        Me.Controls.AddRange(New Control() {dpDate, cboType, cboTechnician, dpScheduled, cboStatus})

        tabs.Name = "tabsJobSheet"
        tabs.SetBounds(12, 76, 876, 514)
        Me.Controls.Add(tabs)
        BuildJobTab()
        BuildWorkTab()
        BuildMaterialsTab()
        BuildPhotosTab()
        BuildSignOffTab()

        btnSave.SetBounds(506, 600, 90, 28) : btnSave.Text = "Save"
        btnSaveClose.SetBounds(602, 600, 110, 28) : btnSaveClose.Text = "Save and close"
        btnPrint.SetBounds(12, 600, 90, 28) : btnPrint.Text = "Print"
        btnClose.SetBounds(798, 600, 90, 28) : btnClose.Text = "Close"
        btnPdf.SetBounds(108, 600, 100, 28) : btnPdf.Text = "Save as PDF" : btnPdf.Name = "btnPdf"
        btnAttachments.SetBounds(214, 600, 110, 28) : btnAttachments.Text = "Attachments" : btnAttachments.Name = "btnAttachments"
        Me.Controls.AddRange(New Control() {btnSave, btnSaveClose, btnPrint, btnPdf, btnAttachments, btnClose})
    End Sub

    Private WithEvents btnPdf As New Button()
    Private WithEvents btnAttachments As New Button()

    ' The job sheet must exist (and be saved) before it can be turned into a PDF or get files attached.
    Private Function SavedForAction() As Boolean
        If jobNumber <= 0 OrElse dirty Then
            If MessageBox.Show("The job sheet is saved first. Save it now?", Me.Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) <> DialogResult.Yes Then Return False
            If Not SaveJob() Then Return False
        End If
        Return jobNumber > 0
    End Function

    Private Sub btnPdf_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnPdf.Click
        If Not SavedForAction() Then Exit Sub
        Using dialog As New SaveFileDialog()
            dialog.Filter = "PDF file (*.pdf)|*.pdf"
            dialog.FileName = "Job sheet " & jobNumber & ".pdf"
            Dim folder As String = GtiLocalSetting("PdfFolder", GtiDefaultFolder("PDF"))
            Try
                If Not IO.Directory.Exists(folder) Then IO.Directory.CreateDirectory(folder)
                dialog.InitialDirectory = folder
            Catch ex As Exception
            End Try
            If dialog.ShowDialog(Me) <> DialogResult.OK Then Exit Sub
            Try
                Cursor = Cursors.WaitCursor
                GtiJobSheetPrinter.SavePdf(jobNumber, dialog.FileName)
                Cursor = Cursors.Default
                If MessageBox.Show("The PDF file was saved to:" & vbCrLf & dialog.FileName & vbCrLf & vbCrLf & "Open it now?", Me.Text,
                        MessageBoxButtons.YesNo, MessageBoxIcon.Information) = DialogResult.Yes Then Process.Start(dialog.FileName)
            Catch ex As Exception
                Cursor = Cursors.Default
                MessageBox.Show("The PDF file could not be saved." & vbCrLf & vbCrLf & ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
            End Try
        End Using
    End Sub

    Private Sub btnAttachments_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnAttachments.Click
        If Not SavedForAction() Then Exit Sub
        GtiShowAttachments(Me, GtiAttachJobSheet, jobNumber.ToString(), "Job sheet " & jobNumber)
    End Sub

    Private Shared Function Caption(ByVal parent As Control, ByVal text As String, ByVal x As Integer, ByVal y As Integer) As Label
        Dim label As New Label() With {.Text = text, .AutoSize = True}
        label.Location = New Point(x, y)
        parent.Controls.Add(label)
        Return label
    End Function

#Region "Building the tabs"

    Private Sub BuildJobTab()
        Dim page As New TabPage("Job details") With {.BackColor = Color.White}
        Caption(page, "Customer", 14, 20)
        cboCustomer.Name = "cboCustomer"
        cboCustomer.SetBounds(120, 16, 420, 23)
        cboCustomer.DropDownStyle = ComboBoxStyle.DropDown
        ' The list is not filled with all customers: it shows only the customers that match what is typed.
        cboCustomer.MaxDropDownItems = 12
        customerTip = New ToolTip()
        customerTip.SetToolTip(cboCustomer, "Type the first letters of the customer's name; the list then shows only the matching customers.")
        Caption(page, "Project / site", 14, 52)
        cboProject.Name = "cboProject"
        cboProject.SetBounds(120, 48, 420, 23) : cboProject.DropDownStyle = ComboBoxStyle.DropDownList
        Caption(page, "Site name", 14, 84)
        txtSiteName.Name = "txtSiteName" : txtSiteName.SetBounds(120, 80, 420, 23) : txtSiteName.MaxLength = 200
        Caption(page, "Site address", 14, 116)
        txtSiteAddress.Name = "txtSiteAddress" : txtSiteAddress.SetBounds(120, 112, 420, 46) : txtSiteAddress.Multiline = True : txtSiteAddress.MaxLength = 500
        Caption(page, "Contact person", 14, 170)
        txtContact.Name = "txtContact" : txtContact.SetBounds(120, 166, 200, 23) : txtContact.MaxLength = 150
        Caption(page, "Phone", 336, 170)
        txtPhone.Name = "txtContactPhone" : txtPhone.SetBounds(384, 166, 156, 23) : txtPhone.MaxLength = 70
        Caption(page, "Work to be done", 14, 204)
        txtDescription.Name = "txtJobDescription"
        txtDescription.SetBounds(120, 200, 730, 270) : txtDescription.Multiline = True : txtDescription.ScrollBars = ScrollBars.Vertical
        page.Controls.AddRange(New Control() {cboCustomer, cboProject, txtSiteName, txtSiteAddress, txtContact, txtPhone, txtDescription})
        tabs.TabPages.Add(page)
    End Sub

    Private Sub BuildWorkTab()
        Dim page As New TabPage("Work and labour") With {.BackColor = Color.White}
        Caption(page, "Work done", 14, 16)
        txtWorkDone.Name = "txtWorkDone"
        txtWorkDone.SetBounds(120, 12, 730, 110) : txtWorkDone.Multiline = True : txtWorkDone.ScrollBars = ScrollBars.Vertical
        Caption(page, "Notes", 14, 134)
        txtNotes.Name = "txtJobNotes"
        txtNotes.SetBounds(120, 130, 730, 70) : txtNotes.Multiline = True : txtNotes.ScrollBars = ScrollBars.Vertical
        Caption(page, "Labour", 14, 216)
        btnAddLabour.SetBounds(120, 210, 100, 26) : btnAddLabour.Text = "Add line"
        btnRemoveLabour.SetBounds(226, 210, 100, 26) : btnRemoveLabour.Text = "Remove line"
        lblHours.SetBounds(500, 215, 350, 20) : lblHours.TextAlign = ContentAlignment.MiddleRight
        lblHours.Font = New Font(Me.Font, FontStyle.Bold)
        SetupGrid(gridLabour, "gridLabour")
        gridLabour.SetBounds(120, 242, 730, 228)
        gridLabour.Columns.Add(New DataGridViewTextBoxColumn() With {.HeaderText = "Date", .Width = 95})
        Dim person As New DataGridViewComboBoxColumn() With {.HeaderText = "Person", .Width = 200, .FlatStyle = FlatStyle.Flat}
        gridLabour.Columns.Add(person)
        gridLabour.Columns.Add(New DataGridViewTextBoxColumn() With {.HeaderText = "Hours", .Width = 70})
        gridLabour.Columns.Add(New DataGridViewTextBoxColumn() With {.HeaderText = "Notes", .AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill})
        gridLabour.Columns(2).DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight
        page.Controls.AddRange(New Control() {txtWorkDone, txtNotes, btnAddLabour, btnRemoveLabour, lblHours, gridLabour})
        tabs.TabPages.Add(page)
    End Sub

    Private Sub BuildMaterialsTab()
        Dim page As New TabPage("Materials used") With {.BackColor = Color.White}
        btnAddMaterial.SetBounds(14, 12, 100, 26) : btnAddMaterial.Text = "Add line"
        btnRemoveMaterial.SetBounds(120, 12, 100, 26) : btnRemoveMaterial.Text = "Remove line"
        SetupGrid(gridMaterials, "gridMaterials")
        gridMaterials.SetBounds(14, 46, 836, 424)
        gridMaterials.Columns.Add(New DataGridViewTextBoxColumn() With {.HeaderText = "Description", .Width = 400})
        gridMaterials.Columns.Add(New DataGridViewTextBoxColumn() With {.HeaderText = "Quantity", .Width = 80})
        gridMaterials.Columns.Add(New DataGridViewTextBoxColumn() With {.HeaderText = "Unit", .Width = 70})
        gridMaterials.Columns.Add(New DataGridViewTextBoxColumn() With {.HeaderText = "Notes", .AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill})
        gridMaterials.Columns(1).DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight
        page.Controls.AddRange(New Control() {btnAddMaterial, btnRemoveMaterial, gridMaterials})
        tabs.TabPages.Add(page)
    End Sub

    Private Sub BuildPhotosTab()
        Dim page As New TabPage("Photos") With {.BackColor = Color.White}
        btnAddPhoto.SetBounds(14, 12, 100, 26) : btnAddPhoto.Text = "Add photo"
        btnViewPhoto.SetBounds(120, 12, 100, 26) : btnViewPhoto.Text = "View"
        btnRemovePhoto.SetBounds(226, 12, 100, 26) : btnRemovePhoto.Text = "Remove"
        lblPhotoCount.SetBounds(340, 17, 510, 20) : lblPhotoCount.ForeColor = Color.DimGray
        flowPhotos.Name = "flowPhotos"
        flowPhotos.SetBounds(14, 46, 836, 424)
        flowPhotos.AutoScroll = True
        flowPhotos.BorderStyle = BorderStyle.FixedSingle
        page.Controls.AddRange(New Control() {btnAddPhoto, btnViewPhoto, btnRemovePhoto, lblPhotoCount, flowPhotos})
        tabs.TabPages.Add(page)
    End Sub

    Private Sub BuildSignOffTab()
        Dim page As New TabPage("Sign-off") With {.BackColor = Color.White}
        Caption(page, "Signed by (customer)", 14, 20)
        txtSignedBy.Name = "txtSignedBy" : txtSignedBy.SetBounds(150, 16, 300, 23) : txtSignedBy.MaxLength = 150
        Caption(page, "Signature", 14, 56)
        picSignature.Name = "picSignature"
        picSignature.SetBounds(150, 52, 420, 170)
        picSignature.BorderStyle = BorderStyle.FixedSingle
        picSignature.SizeMode = PictureBoxSizeMode.Zoom
        picSignature.BackColor = Color.White
        btnSign.SetBounds(586, 52, 110, 28) : btnSign.Text = "Sign here"
        btnClearSignature.SetBounds(586, 86, 110, 28) : btnClearSignature.Text = "Clear"
        lblSignedOn.SetBounds(150, 226, 420, 20) : lblSignedOn.ForeColor = Color.DimGray
        Caption(page, "Location", 14, 264)
        txtLocation.Name = "txtLocation" : txtLocation.SetBounds(150, 260, 420, 23) : txtLocation.MaxLength = 300
        btnMap.SetBounds(586, 258, 110, 28) : btnMap.Text = "Show on map"
        lblCoordinates.SetBounds(150, 288, 420, 20) : lblCoordinates.ForeColor = Color.DimGray
        lblTimes.SetBounds(150, 330, 600, 60) : lblTimes.ForeColor = Color.DimGray
        page.Controls.AddRange(New Control() {txtSignedBy, picSignature, btnSign, btnClearSignature, lblSignedOn, txtLocation, btnMap, lblCoordinates, lblTimes})
        tabs.TabPages.Add(page)
    End Sub

    Private Shared Sub SetupGrid(ByVal grid As DataGridView, ByVal name As String)
        grid.Name = name
        grid.AllowUserToAddRows = False : grid.AllowUserToDeleteRows = False : grid.AllowUserToResizeRows = False
        grid.RowHeadersVisible = False
        grid.SelectionMode = DataGridViewSelectionMode.CellSelect
        grid.MultiSelect = False
        grid.BackgroundColor = Color.White
        grid.EditMode = DataGridViewEditMode.EditOnEnter
    End Sub

#End Region

#Region "Loading"

    Private Sub frmGtiJobSheet_Load(ByVal sender As Object, ByVal e As EventArgs) Handles MyBase.Load
        Try
            loading = True
            cboCustomer.Items.Clear()
            customerNumbers.Clear()
            customerNames.Clear()
            For Each row As DataRow In GtiTable("SELECT AccountNumber, AccountName FROM Customers ORDER BY AccountName").Rows
                customerNames.Add(Trim(Convert.ToString(row("AccountName"))))
                customerNumbers.Add(Convert.ToString(row("AccountNumber")))
            Next
            cboTechnician.Items.Add("")
            For Each name As String In GtiUserNames()
                cboTechnician.Items.Add(name)
            Next
            Dim people As DataGridViewComboBoxColumn = DirectCast(gridLabour.Columns(1), DataGridViewComboBoxColumn)
            people.Items.Add("")
            For Each name As String In GtiEmployeeNames()
                people.Items.Add(name)
            Next
            For Each name As String In GtiUserNames()
                If Not people.Items.Contains(name) Then people.Items.Add(name)
            Next

            If jobNumber > 0 Then
                LoadJob()
            Else
                lblNumber.Text = "New job sheet"
                dpDate.Value = Date.Today
                cboStatus.SelectedItem = GtiJobNew
                cboType.SelectedIndex = 0
                cboTechnician.SelectedIndex = 0
                LoadProjects("", 0)
                loadedStatus = GtiJobNew
            End If
            ShowPhotoCount()
            ShowSignOff()
            ShowHours()
            ApplyAccess()
        Catch ex As Exception
            MessageBox.Show("The job sheet could not be opened." & vbCrLf & vbCrLf & ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
            loading = False
            dirty = False
        End Try
    End Sub

    Private Sub LoadJob()
        Dim table As DataTable = GtiTable("SELECT * FROM GtiJobSheets WHERE JobNumber = ?", jobNumber)
        If table.Rows.Count = 0 Then Throw New InvalidOperationException("Job sheet " & jobNumber & " was not found.")
        Dim row As DataRow = table.Rows(0)
        lblNumber.Text = "Job sheet no. " & jobNumber
        Me.Text = "Job Sheet " & jobNumber
        dpDate.Value = If(GtiToDate(row("JobDate")), Date.Today)
        SelectOrAdd(cboStatus, Convert.ToString(row("Status")))
        loadedStatus = Convert.ToString(row("Status"))
        SelectOrAdd(cboType, Convert.ToString(row("JobType")))
        SelectOrAdd(cboTechnician, Convert.ToString(row("Technician")))
        Dim scheduled As Date? = GtiToDate(row("ScheduledDate"))
        If scheduled.HasValue Then
            dpScheduled.Value = scheduled.Value
            dpScheduled.Checked = True
        End If
        Dim customerNumber As String = Convert.ToString(row("CustomerNumber"))
        Dim index As Integer = If(customerNumber = "", -1, customerNumbers.IndexOf(customerNumber))
        cboCustomer.Items.Clear()
        cboCustomer.Text = If(index >= 0, customerNames(index), Convert.ToString(row("CustomerName")))
        LoadProjects(customerNumber, CInt(GtiNumber(row("ProjectNumber"))))
        txtSiteName.Text = Convert.ToString(row("SiteName"))
        txtSiteAddress.Text = Convert.ToString(row("SiteAddress"))
        txtContact.Text = Convert.ToString(row("ContactName"))
        txtPhone.Text = Convert.ToString(row("ContactPhone"))
        txtDescription.Text = Convert.ToString(row("Description"))
        txtWorkDone.Text = Convert.ToString(row("WorkDone"))
        txtNotes.Text = Convert.ToString(row("Notes"))
        txtSignedBy.Text = Convert.ToString(row("SignedBy"))
        txtLocation.Text = Convert.ToString(row("LocationText"))
        signature = If(IsDBNull(row("Signature")), Nothing, TryCast(row("Signature"), Byte()))
        signedOn = GtiToDate(row("SignedOn"))
        startedOn = GtiToDate(row("StartedOn"))
        completedOn = GtiToDate(row("CompletedOn"))
        latitude = If(IsDBNull(row("Latitude")), CType(Nothing, Double?), CDbl(row("Latitude")))
        longitude = If(IsDBNull(row("Longitude")), CType(Nothing, Double?), CDbl(row("Longitude")))

        gridLabour.Rows.Clear()
        Dim people As DataGridViewComboBoxColumn = DirectCast(gridLabour.Columns(1), DataGridViewComboBoxColumn)
        For Each line As DataRow In GtiTable("SELECT WorkDate, Person, Hours, Notes FROM GtiJobLabour WHERE JobNumber = ? ORDER BY LabourId", jobNumber).Rows
            Dim person As String = Convert.ToString(line("Person"))
            If Not people.Items.Contains(person) Then people.Items.Add(person)
            gridLabour.Rows.Add(GtiDateText(line("WorkDate")), person, GtiNumber(line("Hours")).ToString("0.##"), Convert.ToString(line("Notes")))
        Next
        gridMaterials.Rows.Clear()
        For Each line As DataRow In GtiTable("SELECT Description, Quantity, Unit, Notes FROM GtiJobMaterials WHERE JobNumber = ? ORDER BY MaterialId", jobNumber).Rows
            gridMaterials.Rows.Add(Convert.ToString(line("Description")), GtiNumber(line("Quantity")).ToString("0.##"), Convert.ToString(line("Unit")), Convert.ToString(line("Notes")))
        Next
        For Each item As PhotoItem In photos
            If item.Tile IsNot Nothing Then item.Tile.Dispose()
        Next
        photos.Clear()
        removedPhotoIds.Clear()
        flowPhotos.Controls.Clear()
        For Each line As DataRow In GtiTable("SELECT PhotoId, Caption, Thumbnail FROM GtiJobPhotos WHERE JobNumber = ? ORDER BY PhotoId", jobNumber).Rows
            Dim item As New PhotoItem()
            item.PhotoId = CInt(line("PhotoId"))
            item.Caption = Convert.ToString(line("Caption"))
            item.Thumbnail = TryCast(line("Thumbnail"), Byte())
            photos.Add(item)
            AddPhotoTile(item)
        Next
        signatureChanged = False
    End Sub

    Private Shared Sub SelectOrAdd(ByVal combo As ComboBox, ByVal value As String)
        Dim index As Integer = combo.FindStringExact(value)
        If index < 0 Then index = combo.Items.Add(value)
        combo.SelectedIndex = index
    End Sub

    Private projectNumbers As New List(Of Integer)

    Private Sub LoadProjects(ByVal customerNumber As String, ByVal selectNumber As Integer)
        Dim wasLoading As Boolean = loading
        loading = True
        cboProject.Items.Clear()
        projectNumbers.Clear()
        cboProject.Items.Add(NoProject)
        projectNumbers.Add(0)
        Dim table As DataTable
        If customerNumber <> "" Then
            table = GtiTable("SELECT ContractNumber, ContractName FROM ProjectsMain WHERE CustomerNumber = ? OR ContractNumber = ? ORDER BY ContractNumber DESC", customerNumber, selectNumber)
        Else
            table = GtiTable("SELECT ContractNumber, ContractName FROM ProjectsMain WHERE ContractNumber = ?", selectNumber)
        End If
        For Each row As DataRow In table.Rows
            cboProject.Items.Add(Convert.ToString(row("ContractNumber")) & " - " & Convert.ToString(row("ContractName")))
            projectNumbers.Add(CInt(row("ContractNumber")))
        Next
        cboProject.SelectedIndex = Math.Max(0, projectNumbers.IndexOf(selectNumber))
        loading = wasLoading
    End Sub

    ' A technician fills in the work; the office decides who, where and what.
    Private Sub ApplyAccess()
        If Not GtiIsTechnician() Then Exit Sub
        For Each control As Control In New Control() {dpDate, cboType, cboTechnician, dpScheduled, cboCustomer, cboProject}
            control.Enabled = False
        Next
        For Each box As TextBox In New TextBox() {txtSiteName, txtSiteAddress, txtContact, txtPhone, txtDescription}
            box.ReadOnly = True
        Next
        ' The office checks a completed job sheet; that step is not for the technician.
        If cboStatus.Items.Contains(GtiJobReviewed) AndAlso loadedStatus <> GtiJobReviewed Then cboStatus.Items.Remove(GtiJobReviewed)
        If loadedStatus = GtiJobReviewed Then
            cboStatus.Enabled = False
            btnSave.Enabled = False
            btnSaveClose.Enabled = False
        End If
    End Sub

#End Region

#Region "Customer and project"

    Private Function SelectedCustomerNumber() As String
        Dim typed As String = Trim(cboCustomer.Text)
        If typed = "" Then Return ""
        For i As Integer = 0 To customerNames.Count - 1
            If String.Equals(customerNames(i), typed, StringComparison.OrdinalIgnoreCase) Then Return customerNumbers(i)
        Next
        Return ""
    End Function

    ''' <summary>
    ''' The customers that match what was typed: first the names that begin with it, then the names in which
    ''' another word begins with it. Nothing typed gives no customers, so the whole list is never shown.
    ''' </summary>
    Public Function MatchingCustomers(ByVal typed As String) As String()
        Const maxShown As Integer = 50
        Dim text As String = Trim(typed & "")
        Dim first As New List(Of String)
        Dim others As New List(Of String)
        If text = "" Then Return first.ToArray()
        For Each name As String In customerNames
            If name.StartsWith(text, StringComparison.OrdinalIgnoreCase) Then
                first.Add(name)
            ElseIf name.IndexOf(" " & text, StringComparison.OrdinalIgnoreCase) >= 0 Then
                others.Add(name)
            End If
        Next
        first.AddRange(others)
        If first.Count > maxShown Then first.RemoveRange(maxShown, first.Count - maxShown)
        Return first.ToArray()
    End Function

    ' While typing: the list shows only the matching customers.
    Private Sub cboCustomer_TextUpdate(ByVal sender As Object, ByVal e As EventArgs) Handles cboCustomer.TextUpdate
        If loading Then Exit Sub
        Dim typed As String = cboCustomer.Text
        Dim matches As String() = MatchingCustomers(typed)
        loading = True
        Try
            cboCustomer.BeginUpdate()
            cboCustomer.Items.Clear()
            cboCustomer.Items.AddRange(matches)
            cboCustomer.EndUpdate()
            cboCustomer.DroppedDown = matches.Length > 0
            ' Changing the list must not change what was typed.
            cboCustomer.Text = typed
            cboCustomer.SelectionStart = typed.Length
            cboCustomer.SelectionLength = 0
            Cursor.Current = Cursors.Default
        Finally
            loading = False
        End Try
        dirty = True
    End Sub

    ' The arrow of the box: again only the customers that match what is typed.
    Private Sub cboCustomer_DropDown(ByVal sender As Object, ByVal e As EventArgs) Handles cboCustomer.DropDown
        If loading Then Exit Sub
        Dim typed As String = cboCustomer.Text
        Dim matches As String() = MatchingCustomers(typed)
        loading = True
        Try
            cboCustomer.Items.Clear()
            cboCustomer.Items.AddRange(matches)
            cboCustomer.Text = typed
        Finally
            loading = False
        End Try
    End Sub

    Private Sub cboCustomer_Changed(ByVal sender As Object, ByVal e As EventArgs) Handles cboCustomer.SelectedIndexChanged, cboCustomer.Leave
        If loading Then Exit Sub
        Dim number As String = SelectedCustomerNumber()
        Dim current As Integer = If(cboProject.SelectedIndex >= 0, projectNumbers(cboProject.SelectedIndex), 0)
        ' Keep the chosen project only when it belongs to this customer.
        If current > 0 AndAlso number <> "" Then
            If CInt(GtiNumber(GtiScalar("SELECT COUNT(*) FROM ProjectsMain WHERE ContractNumber = ? AND CustomerNumber = ?", current, number))) = 0 Then current = 0
        End If
        LoadProjects(number, current)
        If number <> "" AndAlso Trim(txtContact.Text) = "" AndAlso Trim(txtPhone.Text) = "" Then
            Dim table As DataTable = GtiTable("SELECT ContactPerson, PhoneNumber, Cellphone FROM Customers WHERE AccountNumber = ?", number)
            If table.Rows.Count > 0 Then
                txtContact.Text = Trim(Convert.ToString(table.Rows(0)("ContactPerson")))
                txtPhone.Text = Trim(Convert.ToString(table.Rows(0)("Cellphone")))
                If txtPhone.Text = "" Then txtPhone.Text = Trim(Convert.ToString(table.Rows(0)("PhoneNumber")))
            End If
        End If
        DefaultSiteAddress(number)
        dirty = True
    End Sub

    ''' <summary>
    ''' The site address starts as the customer's own address. A customer with several sites gets the address
    ''' of the site chosen under "Project / site" instead. An address the user typed is never replaced.
    ''' </summary>
    Private Sub DefaultSiteAddress(ByVal customerNumber As String)
        Dim current As String = Trim(txtSiteAddress.Text)
        If current <> "" AndAlso current <> defaultedAddress Then Exit Sub
        Dim address As String = ""
        If customerNumber <> "" Then
            Dim table As DataTable = GtiTable("SELECT Address1, Address2, Address3, Address4 FROM Customers WHERE AccountNumber = ?", customerNumber)
            If table.Rows.Count > 0 Then
                Dim lines As New List(Of String)
                For Each column As String In New String() {"Address1", "Address2", "Address3", "Address4"}
                    Dim line As String = Trim(Convert.ToString(table.Rows(0)(column)))
                    If line <> "" Then lines.Add(line)
                Next
                address = String.Join(vbCrLf, lines.ToArray())
            End If
        End If
        txtSiteAddress.Text = address
        defaultedAddress = address
    End Sub

    Private Sub cboProject_SelectedIndexChanged(ByVal sender As Object, ByVal e As EventArgs) Handles cboProject.SelectedIndexChanged
        If loading Then Exit Sub
        If cboProject.SelectedIndex <= 0 Then
            ' No site chosen: back to the customer's own address (unless an address was typed).
            DefaultSiteAddress(SelectedCustomerNumber())
            Exit Sub
        End If
        ' The site details of the project are copied in, and can still be changed for this job.
        Dim table As DataTable = GtiTable("SELECT SiteName, SiteAddress, SiteContact, SitePhone FROM ProjectsMain WHERE ContractNumber = ?", projectNumbers(cboProject.SelectedIndex))
        If table.Rows.Count = 0 Then Exit Sub
        Dim row As DataRow = table.Rows(0)
        If Trim(Convert.ToString(row("SiteName"))) <> "" Then txtSiteName.Text = Convert.ToString(row("SiteName"))
        If Trim(Convert.ToString(row("SiteAddress"))) <> "" Then
            txtSiteAddress.Text = Convert.ToString(row("SiteAddress"))
            ' Filled in by the program: it may be replaced again when another site or customer is chosen.
            defaultedAddress = Trim(txtSiteAddress.Text)
        End If
        If Trim(Convert.ToString(row("SiteContact"))) <> "" Then txtContact.Text = Convert.ToString(row("SiteContact"))
        If Trim(Convert.ToString(row("SitePhone"))) <> "" Then txtPhone.Text = Convert.ToString(row("SitePhone"))
        dirty = True
    End Sub

#End Region

#Region "Labour and materials"

    Private Sub btnAddLabour_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnAddLabour.Click
        Dim person As String = ""
        Dim people As DataGridViewComboBoxColumn = DirectCast(gridLabour.Columns(1), DataGridViewComboBoxColumn)
        If GtiIsTechnician() AndAlso people.Items.Contains(strUserName & "") Then person = strUserName & ""
        Dim index As Integer = gridLabour.Rows.Add(Date.Today.ToString("dd-MM-yyyy"), person, "", "")
        gridLabour.CurrentCell = gridLabour.Rows(index).Cells(If(person = "", 1, 2))
        gridLabour.Focus()
        dirty = True
    End Sub

    Private Sub btnRemoveLabour_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnRemoveLabour.Click
        If gridLabour.CurrentRow Is Nothing Then Exit Sub
        gridLabour.Rows.Remove(gridLabour.CurrentRow)
        ShowHours()
        dirty = True
    End Sub

    Private Sub btnAddMaterial_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnAddMaterial.Click
        Dim index As Integer = gridMaterials.Rows.Add("", "", "", "")
        gridMaterials.CurrentCell = gridMaterials.Rows(index).Cells(0)
        gridMaterials.Focus()
        dirty = True
    End Sub

    Private Sub btnRemoveMaterial_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnRemoveMaterial.Click
        If gridMaterials.CurrentRow Is Nothing Then Exit Sub
        gridMaterials.Rows.Remove(gridMaterials.CurrentRow)
        dirty = True
    End Sub

    Private Sub Grid_CellEndEdit(ByVal sender As Object, ByVal e As DataGridViewCellEventArgs) Handles gridLabour.CellEndEdit, gridMaterials.CellEndEdit
        dirty = True
        If sender Is gridLabour Then ShowHours()
    End Sub

    Private Sub Grid_DataError(ByVal sender As Object, ByVal e As DataGridViewDataErrorEventArgs) Handles gridLabour.DataError, gridMaterials.DataError
        e.ThrowException = False
    End Sub

    Private Sub gridLabour_CurrentCellDirtyStateChanged(ByVal sender As Object, ByVal e As EventArgs) Handles gridLabour.CurrentCellDirtyStateChanged
        ' A choice in the Person list counts at once, without leaving the cell first.
        If gridLabour.IsCurrentCellDirty AndAlso TypeOf gridLabour.CurrentCell Is DataGridViewComboBoxCell Then gridLabour.CommitEdit(DataGridViewDataErrorContexts.Commit)
    End Sub

    Private Sub ShowHours()
        Dim total As Double = 0
        For Each row As DataGridViewRow In gridLabour.Rows
            total += GtiNumber(row.Cells(2).Value)
        Next
        lblHours.Text = "Total hours: " & total.ToString("0.##")
    End Sub

#End Region

#Region "Photos"

    Private Sub AddPhotoTile(ByVal item As PhotoItem)
        Dim tile As New Panel() With {.Width = 196, .Height = 196, .Margin = New Padding(6), .BackColor = Color.White, .BorderStyle = BorderStyle.FixedSingle}
        Dim picture As New PictureBox() With {.Width = 184, .Height = 140, .Left = 5, .Top = 5, .SizeMode = PictureBoxSizeMode.Zoom, .BackColor = Color.WhiteSmoke, .Cursor = Cursors.Hand}
        picture.Image = GtiImageFromBytes(item.Thumbnail)
        Dim caption As New TextBox() With {.Width = 184, .Left = 5, .Top = 152, .MaxLength = 200, .Text = item.Caption}
        caption.Name = "txtPhotoCaption"
        tile.Controls.Add(picture)
        tile.Controls.Add(caption)
        item.Tile = tile
        item.CaptionBox = caption
        AddHandler picture.Click, Sub() SelectPhoto(item)
        AddHandler picture.DoubleClick, Sub()
                                            SelectPhoto(item)
                                            ViewPhoto()
                                        End Sub
        AddHandler caption.Enter, Sub() SelectPhoto(item)
        AddHandler caption.TextChanged, Sub() dirty = True
        flowPhotos.Controls.Add(tile)
    End Sub

    Private Sub SelectPhoto(ByVal item As PhotoItem)
        selectedPhoto = item
        For Each other As PhotoItem In photos
            other.Tile.BackColor = If(other Is item, Color.FromArgb(204, 228, 247), Color.White)
        Next
    End Sub

    Private Sub ShowPhotoCount()
        lblPhotoCount.Text = photos.Count & " of " & GtiMaxJobPhotos & " photos. Click a photo to select it; the text under it is its caption."
        btnAddPhoto.Enabled = photos.Count < GtiMaxJobPhotos
    End Sub

    Private Sub btnAddPhoto_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnAddPhoto.Click
        If photos.Count >= GtiMaxJobPhotos Then
            MessageBox.Show("A job sheet holds at most " & GtiMaxJobPhotos & " photos. Remove one first.", Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Information)
            Exit Sub
        End If
        Using dialog As New OpenFileDialog()
            dialog.Title = "Choose photos"
            dialog.Filter = "Pictures (*.jpg;*.jpeg;*.png;*.bmp;*.gif)|*.jpg;*.jpeg;*.png;*.bmp;*.gif"
            dialog.Multiselect = True
            If dialog.ShowDialog(Me) <> DialogResult.OK Then Exit Sub
            Dim skipped As Integer = 0
            For Each fileName As String In dialog.FileNames
                If photos.Count >= GtiMaxJobPhotos Then
                    skipped += 1
                    Continue For
                End If
                Try
                    AddPhotoFromBytes(File.ReadAllBytes(fileName), "")
                Catch ex As Exception
                    MessageBox.Show("'" & Path.GetFileName(fileName) & "' could not be read as a picture.", Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Exclamation)
                End Try
            Next
            If skipped > 0 Then
                MessageBox.Show(skipped & " photo(s) were not added, because a job sheet holds at most " & GtiMaxJobPhotos & " photos.", Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Information)
            End If
        End Using
        ShowPhotoCount()
    End Sub

    Private Sub AddPhotoFromBytes(ByVal bytes As Byte(), ByVal caption As String)
        Dim item As New PhotoItem()
        Using picture As Image = GtiLoadPicture(bytes)
            item.Photo = GtiResizeToJpeg(picture, 1600)
            item.Thumbnail = GtiResizeToJpeg(picture, 320, 75)
        End Using
        item.Caption = caption
        photos.Add(item)
        AddPhotoTile(item)
        SelectPhoto(item)
        dirty = True
    End Sub

    Private Sub btnRemovePhoto_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnRemovePhoto.Click
        If selectedPhoto Is Nothing OrElse Not photos.Contains(selectedPhoto) Then
            MessageBox.Show("Click the photo to remove first.", Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Information)
            Exit Sub
        End If
        If MessageBox.Show("Remove this photo from the job sheet?", Me.Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) <> DialogResult.Yes Then Exit Sub
        If selectedPhoto.PhotoId > 0 Then removedPhotoIds.Add(selectedPhoto.PhotoId)
        flowPhotos.Controls.Remove(selectedPhoto.Tile)
        selectedPhoto.Tile.Dispose()
        photos.Remove(selectedPhoto)
        selectedPhoto = Nothing
        dirty = True
        ShowPhotoCount()
    End Sub

    Private Sub btnViewPhoto_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnViewPhoto.Click
        ViewPhoto()
    End Sub

    Private Sub ViewPhoto()
        If selectedPhoto Is Nothing OrElse Not photos.Contains(selectedPhoto) Then
            MessageBox.Show("Click the photo to view first.", Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Information)
            Exit Sub
        End If
        Dim bytes As Byte() = selectedPhoto.Photo
        If bytes Is Nothing AndAlso selectedPhoto.PhotoId > 0 Then
            bytes = TryCast(GtiScalar("SELECT Photo FROM GtiJobPhotos WHERE PhotoId = ?", selectedPhoto.PhotoId), Byte())
        End If
        Dim picture As Image = GtiImageFromBytes(bytes)
        If picture Is Nothing Then Exit Sub
        Using viewer As New Form()
            viewer.Text = If(Trim(selectedPhoto.CaptionBox.Text) = "", "Photo", selectedPhoto.CaptionBox.Text)
            viewer.StartPosition = FormStartPosition.CenterParent
            viewer.ClientSize = New Size(900, 640)
            viewer.MinimizeBox = False
            viewer.ShowInTaskbar = False
            viewer.BackColor = Color.Black
            Dim box As New PictureBox() With {.Dock = DockStyle.Fill, .SizeMode = PictureBoxSizeMode.Zoom, .Image = picture}
            viewer.Controls.Add(box)
            viewer.ShowDialog(Me)
        End Using
        picture.Dispose()
    End Sub

#End Region

#Region "Sign-off"

    Private Sub ShowSignOff()
        Dim old As Image = picSignature.Image
        picSignature.Image = GtiImageFromBytes(signature)
        If old IsNot Nothing Then old.Dispose()
        lblSignedOn.Text = If(signature Is Nothing, "Not signed yet.", "Signed on " & If(signedOn.HasValue, signedOn.Value.ToString("dd-MM-yyyy HH:mm"), "(date not recorded)"))
        lblCoordinates.Text = If(latitude.HasValue AndAlso longitude.HasValue,
            "GPS position: " & latitude.Value.ToString("0.000000", Globalization.CultureInfo.InvariantCulture) & ", " & longitude.Value.ToString("0.000000", Globalization.CultureInfo.InvariantCulture),
            "No GPS position recorded.")
        btnMap.Enabled = (latitude.HasValue AndAlso longitude.HasValue) OrElse Trim(txtLocation.Text) <> "" OrElse Trim(txtSiteAddress.Text) <> ""
        Dim lines As New List(Of String)
        If startedOn.HasValue Then lines.Add("Work started: " & startedOn.Value.ToString("dd-MM-yyyy HH:mm"))
        If completedOn.HasValue Then lines.Add("Work completed: " & completedOn.Value.ToString("dd-MM-yyyy HH:mm"))
        lblTimes.Text = String.Join(vbCrLf, lines.ToArray())
    End Sub

    Private Sub btnSign_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnSign.Click
        Using pad As New frmGtiSignaturePad()
            If pad.ShowDialog(Me) <> DialogResult.OK Then Exit Sub
            signature = pad.SignaturePng
            signedOn = Date.Now
            signatureChanged = True
            dirty = True
        End Using
        ShowSignOff()
        If Trim(txtSignedBy.Text) = "" Then txtSignedBy.Focus()
    End Sub

    Private Sub btnClearSignature_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnClearSignature.Click
        If signature Is Nothing Then Exit Sub
        If MessageBox.Show("Remove the signature from this job sheet?", Me.Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) <> DialogResult.Yes Then Exit Sub
        signature = Nothing
        signedOn = Nothing
        signatureChanged = True
        dirty = True
        ShowSignOff()
    End Sub

    Private Sub btnMap_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnMap.Click
        Dim query As String
        If latitude.HasValue AndAlso longitude.HasValue Then
            query = latitude.Value.ToString("0.000000", Globalization.CultureInfo.InvariantCulture) & "," & longitude.Value.ToString("0.000000", Globalization.CultureInfo.InvariantCulture)
        ElseIf Trim(txtLocation.Text) <> "" Then
            query = Trim(txtLocation.Text)
        Else
            query = Trim(txtSiteAddress.Text.Replace(vbCrLf, ", "))
        End If
        If query = "" Then Exit Sub
        Try
            Process.Start("https://www.google.com/maps/search/?api=1&query=" & Uri.EscapeDataString(query))
        Catch ex As Exception
            MessageBox.Show("The map could not be opened." & vbCrLf & vbCrLf & ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Exclamation)
        End Try
    End Sub

#End Region

#Region "Saving"

    Private Sub cboStatus_SelectedIndexChanged(ByVal sender As Object, ByVal e As EventArgs) Handles cboStatus.SelectedIndexChanged
        If Not loading Then dirty = True
    End Sub

    Private Function Validated() As Boolean
        gridLabour.EndEdit()
        gridMaterials.EndEdit()
        If Trim(cboCustomer.Text) = "" Then Return Missing("Please choose the customer.", 0, cboCustomer)
        Dim status As String = Convert.ToString(cboStatus.SelectedItem)

        For i As Integer = 0 To gridLabour.Rows.Count - 1
            Dim row As DataGridViewRow = gridLabour.Rows(i)
            Dim label As String = "Labour line " & (i + 1) & ": "
            Dim workDate As Date
            If Not GtiTryParseGridDate(row.Cells(0).Value, workDate) Then
                Return Missing(label & "the date is not valid. Type it as dd-mm-yyyy, for example " & Date.Today.ToString("dd-MM-yyyy") & ".", 1, gridLabour, row.Cells(0))
            End If
            If Trim(Convert.ToString(row.Cells(1).Value)) = "" Then Return Missing(label & "please choose the person.", 1, gridLabour, row.Cells(1))
            Dim hoursText As String = Trim(Convert.ToString(row.Cells(2).Value))
            Dim hours As Double
            If Not Double.TryParse(hoursText, hours) OrElse hours <= 0 OrElse hours > 24 Then
                Return Missing(label & "the hours must be a number between 0 and 24.", 1, gridLabour, row.Cells(2))
            End If
        Next

        For i As Integer = 0 To gridMaterials.Rows.Count - 1
            Dim row As DataGridViewRow = gridMaterials.Rows(i)
            Dim label As String = "Materials line " & (i + 1) & ": "
            If Trim(Convert.ToString(row.Cells(0).Value)) = "" Then Return Missing(label & "please type the description.", 2, gridMaterials, row.Cells(0))
            Dim quantity As Double
            If Not Double.TryParse(Trim(Convert.ToString(row.Cells(1).Value)), quantity) OrElse quantity <= 0 Then
                Return Missing(label & "the quantity must be a number above 0.", 2, gridMaterials, row.Cells(1))
            End If
        Next

        If status = GtiJobCompleted OrElse status = GtiJobReviewed Then
            If Trim(txtWorkDone.Text) = "" Then Return Missing("Please describe the work done before the job sheet is completed.", 1, txtWorkDone)
        End If
        If signature IsNot Nothing AndAlso Trim(txtSignedBy.Text) = "" Then
            Return Missing("Please type the name of the person who signed.", 4, txtSignedBy)
        End If
        Return True
    End Function

    Private Function Missing(ByVal message As String, ByVal tabIndex As Integer, ByVal control As Control, Optional ByVal cell As DataGridViewCell = Nothing) As Boolean
        tabs.SelectedIndex = tabIndex
        MessageBox.Show(message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Exclamation)
        control.Focus()
        If cell IsNot Nothing Then DirectCast(control, DataGridView).CurrentCell = cell
        Return False
    End Function

    Private Function SaveJob() As Boolean
        If Not Validated() Then Return False
        Dim status As String = Convert.ToString(cboStatus.SelectedItem)
        Dim technician As String = Convert.ToString(cboTechnician.SelectedItem)
        ' A new job sheet with a technician on it is an assigned job sheet.
        If status = GtiJobNew AndAlso technician <> "" Then status = GtiJobAssigned
        If status = GtiJobAssigned AndAlso technician = "" Then status = GtiJobNew
        If (status = GtiJobInProgress OrElse status = GtiJobCompleted OrElse status = GtiJobReviewed) AndAlso Not startedOn.HasValue Then startedOn = Date.Now
        If (status = GtiJobCompleted OrElse status = GtiJobReviewed) AndAlso Not completedOn.HasValue Then completedOn = Date.Now
        If status <> GtiJobCompleted AndAlso status <> GtiJobReviewed Then completedOn = Nothing

        Dim isNew As Boolean = jobNumber <= 0
        Dim number As Integer = jobNumber
        Dim projectNumber As Integer = If(cboProject.SelectedIndex >= 0, projectNumbers(cboProject.SelectedIndex), 0)
        Dim transaction As OleDbTransaction = Nothing
        Try
            Cursor = Cursors.WaitCursor
            transaction = cnn.BeginTransaction()
            If isNew Then
                ' Job sheet numbers are sequential; the table is locked while the next number is taken.
                number = CInt(GtiNumber(GtiScalarLong(transaction, "SELECT ISNULL(MAX(JobNumber), 0) + 1 FROM GtiJobSheets WITH (TABLOCKX, HOLDLOCK)")))
                GtiRunLong(transaction, "INSERT INTO GtiJobSheets (JobNumber, CreatedBy) VALUES (?, ?)", number, strUserName & "")
            End If
            GtiRunLong(transaction, "UPDATE GtiJobSheets SET JobDate = CONVERT(SMALLDATETIME, ?, 120), CustomerNumber = ?, CustomerName = ?, ProjectNumber = ?, " _
                & "SiteName = ?, SiteAddress = ?, ContactName = ?, ContactPhone = ?, JobType = ?, Description = ?, Technician = ?, " _
                & "ScheduledDate = CONVERT(SMALLDATETIME, ?, 120), Status = ?, WorkDone = ?, Notes = ?, " _
                & "StartedOn = CONVERT(DATETIME, ?, 120), CompletedOn = CONVERT(DATETIME, ?, 120), LocationText = ?, SignedBy = ?, " _
                & "ChangedBy = ?, ChangedOn = GETDATE() WHERE JobNumber = ?",
                dpDate.Value.ToString("yyyy-MM-dd"), SelectedCustomerNumber(), Trim(cboCustomer.Text), projectNumber,
                Trim(txtSiteName.Text), Trim(txtSiteAddress.Text), Trim(txtContact.Text), Trim(txtPhone.Text), Convert.ToString(cboType.SelectedItem),
                txtDescription.Text, technician, GtiDbDate(If(dpScheduled.Checked, CType(dpScheduled.Value.Date, Date?), Nothing)), status,
                txtWorkDone.Text, txtNotes.Text, GtiDbDateTime(startedOn), GtiDbDateTime(completedOn), Trim(txtLocation.Text), Trim(txtSignedBy.Text),
                strUserName & "", number)
            If signatureChanged Then
                If signature Is Nothing Then
                    GtiRunLong(transaction, "UPDATE GtiJobSheets SET Signature = NULL, SignedOn = NULL WHERE JobNumber = ?", number)
                Else
                    GtiRunLong(transaction, "UPDATE GtiJobSheets SET Signature = ?, SignedOn = CONVERT(DATETIME, ?, 120) WHERE JobNumber = ?",
                        signature, GtiDbDateTime(signedOn), number)
                End If
            End If

            GtiRunLong(transaction, "DELETE FROM GtiJobLabour WHERE JobNumber = ?", number)
            For Each row As DataGridViewRow In gridLabour.Rows
                Dim workDate As Date
                GtiTryParseGridDate(row.Cells(0).Value, workDate)
                GtiRunLong(transaction, "INSERT INTO GtiJobLabour (JobNumber, WorkDate, Person, Hours, Notes) VALUES (?, CONVERT(SMALLDATETIME, ?, 120), ?, ?, ?)",
                    number, workDate.ToString("yyyy-MM-dd"), Trim(Convert.ToString(row.Cells(1).Value)), GtiNumber(row.Cells(2).Value), Strings.Left(Trim(Convert.ToString(row.Cells(3).Value)), 300))
            Next
            GtiRunLong(transaction, "DELETE FROM GtiJobMaterials WHERE JobNumber = ?", number)
            For Each row As DataGridViewRow In gridMaterials.Rows
                GtiRunLong(transaction, "INSERT INTO GtiJobMaterials (JobNumber, Description, Quantity, Unit, Notes) VALUES (?, ?, ?, ?, ?)",
                    number, Strings.Left(Trim(Convert.ToString(row.Cells(0).Value)), 300), GtiNumber(row.Cells(1).Value),
                    Strings.Left(Trim(Convert.ToString(row.Cells(2).Value)), 20), Strings.Left(Trim(Convert.ToString(row.Cells(3).Value)), 300))
            Next

            For Each photoId As Integer In removedPhotoIds
                GtiRunLong(transaction, "DELETE FROM GtiJobPhotos WHERE PhotoId = ? AND JobNumber = ?", photoId, number)
            Next
            For Each item As PhotoItem In photos
                Dim caption As String = Trim(item.CaptionBox.Text)
                If item.PhotoId > 0 Then
                    GtiRunLong(transaction, "UPDATE GtiJobPhotos SET Caption = ? WHERE PhotoId = ?", caption, item.PhotoId)
                Else
                    GtiRunLong(transaction, "INSERT INTO GtiJobPhotos (JobNumber, Caption, Photo, Thumbnail, UploadedBy) VALUES (?, ?, ?, ?, ?)",
                        number, caption, item.Photo, item.Thumbnail, strUserName & "")
                End If
            Next
            Dim photoCount As Integer = CInt(GtiNumber(GtiScalarLong(transaction, "SELECT COUNT(*) FROM GtiJobPhotos WHERE JobNumber = ?", number)))
            If photoCount > GtiMaxJobPhotos Then
                Throw New InvalidOperationException("This job sheet would have " & photoCount & " photos (some were added from a phone in the meantime). " _
                    & "A job sheet holds at most " & GtiMaxJobPhotos & ". Close the job sheet, open it again and remove a photo.")
            End If
            transaction.Commit()
            transaction = Nothing
        Catch ex As Exception
            If transaction IsNot Nothing Then
                Try
                    transaction.Rollback()
                Catch
                End Try
            End If
            Cursor = Cursors.Default
            MessageBox.Show("The job sheet could not be saved. Nothing was changed." & vbCrLf & vbCrLf & ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
            Return False
        End Try

        jobNumber = number
        If isNew Then
            GtiLogActivity("GtiJobSheets", "Job sheet " & number & " created for " & Trim(cboCustomer.Text))
        ElseIf status <> loadedStatus Then
            GtiLogActivity("GtiJobSheets", "Job sheet " & number & " status changed from " & loadedStatus & " to " & status)
        End If
        Try
            loading = True
            LoadJob()
            ShowPhotoCount()
            ShowSignOff()
            ShowHours()
        Finally
            loading = False
        End Try
        dirty = False
        Cursor = Cursors.Default
        Return True
    End Function

    Private Sub btnSave_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnSave.Click
        Dim wasNew As Boolean = jobNumber <= 0
        If SaveJob() Then
            MessageBox.Show(If(wasNew, "Job sheet " & jobNumber & " has been created.", "The job sheet has been saved."), Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Information)
        End If
    End Sub

    Private Sub btnSaveClose_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnSaveClose.Click
        If SaveJob() Then
            dirty = False
            Me.Close()
        End If
    End Sub

    Private Sub btnPrint_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnPrint.Click
        If jobNumber <= 0 OrElse dirty Then
            If MessageBox.Show("The job sheet is saved before it is printed. Save it now?", Me.Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) <> DialogResult.Yes Then Exit Sub
            If Not SaveJob() Then Exit Sub
        End If
        GtiJobSheetPrinter.Preview(Me, jobNumber)
    End Sub

    Private Sub btnClose_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnClose.Click
        Me.Close()
    End Sub

    Private Sub Text_Changed(ByVal sender As Object, ByVal e As EventArgs) Handles MyBase.Shown
        ' From here on, typing in any box marks the job sheet as changed.
        For Each box As Control In New Control() {txtSiteName, txtSiteAddress, txtContact, txtPhone, txtDescription, txtWorkDone, txtNotes, txtSignedBy, txtLocation, cboCustomer}
            AddHandler box.TextChanged, Sub() If Not loading Then dirty = True
        Next
        AddHandler dpDate.ValueChanged, Sub() If Not loading Then dirty = True
        AddHandler dpScheduled.ValueChanged, Sub() If Not loading Then dirty = True
        AddHandler cboType.SelectedIndexChanged, Sub() If Not loading Then dirty = True
        AddHandler cboTechnician.SelectedIndexChanged, Sub() If Not loading Then dirty = True
    End Sub

    Private Sub frmGtiJobSheet_FormClosing(ByVal sender As Object, ByVal e As FormClosingEventArgs) Handles MyBase.FormClosing
        If Not dirty OrElse Not btnSave.Enabled Then Exit Sub
        Select Case MessageBox.Show("Save the changes to this job sheet?", Me.Text, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question)
            Case DialogResult.Yes
                If Not SaveJob() Then e.Cancel = True
            Case DialogResult.Cancel
                e.Cancel = True
        End Select
    End Sub

#End Region

End Class

''' <summary>A box to sign in with the mouse, a pen or a finger on a touch screen.</summary>
Public Class frmGtiSignaturePad
    Inherits Form

    Private WithEvents pad As New Panel()
    Private WithEvents btnOk As New Button()
    Private WithEvents btnClear As New Button()
    Private WithEvents btnCancel As New Button()
    Private ReadOnly strokes As New List(Of List(Of Point))
    Private current As List(Of Point)

    Public SignaturePng As Byte()

    Public Sub New()
        Me.Name = "frmGtiSignaturePad"
        Me.Text = "Signature"
        Me.Font = New Font("Segoe UI", 9.0F)
        Me.ClientSize = New Size(624, 300)
        Me.FormBorderStyle = FormBorderStyle.FixedDialog
        Me.MaximizeBox = False : Me.MinimizeBox = False
        Me.ShowInTaskbar = False
        Me.StartPosition = FormStartPosition.CenterParent
        Dim info As New Label() With {.Text = "Sign inside the box.", .AutoSize = True, .Location = New Point(12, 10)}
        pad.SetBounds(12, 32, 600, 220)
        pad.BackColor = Color.White
        pad.BorderStyle = BorderStyle.FixedSingle
        pad.Cursor = Cursors.Cross
        GetType(Panel).GetProperty("DoubleBuffered", Reflection.BindingFlags.Instance Or Reflection.BindingFlags.NonPublic).SetValue(pad, True, Nothing)
        btnClear.SetBounds(12, 262, 90, 28) : btnClear.Text = "Clear"
        btnOk.SetBounds(426, 262, 90, 28) : btnOk.Text = "OK"
        btnCancel.SetBounds(522, 262, 90, 28) : btnCancel.Text = "Cancel"
        Me.Controls.AddRange(New Control() {info, pad, btnClear, btnOk, btnCancel})
        Me.CancelButton = btnCancel
    End Sub

    Private Sub pad_MouseDown(ByVal sender As Object, ByVal e As MouseEventArgs) Handles pad.MouseDown
        If e.Button <> MouseButtons.Left Then Exit Sub
        current = New List(Of Point)
        current.Add(e.Location)
        strokes.Add(current)
    End Sub

    Private Sub pad_MouseMove(ByVal sender As Object, ByVal e As MouseEventArgs) Handles pad.MouseMove
        If current Is Nothing OrElse e.Button <> MouseButtons.Left Then Exit Sub
        current.Add(e.Location)
        pad.Invalidate()
    End Sub

    Private Sub pad_MouseUp(ByVal sender As Object, ByVal e As MouseEventArgs) Handles pad.MouseUp
        current = Nothing
        pad.Invalidate()
    End Sub

    Private Sub pad_Paint(ByVal sender As Object, ByVal e As PaintEventArgs) Handles pad.Paint
        Draw(e.Graphics)
    End Sub

    Private Sub Draw(ByVal g As Graphics)
        g.SmoothingMode = Drawing2D.SmoothingMode.AntiAlias
        Using pen As New Pen(Color.Black, 2.2F)
            pen.StartCap = Drawing2D.LineCap.Round : pen.EndCap = Drawing2D.LineCap.Round : pen.LineJoin = Drawing2D.LineJoin.Round
            For Each stroke As List(Of Point) In strokes
                If stroke.Count = 1 Then
                    g.FillEllipse(Brushes.Black, stroke(0).X - 1, stroke(0).Y - 1, 3, 3)
                ElseIf stroke.Count > 1 Then
                    g.DrawLines(pen, stroke.ToArray())
                End If
            Next
        End Using
    End Sub

    Private Sub btnClear_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnClear.Click
        strokes.Clear()
        pad.Invalidate()
    End Sub

    Private Sub btnOk_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnOk.Click
        Dim points As Integer = 0
        For Each stroke As List(Of Point) In strokes
            points += stroke.Count
        Next
        If points < 8 Then
            MessageBox.Show("Please sign inside the box first.", Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Information)
            Exit Sub
        End If
        Using bmp As New Bitmap(pad.ClientSize.Width, pad.ClientSize.Height)
            Using g As Graphics = Graphics.FromImage(bmp)
                g.Clear(Color.White)
                Draw(g)
            End Using
            Using stream As New MemoryStream()
                bmp.Save(stream, Imaging.ImageFormat.Png)
                SignaturePng = stream.ToArray()
            End Using
        End Using
        Me.DialogResult = DialogResult.OK
        Me.Close()
    End Sub

    Private Sub btnCancel_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnCancel.Click
        Me.DialogResult = DialogResult.Cancel
        Me.Close()
    End Sub

End Class
