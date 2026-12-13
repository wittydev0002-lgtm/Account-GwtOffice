Imports CommonLibrary.Commons

''' <summary>
''' Serial numbers and warranties of main equipment. An item is flagged with the date, linked to the customer invoice,
''' the client and the project, and the supplier invoice or receipt it was bought on. The warranty starts on the invoice date.
''' </summary>
Public Class frmGtiEquipment
    Inherits Form

    Private WithEvents grid As New DataGridView()
    Private WithEvents cboShow As New ComboBox()
    Private WithEvents txtSearch As New TextBox()
    Private WithEvents btnNew As New Button()
    Private WithEvents btnEdit As New Button()
    Private WithEvents btnDelete As New Button()
    Private WithEvents btnPrint As New Button()
    Private WithEvents btnExport As New Button()
    Private WithEvents btnRefresh As New Button()
    Private lblCount As New Label()
    Private pnlTop As New Panel()
    Private data As DataTable
    Private loading As Boolean = False
    Private ReadOnly onlyProject As Integer

    Private Shared ReadOnly Statuses As String() = {"In warranty", "Expires in 30 days", "Expired", "No warranty", "Not started"}

    ''' <param name="projectNumber">When given, only the items of this project are listed.</param>
    Public Sub New(Optional ByVal projectNumber As Integer = 0)
        onlyProject = projectNumber
        Me.Name = "frmGtiEquipment"
        Me.Text = "Serial Numbers and Warranties"
        Me.Font = New Font("Segoe UI", 9.0F)
        Me.BackColor = Color.White
        Me.ClientSize = New Size(1100, 600)
        Me.StartPosition = FormStartPosition.CenterParent

        pnlTop.Dock = DockStyle.Top
        pnlTop.Height = 74
        pnlTop.BackColor = Color.FromArgb(247, 247, 247)

        AddCaption("Show", 12, 12)
        cboShow.Name = "cboShow"
        cboShow.SetBounds(60, 8, 170, 23) : cboShow.DropDownStyle = ComboBoxStyle.DropDownList
        cboShow.Items.Add(GtiAllItems)
        cboShow.Items.AddRange(Statuses)
        pnlTop.Controls.Add(cboShow)
        AddCaption("Search", 246, 12)
        txtSearch.Name = "txtSearch"
        txtSearch.SetBounds(296, 8, 240, 23)
        pnlTop.Controls.Add(txtSearch)

        btnNew.SetBounds(12, 40, 90, 28) : btnNew.Text = "New item"
        btnEdit.SetBounds(108, 40, 80, 28) : btnEdit.Text = "Edit"
        btnDelete.SetBounds(194, 40, 80, 28) : btnDelete.Text = "Delete"
        btnPrint.SetBounds(280, 40, 80, 28) : btnPrint.Text = "Print"
        btnExport.SetBounds(366, 40, 120, 28) : btnExport.Text = "Export to Excel"
        btnRefresh.SetBounds(492, 40, 80, 28) : btnRefresh.Text = "Refresh"
        pnlTop.Controls.AddRange(New Control() {btnNew, btnEdit, btnDelete, btnPrint, btnExport, btnRefresh})
        lblCount.SetBounds(586, 46, 500, 20)
        lblCount.ForeColor = Color.DimGray
        pnlTop.Controls.Add(lblCount)

        grid.Name = "gridEquipment"
        GtiStyleListGrid(grid)
        grid.Dock = DockStyle.Fill
        Me.Controls.Add(grid)
        Me.Controls.Add(pnlTop)
    End Sub

    Private Sub AddCaption(ByVal text As String, ByVal x As Integer, ByVal y As Integer)
        Dim label As New Label() With {.Text = text, .AutoSize = True}
        label.Location = New Point(x, y)
        pnlTop.Controls.Add(label)
    End Sub

    Private Sub frmGtiEquipment_Load(ByVal sender As Object, ByVal e As EventArgs) Handles MyBase.Load
        If onlyProject > 0 Then Me.Text &= " - Project " & GtiProjectCaption(onlyProject)
        loading = True
        cboShow.SelectedIndex = 0
        loading = False
        LoadData()
    End Sub

#Region "List"

    Private Sub LoadData()
        Try
            Cursor = Cursors.WaitCursor
            Dim keep As String = GtiSelectedCell(grid, "EquipmentId")
            Dim sql As String = "SELECT e.*, ISNULL(p.ContractName, '') AS ProjectName FROM GtiEquipment e " _
                & "LEFT OUTER JOIN ProjectsMain p ON p.ContractNumber = e.ProjectNumber "
            Dim source As DataTable
            If onlyProject > 0 Then
                source = GtiTable(sql & "WHERE e.ProjectNumber = ? ORDER BY e.EquipmentId DESC", onlyProject)
            Else
                source = GtiTable(sql & "ORDER BY e.EquipmentId DESC")
            End If
            data = New DataTable()
            For Each name As String In New String() {"EquipmentId", "Description", "Make", "Model", "Serial no.", "Customer", "Project", "Invoice no.", "Invoice date",
                    "Warranty", "Warranty ends", "Status", "Supplier", "Supplier invoice", "Job sheet", "Flagged on", "Notes"}
                data.Columns.Add(name, GetType(String))
            Next
            For Each row As DataRow In source.Rows
                Dim months As Integer = CInt(GtiNumber(row("WarrantyMonths")))
                Dim projectNumber As Integer = CInt(GtiNumber(row("ProjectNumber")))
                Dim project As String = If(projectNumber > 0, projectNumber & If(Convert.ToString(row("ProjectName")) = "", "", " - " & Convert.ToString(row("ProjectName"))), "")
                Dim invoice As Integer = CInt(GtiNumber(row("InvoiceNumber")))
                Dim job As Integer = CInt(GtiNumber(row("JobNumber")))
                data.Rows.Add(Convert.ToString(row("EquipmentId")), Convert.ToString(row("Description")), Convert.ToString(row("Make")), Convert.ToString(row("Model")),
                    Convert.ToString(row("SerialNumber")), Convert.ToString(row("CustomerName")), project, If(invoice > 0, invoice.ToString(), ""), GtiDateText(row("InvoiceDate")),
                    If(months > 0, months & " months", ""), GtiDateText(row("WarrantyEnd")),
                    GtiWarrantyStatus(GtiToDate(row("WarrantyStart")), GtiToDate(row("WarrantyEnd")), months),
                    Convert.ToString(row("SupplierName")), Convert.ToString(row("SupplierInvoice")), If(job > 0, job.ToString(), ""),
                    GtiDateText(row("FlaggedOn")), Convert.ToString(row("Notes")))
            Next
            ShowRows()
            GtiReselect(grid, "EquipmentId", keep)
        Catch ex As Exception
            MessageBox.Show("The list could not be loaded." & vbCrLf & vbCrLf & ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
            Cursor = Cursors.Default
        End Try
    End Sub

    Private Sub ShowRows()
        If data Is Nothing Then Exit Sub
        Dim view As DataTable = data.Clone()
        Dim show As String = Convert.ToString(cboShow.SelectedItem)
        Dim search As String = Trim(txtSearch.Text)
        Dim expiring As Integer = 0
        For Each row As DataRow In data.Rows
            Dim status As String = Convert.ToString(row("Status"))
            If status = "Expires in 30 days" Then expiring += 1
            If show <> "" AndAlso show <> GtiAllItems AndAlso status <> show Then Continue For
            If search <> "" Then
                Dim haystack As String = String.Join(" ", Array.ConvertAll(row.ItemArray, Function(x) Convert.ToString(x)))
                If haystack.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0 Then Continue For
            End If
            view.ImportRow(row)
        Next
        grid.DataSource = view
        grid.Columns("EquipmentId").Visible = False
        Dim widths As New Dictionary(Of String, Integer) From {{"Description", 220}, {"Make", 90}, {"Model", 100}, {"Serial no.", 130}, {"Customer", 180},
            {"Project", 180}, {"Invoice no.", 80}, {"Invoice date", 85}, {"Warranty", 80}, {"Warranty ends", 95}, {"Status", 120}, {"Supplier", 160},
            {"Supplier invoice", 110}, {"Job sheet", 70}, {"Flagged on", 85}, {"Notes", 220}}
        For Each pair As KeyValuePair(Of String, Integer) In widths
            grid.Columns(pair.Key).Width = pair.Value
        Next
        For Each row As DataGridViewRow In grid.Rows
            Select Case Convert.ToString(row.Cells("Status").Value)
                Case "Expired" : row.Cells("Status").Style.ForeColor = Color.Firebrick
                Case "Expires in 30 days" : row.Cells("Status").Style.ForeColor = Color.DarkOrange
                Case "In warranty" : row.Cells("Status").Style.ForeColor = Color.ForestGreen
            End Select
        Next
        lblCount.Text = view.Rows.Count & " item(s) shown.   " & expiring & " warranty(ies) end within 30 days."
    End Sub

    Private Sub Filter_Changed(ByVal sender As Object, ByVal e As EventArgs) Handles cboShow.SelectedIndexChanged, txtSearch.TextChanged
        If loading Then Exit Sub
        ShowRows()
    End Sub

    Private Sub btnRefresh_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnRefresh.Click
        LoadData()
    End Sub

    Private Sub btnExport_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnExport.Click
        GtiExportGrid(Me, grid, "Serial Numbers and Warranties")
    End Sub

    Private Sub btnPrint_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnPrint.Click
        If grid.Rows.Count = 0 Then Exit Sub
        Try
            DataGridViewPrinter.StartPrint(grid, True, True, "SERIAL NUMBERS AND WARRANTIES  -  " & Date.Today.ToString("dd-MMM-yyyy").ToUpper(), "")
        Catch ex As Exception
            MessageBox.Show("The list could not be printed." & vbCrLf & vbCrLf & ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

    Private Function SelectedId() As Integer
        Dim id As Integer = CInt(GtiNumber(GtiSelectedCell(grid, "EquipmentId")))
        If id <= 0 Then MessageBox.Show("Please select an item first.", Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Information)
        Return id
    End Function

#End Region

#Region "Item card"

    Private Sub btnNew_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnNew.Click
        If EditItem(Me, 0, onlyProject) Then LoadData()
    End Sub

    Private Sub btnEdit_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnEdit.Click
        Dim id As Integer = SelectedId()
        If id > 0 AndAlso EditItem(Me, id) Then LoadData()
    End Sub

    Private Sub grid_CellDoubleClick(ByVal sender As Object, ByVal e As DataGridViewCellEventArgs) Handles grid.CellDoubleClick
        If e.RowIndex >= 0 Then btnEdit_Click(sender, e)
    End Sub

    Private Sub btnDelete_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnDelete.Click
        Dim id As Integer = SelectedId()
        If id <= 0 Then Exit Sub
        Dim description As String = GtiSelectedCell(grid, "Description")
        If MessageBox.Show("Delete this item from the register?" & vbCrLf & vbCrLf & description & "  " & GtiSelectedCell(grid, "Serial no."), Me.Text,
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) <> DialogResult.Yes Then Exit Sub
        Try
            GtiExecute("DELETE FROM GtiEquipment WHERE EquipmentId = ?", id)
            GtiLogActivity("GtiEquipment", "Equipment deleted: " & description & " serial " & GtiSelectedCell(grid, "Serial no."))
            LoadData()
        Catch ex As Exception
            MessageBox.Show("The item could not be deleted." & vbCrLf & vbCrLf & ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

    ''' <summary>Opens the card of one item. Returns True when it was saved.</summary>
    Public Shared Function EditItem(ByVal owner As Form, ByVal equipmentId As Integer, Optional ByVal defaultProject As Integer = 0) As Boolean
        Dim row As DataRow = Nothing
        If equipmentId > 0 Then
            Dim table As DataTable = GtiTable("SELECT * FROM GtiEquipment WHERE EquipmentId = ?", equipmentId)
            If table.Rows.Count = 0 Then Return False
            row = table.Rows(0)
        End If

        Dim customerNames As New List(Of String)
        Dim customerNumbers As New List(Of String)
        For Each c As DataRow In GtiTable("SELECT AccountNumber, AccountName FROM Customers ORDER BY AccountName").Rows
            customerNumbers.Add(Convert.ToString(c("AccountNumber")))
            customerNames.Add(Trim(Convert.ToString(c("AccountName"))))
        Next
        Dim projects As New List(Of String)
        Dim projectNumbers As New List(Of Integer)
        projects.Add("(no project)") : projectNumbers.Add(0)
        For Each p As DataRow In GtiTable("SELECT ContractNumber, ContractName FROM ProjectsMain ORDER BY ContractNumber DESC").Rows
            projectNumbers.Add(CInt(p("ContractNumber")))
            projects.Add(Convert.ToString(p("ContractNumber")) & " - " & Convert.ToString(p("ContractName")))
        Next
        Dim suppliers As New List(Of String)
        For Each s As DataRow In GtiTable("SELECT AccountName FROM Suppliers ORDER BY AccountName").Rows
            suppliers.Add(Trim(Convert.ToString(s(0))))
        Next

        Dim startProject As Integer = If(row Is Nothing, defaultProject, CInt(GtiNumber(row("ProjectNumber"))))
        Dim startCustomer As String = If(row Is Nothing, "", Convert.ToString(row("CustomerName")))
        If row Is Nothing AndAlso defaultProject > 0 Then
            startCustomer = Trim(Convert.ToString(GtiScalar("SELECT c.AccountName FROM ProjectsMain p INNER JOIN Customers c ON c.AccountNumber = p.CustomerNumber WHERE p.ContractNumber = ?", defaultProject)))
        End If

        Using dialog As New GtiInputDialog(If(equipmentId > 0, "Edit Item", "New Item"), "frmGtiEquipmentCard")
            Dim txtInvoice As TextBox = dialog.AddText("Customer invoice no.", "txtInvoiceNumber",
                If(row Is Nothing OrElse GtiNumber(row("InvoiceNumber")) <= 0, "", CInt(GtiNumber(row("InvoiceNumber"))).ToString()), 9, 1, 120)
            Dim note As Label = dialog.AddNote("Type the invoice number and press Tab: date, customer and project are filled in from the invoice.")
            Dim dpInvoice As DateTimePicker = dialog.AddDate("Invoice date", "dpInvoiceDate", If(row Is Nothing, Nothing, GtiToDate(row("InvoiceDate"))), True)
            Dim cboDescription As ComboBox = dialog.AddCombo("Description", "cboDescription", New String() {}, If(row Is Nothing, "", Convert.ToString(row("Description"))), True)
            Dim txtMake As TextBox = dialog.AddText("Make", "txtMake", If(row Is Nothing, "", Convert.ToString(row("Make"))), 100, 1, 200)
            Dim txtModel As TextBox = dialog.AddText("Model", "txtModel", If(row Is Nothing, "", Convert.ToString(row("Model"))), 100, 1, 200)
            Dim txtSerial As TextBox = dialog.AddText("Serial number", "txtSerialNumber", If(row Is Nothing, "", Convert.ToString(row("SerialNumber"))), 100)
            Dim cboCustomer As ComboBox = dialog.AddCombo("Customer", "cboCustomer", customerNames, startCustomer, True)
            Dim cboProject As ComboBox = dialog.AddCombo("Project", "cboProject", projects, projects(Math.Max(0, projectNumbers.IndexOf(startProject))))
            Dim txtJob As TextBox = dialog.AddText("Job sheet no.", "txtJobNumber", If(row Is Nothing OrElse GtiNumber(row("JobNumber")) <= 0, "", CInt(GtiNumber(row("JobNumber"))).ToString()), 9, 1, 120)
            Dim txtMonths As TextBox = dialog.AddText("Warranty (months)", "txtWarrantyMonths", If(row Is Nothing, "12", CInt(GtiNumber(row("WarrantyMonths"))).ToString()), 3, 1, 60)
            Dim lblWarranty As Label = dialog.AddNote("")
            Dim cboSupplier As ComboBox = dialog.AddCombo("Bought from (supplier)", "cboSupplier", suppliers, If(row Is Nothing, "", Convert.ToString(row("SupplierName"))), True)
            Dim txtSupplierInvoice As TextBox = dialog.AddText("Supplier invoice / receipt", "txtSupplierInvoice", If(row Is Nothing, "", Convert.ToString(row("SupplierInvoice"))), 60, 1, 200)
            Dim txtNotes As TextBox = dialog.AddText("Notes", "txtNotes", If(row Is Nothing, "", Convert.ToString(row("Notes"))), 500, 2)

            ' The lines of the invoice are offered as descriptions.
            Dim loadInvoiceLines As Action(Of Integer) =
                Sub(invoiceNumber As Integer)
                    Dim text As String = cboDescription.Text
                    cboDescription.Items.Clear()
                    If invoiceNumber > 0 Then
                        For Each line As DataRow In GtiTable("SELECT DISTINCT Description FROM CustomerSales WHERE InvoiceNumber = ? AND ISNULL(Description, '') <> ''", invoiceNumber).Rows
                            cboDescription.Items.Add(Trim(Convert.ToString(line(0))))
                        Next
                    End If
                    cboDescription.Text = text
                End Sub

            Dim showWarranty As EventHandler =
                Sub()
                    Dim months As Integer
                    Dim start As Date? = GtiPickerDate(dpInvoice)
                    If Not Integer.TryParse(Trim(txtMonths.Text), months) OrElse months <= 0 Then
                        lblWarranty.Text = "No warranty."
                    ElseIf Not start.HasValue Then
                        lblWarranty.Text = "The warranty starts on the invoice date. Tick and set the invoice date."
                    Else
                        lblWarranty.Text = "Warranty from " & start.Value.ToString("dd-MM-yyyy") & " to " & start.Value.AddMonths(months).ToString("dd-MM-yyyy") & "."
                    End If
                End Sub

            Dim invoiceLeft As EventHandler =
                Sub()
                    Dim invoiceNumber As Integer
                    If Not Integer.TryParse(Trim(txtInvoice.Text), invoiceNumber) OrElse invoiceNumber <= 0 Then Exit Sub
                    Dim invoice As DataTable = GtiTable("SELECT m.TransDate, m.CustomerId, m.ProjectNumber, ISNULL(c.AccountName, '') AS AccountName FROM CustomerSalesMain m " _
                        & "LEFT OUTER JOIN Customers c ON c.AccountNumber = m.CustomerId WHERE m.InvoiceNumber = ?", invoiceNumber)
                    If invoice.Rows.Count = 0 Then
                        note.Text = "Invoice " & invoiceNumber & " was not found. The date and customer can be typed by hand."
                        note.ForeColor = Color.Firebrick
                        Exit Sub
                    End If
                    note.Text = "Invoice " & invoiceNumber & " found."
                    note.ForeColor = Color.ForestGreen
                    Dim found As DataRow = invoice.Rows(0)
                    Dim invoiceDate As Date? = GtiToDate(found("TransDate"))
                    If invoiceDate.HasValue Then
                        dpInvoice.Value = invoiceDate.Value.Date
                        dpInvoice.Checked = True
                    End If
                    If Trim(Convert.ToString(found("AccountName"))) <> "" Then cboCustomer.Text = Trim(Convert.ToString(found("AccountName")))
                    Dim projectIndex As Integer = projectNumbers.IndexOf(CInt(GtiNumber(found("ProjectNumber"))))
                    If projectIndex > 0 Then cboProject.SelectedIndex = projectIndex
                    loadInvoiceLines(invoiceNumber)
                    showWarranty(Nothing, EventArgs.Empty)
                End Sub
            AddHandler txtInvoice.Leave, invoiceLeft
            AddHandler dpInvoice.ValueChanged, showWarranty
            AddHandler txtMonths.TextChanged, showWarranty
            If row IsNot Nothing Then loadInvoiceLines(CInt(GtiNumber(row("InvoiceNumber"))))
            showWarranty(Nothing, EventArgs.Empty)

            dialog.Check = Function() As String
                               If Trim(cboDescription.Text) = "" Then Return "Please type the description of the item."
                               Dim number As Integer
                               If Trim(txtInvoice.Text) <> "" AndAlso (Not Integer.TryParse(Trim(txtInvoice.Text), number) OrElse number < 0) Then Return "The invoice number must be a number."
                               If Trim(txtJob.Text) <> "" Then
                                   If Not Integer.TryParse(Trim(txtJob.Text), number) OrElse number < 0 Then Return "The job sheet number must be a number."
                                   If number > 0 AndAlso CInt(GtiNumber(GtiScalar("SELECT COUNT(*) FROM GtiJobSheets WHERE JobNumber = ? AND Status <> 'Deleted'", number))) = 0 Then
                                       Return "Job sheet " & number & " does not exist."
                                   End If
                               End If
                               Dim months As Integer
                               If Trim(txtMonths.Text) <> "" AndAlso (Not Integer.TryParse(Trim(txtMonths.Text), months) OrElse months < 0 OrElse months > 240) Then
                                   Return "The warranty must be a number of months between 0 and 240."
                               End If
                               If months > 0 AndAlso Not GtiPickerDate(dpInvoice).HasValue Then
                                   Return "The warranty starts on the invoice date. Please tick and set the invoice date, or set the warranty to 0 months."
                               End If
                               Return ""
                           End Function
            dialog.Confirm = Function() As Boolean
                                 ' The same serial number twice is usually a typing mistake.
                                 Dim serial As String = Trim(txtSerial.Text)
                                 If serial = "" Then Return True
                                 Dim other As DataTable = GtiTable("SELECT TOP 1 Description, CustomerName FROM GtiEquipment WHERE SerialNumber = ? AND EquipmentId <> ?", serial, equipmentId)
                                 If other.Rows.Count = 0 Then Return True
                                 Return MessageBox.Show("Serial number " & serial & " is already in the register:" & vbCrLf & vbCrLf _
                                     & Convert.ToString(other.Rows(0)("Description")) & "  -  " & Convert.ToString(other.Rows(0)("CustomerName")) & vbCrLf & vbCrLf _
                                     & "Save it a second time?", dialog.Text, MessageBoxButtons.YesNo, MessageBoxIcon.Exclamation, MessageBoxDefaultButton.Button2) = DialogResult.Yes
                             End Function
            If dialog.ShowDialog(owner) <> DialogResult.OK Then Return False

            Try
                Dim months As Integer = CInt(GtiNumber(Trim(txtMonths.Text)))
                Dim invoiceDate As Date? = GtiPickerDate(dpInvoice)
                Dim warrantyEnd As Date? = Nothing
                If months > 0 AndAlso invoiceDate.HasValue Then warrantyEnd = invoiceDate.Value.AddMonths(months)
                Dim customerIndex As Integer = customerNames.FindIndex(Function(x) String.Equals(x, Trim(cboCustomer.Text), StringComparison.OrdinalIgnoreCase))
                Dim args As New List(Of Object)(New Object() {Trim(cboDescription.Text), Trim(txtMake.Text), Trim(txtModel.Text), Trim(txtSerial.Text),
                    CInt(GtiNumber(Trim(txtInvoice.Text))), GtiDbDate(invoiceDate), If(customerIndex >= 0, customerNumbers(customerIndex), ""), Trim(cboCustomer.Text),
                    projectNumbers(Math.Max(0, cboProject.SelectedIndex)), CInt(GtiNumber(Trim(txtJob.Text))), months, GtiDbDate(If(months > 0, invoiceDate, Nothing)),
                    GtiDbDate(warrantyEnd), Trim(cboSupplier.Text), Trim(txtSupplierInvoice.Text), Trim(txtNotes.Text)})
                If equipmentId > 0 Then
                    args.Add(equipmentId)
                    GtiExecute("UPDATE GtiEquipment SET Description = ?, Make = ?, Model = ?, SerialNumber = ?, InvoiceNumber = ?, InvoiceDate = CONVERT(SMALLDATETIME, ?, 120), " _
                        & "CustomerNumber = ?, CustomerName = ?, ProjectNumber = ?, JobNumber = ?, WarrantyMonths = ?, WarrantyStart = CONVERT(SMALLDATETIME, ?, 120), " _
                        & "WarrantyEnd = CONVERT(SMALLDATETIME, ?, 120), SupplierName = ?, SupplierInvoice = ?, Notes = ? WHERE EquipmentId = ?", args.ToArray())
                    GtiLogActivity("GtiEquipment", "Equipment changed: " & Trim(cboDescription.Text) & " serial " & Trim(txtSerial.Text))
                Else
                    args.Add(strUserName & "")
                    GtiExecute("INSERT INTO GtiEquipment (Description, Make, Model, SerialNumber, InvoiceNumber, InvoiceDate, CustomerNumber, CustomerName, ProjectNumber, JobNumber, " _
                        & "WarrantyMonths, WarrantyStart, WarrantyEnd, SupplierName, SupplierInvoice, Notes, UserName) VALUES (?, ?, ?, ?, ?, CONVERT(SMALLDATETIME, ?, 120), ?, ?, ?, ?, " _
                        & "?, CONVERT(SMALLDATETIME, ?, 120), CONVERT(SMALLDATETIME, ?, 120), ?, ?, ?, ?)", args.ToArray())
                    GtiLogActivity("GtiEquipment", "Equipment flagged: " & Trim(cboDescription.Text) & " serial " & Trim(txtSerial.Text))
                End If
                Return True
            Catch ex As Exception
                MessageBox.Show("The item could not be saved." & vbCrLf & vbCrLf & ex.Message, dialog.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
                Return False
            End Try
        End Using
    End Function

#End Region

End Class
