Imports CommonLibrary.Commons

''' <summary>
''' Contract summary of every project on one screen: original contract value, approved variations, revised totals,
''' certified claims, invoiced, credit notes, received, balance, retention held and what is still to invoice.
''' The figures are calculated the same way as on the Project Claims screen.
''' </summary>
Public Class frmGtiProjectSummary
    Inherits Form

    Private WithEvents grid As New DataGridView()
    Private WithEvents cboClient As New ComboBox()
    Private WithEvents cboStatus As New ComboBox()
    Private WithEvents txtSearch As New TextBox()
    Private WithEvents btnRefresh As New Button()
    Private WithEvents btnClaims As New Button()
    Private WithEvents btnVariations As New Button()
    Private WithEvents btnPrint As New Button()
    Private WithEvents btnExport As New Button()
    Private WithEvents btnMaterials As New Button()
    Private WithEvents btnEquipment As New Button()
    Private WithEvents btnHistory As New Button()
    Private lblCount As New Label()
    Private pnlTop As New Panel()
    Private data As DataTable
    Private loading As Boolean = False

    Private Const AllItems As String = "--- ALL ---"
    Private Const TotalLabel As String = "TOTAL"

    Private Shared ReadOnly AmountColumns As String() = {
        "Contract Value", "Variations", "Other", "Revised excl. VAT", "Revised incl. VAT", "Certified Claims",
        "Invoiced incl. VAT", "Credit Notes", "Received", "Balance Due", "Retention Held", "Still to Invoice"}

    Public Sub New()
        Me.Name = "frmGtiProjectSummary"
        Me.Text = "Project Summary"
        Me.Font = New Font("Segoe UI", 9.0F)
        Me.BackColor = Color.White
        Me.ClientSize = New Size(1180, 600)
        Me.StartPosition = FormStartPosition.CenterParent

        pnlTop.Dock = DockStyle.Top
        pnlTop.Height = 74
        pnlTop.BackColor = Color.FromArgb(247, 247, 247)

        AddCaption("Client", 12, 12)
        cboClient.SetBounds(60, 8, 280, 23) : cboClient.DropDownStyle = ComboBoxStyle.DropDownList
        pnlTop.Controls.Add(cboClient)
        AddCaption("Status", 356, 12)
        cboStatus.SetBounds(404, 8, 130, 23) : cboStatus.DropDownStyle = ComboBoxStyle.DropDownList
        cboStatus.Items.AddRange(New Object() {AllItems, "Active", "On hold", "Completed"})
        pnlTop.Controls.Add(cboStatus)
        AddCaption("Search", 550, 12)
        txtSearch.SetBounds(600, 8, 200, 23)
        pnlTop.Controls.Add(txtSearch)

        btnRefresh.SetBounds(12, 40, 90, 28) : btnRefresh.Text = "Refresh"
        btnClaims.SetBounds(108, 40, 110, 28) : btnClaims.Text = "Open claims"
        btnVariations.SetBounds(224, 40, 100, 28) : btnVariations.Text = "Variations"
        btnPrint.SetBounds(330, 40, 90, 28) : btnPrint.Text = "Print"
        btnExport.SetBounds(426, 40, 120, 28) : btnExport.Text = "Export to Excel"
        btnMaterials.SetBounds(552, 40, 90, 28) : btnMaterials.Text = "Materials"
        btnEquipment.SetBounds(648, 40, 120, 28) : btnEquipment.Text = "Serial / warranty"
        btnHistory.SetBounds(774, 40, 80, 28) : btnHistory.Text = "History"
        btnAttachments.SetBounds(860, 40, 100, 28) : btnAttachments.Text = "Attachments" : btnAttachments.Name = "btnAttachments"
        pnlTop.Controls.AddRange(New Control() {btnRefresh, btnClaims, btnVariations, btnPrint, btnExport, btnMaterials, btnEquipment, btnHistory, btnAttachments})
        lblCount.SetBounds(974, 46, 600, 20)
        lblCount.ForeColor = Color.DimGray
        pnlTop.Controls.Add(lblCount)

        With grid
            .Dock = DockStyle.Fill
            .AllowUserToAddRows = False : .AllowUserToDeleteRows = False : .AllowUserToResizeRows = False
            .ReadOnly = True
            .RowHeadersVisible = False
            .SelectionMode = DataGridViewSelectionMode.FullRowSelect
            .MultiSelect = False
            .BackgroundColor = Color.White
            .AlternatingRowsDefaultCellStyle.BackColor = Color.WhiteSmoke
            .AutoGenerateColumns = True
        End With

        Me.Controls.Add(grid)
        Me.Controls.Add(pnlTop)
    End Sub

    Private Sub AddCaption(ByVal text As String, ByVal x As Integer, ByVal y As Integer)
        Dim label As New Label() With {.Text = text, .AutoSize = True}
        label.Location = New Point(x, y)
        pnlTop.Controls.Add(label)
    End Sub

    Private Sub frmGtiProjectSummary_Load(ByVal sender As Object, ByVal e As EventArgs) Handles MyBase.Load
        loading = True
        cboStatus.SelectedIndex = 0
        loading = False
        LoadData()
    End Sub

    Private Sub LoadData()
        Try
            Cursor = Cursors.WaitCursor
            Dim source As DataTable = GtiTable("SELECT p.ContractNumber, p.ContractName, ISNULL(c.AccountName, '') AS AccountName, p.ProjectStatus, " _
                & "ISNULL(p.InitialValue, 0) AS InitialValue, ISNULL(p.VariationOrders, 0) AS VariationOrders, " _
                & "ISNULL(p.ConBrackets, 0) + ISNULL(p.Overtime, 0) AS OtherValue, " _
                & "ISNULL(h.Certified, 0) AS Certified, ISNULL(h.InvoicedExcl, 0) AS InvoicedExcl, ISNULL(h.CreditExcl, 0) AS CreditExcl, " _
                & "ISNULL(h.Received, 0) AS Received, ISNULL(h.Retention, 0) AS Retention " _
                & "FROM ProjectsMain p LEFT OUTER JOIN Customers c ON c.AccountNumber = p.CustomerNumber " _
                & "LEFT OUTER JOIN (SELECT ProjectNumber, SUM(ISNULL(ClaimAmount, 0)) AS Certified, SUM(ISNULL(AmountBeforeVat, 0)) AS InvoicedExcl, " _
                & "SUM(ISNULL(CreditNoteAmountBeforeVat, 0)) AS CreditExcl, SUM(ISNULL(PaymentAmount1, 0) + ISNULL(PaymentAmount2, 0)) AS Received, " _
                & "SUM(ISNULL(ClaimAmount, 0) * ISNULL(RetentionPercent, 0) / 100) AS Retention " _
                & "FROM ConstructionClaimsHistory GROUP BY ProjectNumber) h ON h.ProjectNumber = p.ContractNumber " _
                & "ORDER BY p.ContractNumber DESC")

            data = New DataTable()
            data.Columns.Add("Proj.#", GetType(String))
            data.Columns.Add("Project", GetType(String))
            data.Columns.Add("Client", GetType(String))
            data.Columns.Add("Status", GetType(String))
            For Each name As String In AmountColumns
                data.Columns.Add(name, GetType(Decimal))
            Next

            Dim vat As Double = 1 + GtiVatFraction()
            Dim byInvoice As Boolean = String.Equals(strClaimsBalanceComputation & "", "Invoice Value", StringComparison.OrdinalIgnoreCase)
            For Each row As DataRow In source.Rows
                Dim contract As Double = GtiNumber(row("InitialValue"))
                Dim variations As Double = GtiNumber(row("VariationOrders"))
                Dim other As Double = GtiNumber(row("OtherValue"))
                Dim revisedExcl As Double = contract + variations + other
                Dim revisedIncl As Double = revisedExcl * vat
                Dim certified As Double = GtiNumber(row("Certified"))
                Dim invoicedIncl As Double = GtiNumber(row("InvoicedExcl")) * vat
                Dim creditIncl As Double = GtiNumber(row("CreditExcl")) * vat
                Dim received As Double = GtiNumber(row("Received"))
                Dim balance As Double = If(byInvoice, invoicedIncl, certified) - (creditIncl + received)
                data.Rows.Add(Convert.ToString(row("ContractNumber")), Convert.ToString(row("ContractName")), Convert.ToString(row("AccountName")),
                    Convert.ToString(row("ProjectStatus")), Money(contract), Money(variations), Money(other), Money(revisedExcl), Money(revisedIncl),
                    Money(certified), Money(invoicedIncl), Money(creditIncl), Money(received), Money(balance),
                    Money(GtiNumber(row("Retention"))), Money(revisedIncl - certified))
            Next

            ' Client list for the filter
            loading = True
            Dim selected As String = Convert.ToString(cboClient.SelectedItem)
            cboClient.Items.Clear()
            cboClient.Items.Add(AllItems)
            Dim clients As New SortedDictionary(Of String, Boolean)(StringComparer.OrdinalIgnoreCase)
            For Each row As DataRow In data.Rows
                Dim client As String = Convert.ToString(row("Client"))
                If client <> "" Then clients(client) = True
            Next
            For Each client As String In clients.Keys
                cboClient.Items.Add(client)
            Next
            cboClient.SelectedIndex = Math.Max(0, cboClient.Items.IndexOf(selected))
            loading = False

            ShowRows()
        Catch ex As Exception
            loading = False
            MessageBox.Show("The project summary could not be loaded." & vbCrLf & vbCrLf & ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
            Cursor = Cursors.Default
        End Try
    End Sub

    Private Shared Function Money(ByVal value As Double) As Decimal
        Return Math.Round(CDec(value), 2)
    End Function

    ' Applies the filters and adds the totals line.
    Private Sub ShowRows()
        If data Is Nothing Then Exit Sub
        Dim view As DataTable = data.Clone()
        Dim client As String = Convert.ToString(cboClient.SelectedItem)
        Dim status As String = Convert.ToString(cboStatus.SelectedItem)
        Dim search As String = Trim(txtSearch.Text)
        Dim totals(AmountColumns.Length - 1) As Decimal

        For Each row As DataRow In data.Rows
            If client <> "" AndAlso client <> AllItems AndAlso Not String.Equals(Convert.ToString(row("Client")), client, StringComparison.OrdinalIgnoreCase) Then Continue For
            If status <> "" AndAlso status <> AllItems AndAlso Not String.Equals(Convert.ToString(row("Status")), status, StringComparison.OrdinalIgnoreCase) Then Continue For
            If search <> "" Then
                Dim haystack As String = Convert.ToString(row("Proj.#")) & " " & Convert.ToString(row("Project")) & " " & Convert.ToString(row("Client"))
                If haystack.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0 Then Continue For
            End If
            view.ImportRow(row)
            For i As Integer = 0 To AmountColumns.Length - 1
                totals(i) += CDec(row(AmountColumns(i)))
            Next
        Next
        Dim count As Integer = view.Rows.Count

        Dim totalRow As DataRow = view.NewRow()
        totalRow("Proj.#") = ""
        totalRow("Project") = TotalLabel
        totalRow("Client") = ""
        totalRow("Status") = ""
        For i As Integer = 0 To AmountColumns.Length - 1
            totalRow(AmountColumns(i)) = totals(i)
        Next
        view.Rows.Add(totalRow)

        grid.DataSource = view
        For Each column As DataGridViewColumn In grid.Columns
            column.SortMode = DataGridViewColumnSortMode.NotSortable
        Next
        grid.Columns("Proj.#").Width = 55
        grid.Columns("Project").Width = 200
        grid.Columns("Client").Width = 180
        grid.Columns("Status").Width = 75
        grid.Columns("Project").Frozen = True
        For Each name As String In AmountColumns
            grid.Columns(name).Width = 105
            grid.Columns(name).DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight
            grid.Columns(name).DefaultCellStyle.Format = "N2"
        Next
        If grid.Rows.Count > 0 Then
            Dim last As DataGridViewRow = grid.Rows(grid.Rows.Count - 1)
            last.DefaultCellStyle.Font = New Font(grid.Font, FontStyle.Bold)
            last.DefaultCellStyle.BackColor = Color.Gainsboro
        End If
        lblCount.Text = count & " project(s) shown.   VAT rate used: " & dblSalesTaxRate.ToString("0.##") & "%"
    End Sub

    Private Function SelectedProjectNumber() As Integer
        If grid.CurrentRow Is Nothing Then Return 0
        Return CInt(GtiNumber(grid.CurrentRow.Cells("Proj.#").Value))
    End Function

    Private Function SelectedProjectName() As String
        If grid.CurrentRow Is Nothing Then Return ""
        Return Convert.ToString(grid.CurrentRow.Cells("Project").Value)
    End Function

    Private Sub Filter_Changed(ByVal sender As Object, ByVal e As EventArgs) Handles cboClient.SelectedIndexChanged, cboStatus.SelectedIndexChanged, txtSearch.TextChanged
        If loading Then Exit Sub
        ShowRows()
    End Sub

    Private Sub btnRefresh_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnRefresh.Click
        LoadData()
    End Sub

    Private Sub btnClaims_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnClaims.Click
        OpenClaims()
    End Sub

    Private Sub grid_CellDoubleClick(ByVal sender As Object, ByVal e As DataGridViewCellEventArgs) Handles grid.CellDoubleClick
        If e.RowIndex >= 0 Then OpenClaims()
    End Sub

    Private Sub OpenClaims()
        Dim projectNumber As Integer = SelectedProjectNumber()
        If projectNumber <= 0 Then
            MessageBox.Show("Please select a project first.", Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Information)
            Exit Sub
        End If
        Using frm As New frmProjectClaims
            frm.StartPosition = FormStartPosition.CenterParent
            frm.ShowInTaskbar = False
            frm.MinimizeBox = False
            frm.Size = New Size(1180, 640)
            AddHandler frm.Shown, Sub() frm.OpenProject(projectNumber)
            frm.ShowDialog(Me)
        End Using
        intSelectedProjectNumber = 0
        LoadData()
    End Sub

    Private Sub btnVariations_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnVariations.Click
        Dim projectNumber As Integer = SelectedProjectNumber()
        If projectNumber <= 0 Then
            MessageBox.Show("Please select a project first.", Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Information)
            Exit Sub
        End If
        Dim saved As Boolean
        Using frm As New frmGtiVariations(projectNumber, SelectedProjectName())
            frm.ShowDialog(Me)
            saved = frm.Saved
        End Using
        If saved Then LoadData()
    End Sub

    ' The project of the selected line, with a message when no project line is selected.
    Private Function ProjectForAction() As Integer
        Dim projectNumber As Integer = SelectedProjectNumber()
        If projectNumber <= 0 Then MessageBox.Show("Please select a project first.", Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Information)
        Return projectNumber
    End Function

    Private Sub btnMaterials_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnMaterials.Click
        Dim projectNumber As Integer = ProjectForAction()
        If projectNumber <= 0 Then Exit Sub
        Using frm As New frmGtiProjectMaterials(projectNumber)
            frm.ShowDialog(Me)
        End Using
    End Sub

    Private Sub btnEquipment_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnEquipment.Click
        Dim projectNumber As Integer = ProjectForAction()
        If projectNumber <= 0 Then Exit Sub
        Using frm As New frmGtiEquipment(projectNumber)
            frm.MinimizeBox = False
            frm.ShowInTaskbar = False
            frm.ShowIcon = False
            frm.ShowDialog(Me)
        End Using
    End Sub

    Private WithEvents btnAttachments As New Button()

    ' Files that belong to the project (drawings, Excel sheets, signed documents).
    Private Sub btnAttachments_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnAttachments.Click
        Dim projectNumber As Integer = ProjectForAction()
        If projectNumber <= 0 Then Exit Sub
        GtiShowAttachments(Me.FindForm(), GtiAttachProject, projectNumber.ToString(), "Project " & GtiProjectCaption(projectNumber))
    End Sub

    Private Sub btnHistory_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnHistory.Click
        Dim projectNumber As Integer = ProjectForAction()
        If projectNumber <= 0 Then Exit Sub
        Using frm As New frmGtiProjectHistory(projectNumber)
            frm.ShowDialog(Me)
        End Using
    End Sub

    Private Sub btnPrint_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnPrint.Click
        If grid.Rows.Count = 0 Then Exit Sub
        Try
            DataGridViewPrinter.StartPrint(grid, True, True, "PROJECT SUMMARY  -  " & Date.Today.ToString("dd-MMM-yyyy").ToUpper(), "")
        Catch ex As Exception
            MessageBox.Show("The summary could not be printed." & vbCrLf & vbCrLf & ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

    Private Sub btnExport_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnExport.Click
        If grid.Rows.Count = 0 Then Exit Sub
        Using dialog As New SaveFileDialog()
            dialog.Filter = "Excel file (*.csv)|*.csv"
            dialog.FileName = "Project Summary " & Date.Today.ToString("yyyy-MM-dd") & ".csv"
            If dialog.ShowDialog(Me) <> DialogResult.OK Then Exit Sub
            Try
                Dim text As New System.Text.StringBuilder()
                Dim headers As New List(Of String)
                For Each column As DataGridViewColumn In grid.Columns
                    headers.Add(Csv(column.HeaderText))
                Next
                text.AppendLine(String.Join(",", headers.ToArray()))
                For Each row As DataGridViewRow In grid.Rows
                    Dim cells As New List(Of String)
                    For Each cell As DataGridViewCell In row.Cells
                        If TypeOf cell.Value Is Decimal Then
                            cells.Add(CDec(cell.Value).ToString("0.00", Globalization.CultureInfo.InvariantCulture))
                        Else
                            cells.Add(Csv(Convert.ToString(cell.Value)))
                        End If
                    Next
                    text.AppendLine(String.Join(",", cells.ToArray()))
                Next
                System.IO.File.WriteAllText(dialog.FileName, text.ToString(), New System.Text.UTF8Encoding(True))
                MessageBox.Show("The summary was saved to:" & vbCrLf & dialog.FileName, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Information)
            Catch ex As Exception
                MessageBox.Show("The file could not be saved." & vbCrLf & vbCrLf & ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
            End Try
        End Using
    End Sub

    Private Shared Function Csv(ByVal value As String) As String
        ' A leading = + - @ would be read by Excel as a formula.
        If value.Length > 0 AndAlso "=+-@".IndexOf(value(0)) >= 0 Then value = "'" & value
        Return """" & value.Replace("""", """""") & """"
    End Function

End Class
