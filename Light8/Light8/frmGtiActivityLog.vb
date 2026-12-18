Imports CommonLibrary.Commons

''' <summary>
''' The activity log: who changed what, and when. Shows the changes the program records (documents, job sheets,
''' claims, variations, tools, purchases, settings, backups) with filters, print and export.
''' </summary>
Public Class frmGtiActivityLog
    Inherits Form

    Private ReadOnly dtFrom As New DateTimePicker()
    Private ReadOnly dtTo As New DateTimePicker()
    Private ReadOnly cboUser As New ComboBox()
    Private ReadOnly cboArea As New ComboBox()
    Private ReadOnly txtSearch As New TextBox()
    Private ReadOnly grid As New DataGridView()
    Private ReadOnly lblCount As New Label()
    Private loading As Boolean = True

    Public Sub New()
        Me.Name = "frmGtiActivityLog"
        Me.Text = "Activity Log"
        Me.Font = New Font("Segoe UI", 9.0F)
        Me.BackColor = Color.White
        Me.StartPosition = FormStartPosition.CenterParent
        Me.ClientSize = New Size(1020, 600)
        Me.MinimizeBox = False
        Me.ShowInTaskbar = False
        Me.ShowIcon = False

        Dim top As New Panel() With {.Dock = DockStyle.Top, .Height = 46}
        Dim left As Integer = 12
        Dim addLabel As Action(Of String) = Sub(text As String)
                                                Dim label As New Label() With {.Text = text, .AutoSize = True}
                                                label.Location = New Point(left, 15)
                                                top.Controls.Add(label)
                                                left += TextRenderer.MeasureText(text, Me.Font).Width + 4
                                            End Sub
        Dim place As Action(Of Control, Integer) = Sub(control As Control, width As Integer)
                                                       control.SetBounds(left, 11, width, 23)
                                                       top.Controls.Add(control)
                                                       left += width + 14
                                                   End Sub
        addLabel("From")
        dtFrom.Name = "dtFrom" : dtFrom.Format = DateTimePickerFormat.Custom : dtFrom.CustomFormat = "dd-MM-yyyy"
        dtFrom.Value = Date.Today.AddDays(-30)
        place(dtFrom, 104)
        addLabel("To")
        dtTo.Name = "dtTo" : dtTo.Format = DateTimePickerFormat.Custom : dtTo.CustomFormat = "dd-MM-yyyy"
        place(dtTo, 104)
        addLabel("User")
        cboUser.Name = "cboUser" : cboUser.DropDownStyle = ComboBoxStyle.DropDownList
        place(cboUser, 140)
        addLabel("Area")
        cboArea.Name = "cboArea" : cboArea.DropDownStyle = ComboBoxStyle.DropDownList
        place(cboArea, 170)
        addLabel("Search")
        txtSearch.Name = "txtSearch"
        place(txtSearch, 170)

        grid.Name = "gridLog"
        GtiStyleListGrid(grid)
        grid.Dock = DockStyle.Fill
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill

        Dim bottom As New Panel() With {.Dock = DockStyle.Bottom, .Height = 44}
        Dim btnPrint As New Button() With {.Name = "btnPrint", .Text = "Print"}
        btnPrint.SetBounds(10, 8, 90, 28)
        Dim btnExport As New Button() With {.Name = "btnExport", .Text = "Export to Excel"}
        btnExport.SetBounds(106, 8, 120, 28)
        lblCount.AutoSize = True
        lblCount.ForeColor = Color.DimGray
        lblCount.Location = New Point(240, 14)
        Dim btnClose As New Button() With {.Name = "btnClose", .Text = "Close", .Anchor = AnchorStyles.Top Or AnchorStyles.Right}
        btnClose.SetBounds(Me.ClientSize.Width - 100, 8, 90, 28)
        bottom.Controls.AddRange(New Control() {btnPrint, btnExport, lblCount, btnClose})
        Me.CancelButton = btnClose

        Me.Controls.Add(grid)
        Me.Controls.Add(top)
        Me.Controls.Add(bottom)

        AddHandler btnClose.Click, Sub() Me.Close()
        AddHandler btnExport.Click, Sub() GtiExportGrid(Me, grid, "Activity log")
        AddHandler btnPrint.Click, Sub()
                                       If grid.Rows.Count = 0 Then Exit Sub
                                       Try
                                           DataGridViewPrinter.StartPrint(grid, True, True, "ACTIVITY LOG", dtFrom.Value.ToString("dd-MM-yyyy") & " to " & dtTo.Value.ToString("dd-MM-yyyy"))
                                       Catch ex As Exception
                                           MessageBox.Show("The list could not be printed." & vbCrLf & vbCrLf & ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
                                       End Try
                                   End Sub
        AddHandler dtFrom.ValueChanged, Sub() LoadLog()
        AddHandler dtTo.ValueChanged, Sub() LoadLog()
        AddHandler cboUser.SelectedIndexChanged, Sub() LoadLog()
        AddHandler cboArea.SelectedIndexChanged, Sub() LoadLog()
        AddHandler txtSearch.TextChanged, Sub() LoadLog()
    End Sub

    ' Readable names for the areas (the log stores the name of the table that was changed).
    Private Shared Function AreaName(ByVal tableName As String) As String
        Select Case LCase(Trim(tableName & ""))
            Case "gtijobsheets" : Return "Job sheets"
            Case "gtitools", "gtitoolallocations" : Return "Tools"
            Case "gtiequipment" : Return "Serial numbers"
            Case "gtiprojectmaterials", "gtimaterialpurchases" : Return "Project materials"
            Case "gtiprojectvariations" : Return "Variations"
            Case "gtiattachments" : Return "Attachments"
            Case "gtisettings" : Return "Settings"
            Case "gtidocumentcurrency" : Return "Currency"
            Case "gtifilinglog" : Return "Monthly filing"
            Case "controlnumbers" : Return "Document numbers"
            Case "users" : Return "Users"
            Case "projectsmain" : Return "Projects"
            Case "customersalesmain" : Return "Invoices"
            Case "quotemain" : Return "Quotations"
            Case "proformamain" : Return "Pro formas"
            Case "creditnotesmain" : Return "Credit notes"
            Case "purchasesordermain" : Return "Purchase orders"
            Case "" : Return "Other"
        End Select
        Return Trim(tableName)
    End Function

    Protected Overrides Sub OnLoad(ByVal e As EventArgs)
        MyBase.OnLoad(e)
        cboUser.Items.Add(GtiAllItems)
        cboArea.Items.Add(GtiAllItems)
        Try
            For Each row As DataRow In GtiTable("SELECT DISTINCT UserName FROM ActivityTrek WHERE ISNULL(UserName, '') <> '' ORDER BY UserName").Rows
                cboUser.Items.Add(Trim(Convert.ToString(row(0))))
            Next
            Dim areas As New List(Of String)
            For Each row As DataRow In GtiTable("SELECT DISTINCT TableName FROM ActivityTrek").Rows
                Dim name As String = AreaName(Convert.ToString(row(0)))
                If Not areas.Contains(name) Then areas.Add(name)
            Next
            If Not areas.Contains("Project claims") Then areas.Add("Project claims")
            areas.Sort()
            cboArea.Items.AddRange(areas.ToArray())
        Catch ex As Exception
        End Try
        cboUser.SelectedIndex = 0
        cboArea.SelectedIndex = 0
        loading = False
        LoadLog()
    End Sub

    Private Sub LoadLog()
        If loading Then Exit Sub
        Try
            Dim fromText As String = dtFrom.Value.Date.ToString("yyyy-MM-dd")
            Dim endText As String = dtTo.Value.Date.AddDays(1).ToString("yyyy-MM-dd")
            Dim result As New DataTable()
            result.Columns.Add("Date and time", GetType(Date))
            result.Columns.Add("User", GetType(String))
            result.Columns.Add("Area", GetType(String))
            result.Columns.Add("What happened", GetType(String))
            Dim rows As New List(Of Object())
            For Each row As DataRow In GtiTable("SELECT TransDate, UserName, Branch, TableName, Activity FROM ActivityTrek WHERE TransDate >= ? AND TransDate < ?", fromText, endText).Rows
                Dim user As String = Trim(Convert.ToString(row("UserName")))
                If Trim(Convert.ToString(row("Branch"))) = "Mobile" Then user &= " (phone)"
                rows.Add(New Object() {row("TransDate"), user, AreaName(Convert.ToString(row("TableName"))), Trim(Convert.ToString(row("Activity")))})
            Next
            If GtiTableExists("GtiClaimLog") Then
                For Each row As DataRow In GtiTable("SELECT ChangedOn, UserName, ProjectNumber, ClaimNumber, Detail FROM GtiClaimLog WHERE ChangedOn >= ? AND ChangedOn < ?", fromText, endText).Rows
                    Dim claim As Integer = CInt(GtiNumber(row("ClaimNumber")))
                    rows.Add(New Object() {row("ChangedOn"), Trim(Convert.ToString(row("UserName"))), "Project claims",
                        "Project " & CInt(GtiNumber(row("ProjectNumber"))) & If(claim > 0, ", claim " & claim, "") & ": " & Trim(Convert.ToString(row("Detail")))})
                Next
            End If
            rows.Sort(Function(a As Object(), b As Object()) CDate(b(0)).CompareTo(CDate(a(0))))
            Dim userFilter As String = Convert.ToString(cboUser.SelectedItem)
            Dim areaFilter As String = Convert.ToString(cboArea.SelectedItem)
            Dim search As String = LCase(Trim(txtSearch.Text))
            For Each item As Object() In rows
                Dim user As String = Convert.ToString(item(1))
                If userFilter <> GtiAllItems AndAlso Not user.StartsWith(userFilter, StringComparison.OrdinalIgnoreCase) Then Continue For
                If areaFilter <> GtiAllItems AndAlso Convert.ToString(item(2)) <> areaFilter Then Continue For
                If search <> "" AndAlso Not LCase(Convert.ToString(item(3))).Contains(search) Then Continue For
                result.Rows.Add(item)
            Next
            grid.DataSource = result
            grid.Columns("Date and time").DefaultCellStyle.Format = "dd-MM-yyyy HH:mm"
            grid.Columns("Date and time").FillWeight = 22
            grid.Columns("User").FillWeight = 20
            grid.Columns("Area").FillWeight = 22
            grid.Columns("What happened").FillWeight = 100
            lblCount.Text = result.Rows.Count & " line(s)."
        Catch ex As Exception
            MessageBox.Show("The activity log could not be read." & vbCrLf & vbCrLf & ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

End Class
