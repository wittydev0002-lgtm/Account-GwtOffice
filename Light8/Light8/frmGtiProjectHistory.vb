Imports CommonLibrary.Commons

''' <summary>
''' Everything that happened on one project in date order: variations, claims, invoices, payments, purchase orders,
''' materials bought, job sheets, tools given out and equipment registered.
''' </summary>
Public Class frmGtiProjectHistory
    Inherits Form

    Private ReadOnly projectNumber As Integer
    Private WithEvents grid As New DataGridView()
    Private WithEvents cboType As New ComboBox()
    Private WithEvents txtSearch As New TextBox()
    Private WithEvents btnRefresh As New Button()
    Private WithEvents btnPrint As New Button()
    Private WithEvents btnExport As New Button()
    Private WithEvents btnClose As New Button()
    Private lblCount As New Label()
    Private pnlTop As New Panel()
    Private data As DataTable
    Private loading As Boolean = False

    Public Sub New(ByVal number As Integer)
        projectNumber = number
        Me.Name = "frmGtiProjectHistory"
        Me.Text = "Project History"
        Me.Font = New Font("Segoe UI", 9.0F)
        Me.BackColor = Color.White
        Me.ClientSize = New Size(1100, 580)
        Me.StartPosition = FormStartPosition.CenterParent
        Me.MinimizeBox = False
        Me.ShowInTaskbar = False
        Me.ShowIcon = False

        pnlTop.Dock = DockStyle.Top
        pnlTop.Height = 44
        pnlTop.BackColor = Color.FromArgb(247, 247, 247)
        Dim caption As New Label() With {.Text = "Show", .AutoSize = True}
        caption.Location = New Point(12, 14)
        cboType.Name = "cboType"
        cboType.SetBounds(54, 10, 190, 23) : cboType.DropDownStyle = ComboBoxStyle.DropDownList
        Dim searchCaption As New Label() With {.Text = "Search", .AutoSize = True}
        searchCaption.Location = New Point(258, 14)
        txtSearch.Name = "txtSearch"
        txtSearch.SetBounds(306, 10, 200, 23)
        btnRefresh.SetBounds(520, 8, 80, 28) : btnRefresh.Text = "Refresh"
        btnPrint.SetBounds(606, 8, 70, 28) : btnPrint.Text = "Print"
        btnExport.SetBounds(682, 8, 120, 28) : btnExport.Text = "Export to Excel"
        lblCount.SetBounds(816, 14, 180, 20) : lblCount.ForeColor = Color.DimGray
        btnClose.SetBounds(998, 8, 90, 28) : btnClose.Text = "Close" : btnClose.Anchor = AnchorStyles.Top Or AnchorStyles.Right
        pnlTop.Controls.AddRange(New Control() {caption, cboType, searchCaption, txtSearch, btnRefresh, btnPrint, btnExport, lblCount, btnClose})

        grid.Name = "gridHistory"
        GtiStyleListGrid(grid)
        grid.Dock = DockStyle.Fill
        Me.Controls.Add(grid)
        Me.Controls.Add(pnlTop)
        Me.CancelButton = btnClose
    End Sub

    Private Sub frmGtiProjectHistory_Load(ByVal sender As Object, ByVal e As EventArgs) Handles MyBase.Load
        Me.Text = "Project History - " & GtiProjectCaption(projectNumber)
        LoadData()
    End Sub

    Private Sub AddEvent(ByVal [date] As Object, ByVal type As String, ByVal reference As String, ByVal details As String, ByVal amount As Object, ByVal by As String)
        Dim value As Date? = GtiToDate([date])
        ' An empty date of the older screens is stored as 1900.
        If Not value.HasValue OrElse value.Value.Year < 1950 Then Exit Sub
        Dim row As DataRow = data.NewRow()
        row("SortDate") = value.Value
        row("Date") = value.Value.ToString("dd-MM-yyyy")
        row("Type") = type
        row("Reference") = reference
        row("Details") = Trim(details)
        If amount IsNot Nothing AndAlso Not IsDBNull(amount) Then row("Amount") = CDec(Math.Round(GtiNumber(amount), 2))
        row("By") = by
        data.Rows.Add(row)
    End Sub

    ''' <summary>Collects the events of the project. Each source is read on its own, so one missing table does not hide the rest.</summary>
    Private Sub LoadData()
        Cursor = Cursors.WaitCursor
        data = New DataTable()
        data.Columns.Add("SortDate", GetType(Date))
        data.Columns.Add("Date", GetType(String))
        data.Columns.Add("Type", GetType(String))
        data.Columns.Add("Reference", GetType(String))
        data.Columns.Add("Details", GetType(String))
        data.Columns.Add("Amount", GetType(Decimal))
        data.Columns.Add("By", GetType(String))
        Dim problems As New List(Of String)
        Dim n As Integer = projectNumber

        Read(problems, "project", Sub()
                                      For Each r As DataRow In GtiTable("SELECT TakeOnDate, ContractName, InitialValue, Owner FROM ProjectsMain WHERE ContractNumber = ?", n).Rows
                                          AddEvent(r("TakeOnDate"), "Project opened", n.ToString(), Convert.ToString(r("ContractName")) & "  -  contract value", r("InitialValue"), Convert.ToString(r("Owner")))
                                      Next
                                  End Sub)
        Read(problems, "variations", Sub()
                                         For Each r As DataRow In GtiTable("SELECT * FROM GtiProjectVariations WHERE ProjectNumber = ?", n).Rows
                                             Dim approved As Boolean = String.Equals(Convert.ToString(r("Status")), "Approved", StringComparison.OrdinalIgnoreCase)
                                             AddEvent(r("VariationDate"), "Variation", "V" & Convert.ToString(r("VariationNumber")),
                                                 Convert.ToString(r("Description")) & "  (" & Convert.ToString(r("Status")) & ")",
                                                 If(approved, r("ApprovedAmount"), r("QuotedAmount")), Convert.ToString(r("UserName")))
                                         Next
                                     End Sub)
        Read(problems, "claims", Sub()
                                     For Each r As DataRow In GtiTable("SELECT * FROM ConstructionClaimsHistory WHERE ProjectNumber = ?", n).Rows
                                         Dim claim As String = "Claim " & Convert.ToString(r("ClaimNumber"))
                                         ' Older claim lines have no claim or receipt date; they are shown on the invoice date.
                                         Dim fallback As Object = r("InvoiceDate")
                                         If GtiNumber(r("ClaimAmount")) <> 0 Then AddEvent(DateOr(r("ClaimDate"), fallback), "Claim", claim, "Claim amount", r("ClaimAmount"), "")
                                         If GtiNumber(r("WorkDoneValue")) <> 0 OrElse Not IsDBNull(r("CertifiedDate")) Then
                                             AddEvent(r("CertifiedDate"), "Claim certified", claim, "Work done value" & If(GtiNumber(r("RetentionPercent")) > 0,
                                                 ", retention " & GtiNumber(r("RetentionPercent")).ToString("0.##") & "%", ""), r("WorkDoneValue"), "")
                                         End If
                                         If GtiNumber(r("InvoiceNumber")) > 0 Then
                                             AddEvent(r("InvoiceDate"), "Invoice", Convert.ToString(r("InvoiceNumber")), claim & "  -  invoice incl. VAT", r("AmountAfterVat"), "")
                                         End If
                                         If GtiNumber(r("CreditNoteNumber")) > 0 Then
                                             AddEvent(r("InvoiceDate"), "Credit note", Convert.ToString(r("CreditNoteNumber")), claim & "  -  credit note incl. VAT", r("CreditNoteAmountAfterVat"), "")
                                         End If
                                         If GtiNumber(r("PaymentAmount1")) <> 0 Then
                                             AddEvent(DateOr(r("PaymentDate1"), fallback), "Payment received", claim, "Receipt 1" & NoDateNote(r("PaymentDate1")), r("PaymentAmount1"), "")
                                         End If
                                         If GtiNumber(r("PaymentAmount2")) <> 0 Then
                                             AddEvent(DateOr(r("PaymentDate2"), fallback), "Payment received", claim, "Receipt 2" & NoDateNote(r("PaymentDate2")), r("PaymentAmount2"), "")
                                         End If
                                     Next
                                 End Sub)
        Read(problems, "claim changes", Sub()
                                            For Each r As DataRow In GtiTable("SELECT * FROM GtiClaimLog WHERE ProjectNumber = ?", n).Rows
                                                AddEvent(r("ChangedOn"), "Claim change", "Claim " & Convert.ToString(r("ClaimNumber")), Convert.ToString(r("Detail")), Nothing, Convert.ToString(r("UserName")))
                                            Next
                                        End Sub)
        Read(problems, "invoices", Sub()
                                       ' Invoices that carry the project number but are not on a claim line
                                       For Each r As DataRow In GtiTable("SELECT InvoiceNumber, TransDate, Amount, Notes, UserName FROM CustomerSalesMain WHERE ProjectNumber = ? " _
                                               & "AND InvoiceNumber NOT IN (SELECT ISNULL(InvoiceNumber, 0) FROM ConstructionClaimsHistory WHERE ProjectNumber = ?)", n, n).Rows
                                           AddEvent(r("TransDate"), "Invoice", Convert.ToString(r("InvoiceNumber")), Convert.ToString(r("Notes")), r("Amount"), Convert.ToString(r("UserName")))
                                       Next
                                   End Sub)
        Read(problems, "purchase orders", Sub()
                                              For Each r As DataRow In GtiTable("SELECT OrderNumber, TransDate, AccountHolder, [Value], Buyer, UserName FROM PurchasesOrderMain WHERE ProjectNumber = ?", n).Rows
                                                  AddEvent(r("TransDate"), "Purchase order", Convert.ToString(r("OrderNumber")), "Supplier: " & Convert.ToString(r("AccountHolder")) _
                                                      & "   Buyer: " & Convert.ToString(r("Buyer")), r("Value"), Convert.ToString(r("UserName")))
                                              Next
                                          End Sub)
        Read(problems, "materials", Sub()
                                        For Each r As DataRow In GtiTable("SELECT b.*, m.Description, m.Unit FROM GtiMaterialPurchases b INNER JOIN GtiProjectMaterials m ON m.MaterialId = b.MaterialId " _
                                                & "WHERE b.ProjectNumber = ? AND (b.Source <> 'Order' OR b.OrderNumber IN (SELECT OrderNumber FROM PurchasesOrderMain))", n).Rows
                                            Dim order As Integer = CInt(GtiNumber(r("OrderNumber")))
                                            Dim reference As String = If(order > 0, "Order " & order, Convert.ToString(r("SupplierInvoice")))
                                            AddEvent(r("PurchaseDate"), "Material bought", reference, GtiQuantityText(GtiNumber(r("Quantity"))) & " " & Convert.ToString(r("Unit")) & " x " _
                                                & Convert.ToString(r("Description")) & If(Trim(Convert.ToString(r("Supplier"))) = "", "", "   from " & Convert.ToString(r("Supplier"))),
                                                GtiNumber(r("Quantity")) * GtiNumber(r("UnitCost")), Convert.ToString(r("UserName")))
                                        Next
                                    End Sub)
        Read(problems, "job sheets", Sub()
                                         For Each r As DataRow In GtiTable("SELECT j.JobNumber, j.JobDate, j.JobType, j.Status, j.Technician, j.SiteName, j.CompletedOn, j.CreatedBy, " _
                                                 & "(SELECT ISNULL(SUM(Hours), 0) FROM GtiJobLabour l WHERE l.JobNumber = j.JobNumber) AS Hours " _
                                                 & "FROM GtiJobSheets j WHERE j.ProjectNumber = ? AND j.Status <> 'Deleted'", n).Rows
                                             Dim job As String = "Job " & Convert.ToString(r("JobNumber"))
                                             AddEvent(r("JobDate"), "Job sheet", job, Convert.ToString(r("JobType")) & "   " & Convert.ToString(r("SiteName")) _
                                                 & If(Trim(Convert.ToString(r("Technician"))) = "", "", "   Technician: " & Convert.ToString(r("Technician"))) _
                                                 & "   Status: " & Convert.ToString(r("Status")), Nothing, Convert.ToString(r("CreatedBy")))
                                             If Not IsDBNull(r("CompletedOn")) Then
                                                 AddEvent(r("CompletedOn"), "Job completed", job, GtiNumber(r("Hours")).ToString("0.##") & " hour(s) booked", Nothing, Convert.ToString(r("Technician")))
                                             End If
                                         Next
                                     End Sub)
        Read(problems, "tools", Sub()
                                    For Each r As DataRow In GtiTable("SELECT a.*, t.ToolName, t.ToolCode FROM GtiToolAllocations a INNER JOIN GtiTools t ON t.ToolId = a.ToolId " _
                                            & "WHERE a.ProjectNumber = ? OR (a.JobNumber > 0 AND a.JobNumber IN (SELECT JobNumber FROM GtiJobSheets WHERE ProjectNumber = ?))", n, n).Rows
                                        Dim tool As String = Trim(Convert.ToString(r("ToolCode")) & " " & Convert.ToString(r("ToolName")))
                                        Dim person As String = Trim(Convert.ToString(r("EmployeeName")))
                                        Dim place As String = If(CInt(GtiNumber(r("JobNumber"))) > 0, "job sheet " & Convert.ToString(r("JobNumber")), "the project")
                                        AddEvent(r("DateOut"), "Tool out", Convert.ToString(r("ToolCode")), tool & " allocated to " & place & If(person = "", "", " (" & person & ")"), Nothing, Convert.ToString(r("UserName")))
                                        If Not IsDBNull(r("DateReturned")) Then
                                            AddEvent(r("DateReturned"), "Tool returned", Convert.ToString(r("ToolCode")), tool & "   condition: " & Convert.ToString(r("ReturnCondition")), Nothing, Convert.ToString(r("UserName")))
                                        End If
                                    Next
                                End Sub)
        Read(problems, "equipment", Sub()
                                        For Each r As DataRow In GtiTable("SELECT * FROM GtiEquipment WHERE ProjectNumber = ?", n).Rows
                                            Dim months As Integer = CInt(GtiNumber(r("WarrantyMonths")))
                                            AddEvent(r("FlaggedOn"), "Equipment registered", Convert.ToString(r("SerialNumber")),
                                                Trim(Convert.ToString(r("Description")) & " " & Convert.ToString(r("Make")) & " " & Convert.ToString(r("Model"))) _
                                                & If(months > 0, "   warranty " & months & " months, to " & GtiDateText(r("WarrantyEnd")), "   no warranty"), Nothing, Convert.ToString(r("UserName")))
                                        Next
                                    End Sub)
        Read(problems, "cash book", Sub()
                                        For Each r As DataRow In GtiTable("SELECT TransactionDate, Amount, Description, Reference, TransactionType, UserName FROM CashbookTransactions WHERE LinkedProject = ?", n).Rows
                                            AddEvent(r("TransactionDate"), If(String.Equals(Convert.ToString(r("TransactionType")), "DEBIT", StringComparison.OrdinalIgnoreCase), "Cash book receipt", "Cash book payment"),
                                                Convert.ToString(r("Reference")), Convert.ToString(r("Description")), r("Amount"), Convert.ToString(r("UserName")))
                                        Next
                                    End Sub)
        Cursor = Cursors.Default

        ' Filter list with the types that occur
        loading = True
        Dim selected As String = Convert.ToString(cboType.SelectedItem)
        Dim types As New SortedDictionary(Of String, Boolean)
        For Each row As DataRow In data.Rows
            types(Convert.ToString(row("Type"))) = True
        Next
        cboType.Items.Clear()
        cboType.Items.Add(GtiAllItems)
        For Each type As String In types.Keys
            cboType.Items.Add(type)
        Next
        cboType.SelectedIndex = Math.Max(0, cboType.Items.IndexOf(selected))
        loading = False
        ShowRows()
        If problems.Count > 0 Then
            MessageBox.Show("Part of the history could not be read:" & vbCrLf & vbCrLf & String.Join(vbCrLf, problems.ToArray()), Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Exclamation)
        End If
    End Sub

    Private Shared Function HasDate(ByVal value As Object) As Boolean
        Dim d As Date? = GtiToDate(value)
        Return d.HasValue AndAlso d.Value.Year >= 1950
    End Function

    Private Shared Function DateOr(ByVal value As Object, ByVal fallback As Object) As Object
        Return If(HasDate(value), value, fallback)
    End Function

    Private Shared Function NoDateNote(ByVal value As Object) As String
        Return If(HasDate(value), "", "  (no receipt date recorded; shown on the invoice date)")
    End Function

    Private Shared Sub Read(ByVal problems As List(Of String), ByVal what As String, ByVal action As Action)
        Try
            action()
        Catch ex As Exception
            problems.Add(what & ": " & ex.Message)
        End Try
    End Sub

    Private Sub ShowRows()
        If data Is Nothing Then Exit Sub
        Dim type As String = Convert.ToString(cboType.SelectedItem)
        Dim search As String = Trim(txtSearch.Text)
        Dim view As DataTable = data.Clone()
        For Each row As DataRow In data.Select("", "SortDate DESC")
            If type <> "" AndAlso type <> GtiAllItems AndAlso Convert.ToString(row("Type")) <> type Then Continue For
            If search <> "" Then
                Dim haystack As String = Convert.ToString(row("Type")) & " " & Convert.ToString(row("Reference")) & " " & Convert.ToString(row("Details")) & " " & Convert.ToString(row("By"))
                If haystack.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0 Then Continue For
            End If
            view.ImportRow(row)
        Next
        grid.DataSource = view
        grid.Columns("SortDate").Visible = False
        grid.Columns("Date").Width = 85
        grid.Columns("Type").Width = 140
        grid.Columns("Reference").Width = 110
        grid.Columns("Details").Width = 520
        grid.Columns("Amount").Width = 110
        grid.Columns("Amount").DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight
        grid.Columns("Amount").DefaultCellStyle.Format = "N2"
        grid.Columns("By").Width = 100
        For Each column As DataGridViewColumn In grid.Columns
            column.SortMode = DataGridViewColumnSortMode.NotSortable
        Next
        lblCount.Text = view.Rows.Count & " line(s)."
    End Sub

    Private Sub Filter_Changed(ByVal sender As Object, ByVal e As EventArgs) Handles cboType.SelectedIndexChanged, txtSearch.TextChanged
        If loading Then Exit Sub
        ShowRows()
    End Sub

    Private Sub btnRefresh_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnRefresh.Click
        LoadData()
    End Sub

    Private Sub btnClose_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnClose.Click
        Me.Close()
    End Sub

    Private Sub btnExport_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnExport.Click
        GtiExportGrid(Me, grid, "Project " & projectNumber & " History")
    End Sub

    Private Sub btnPrint_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnPrint.Click
        If grid.Rows.Count = 0 Then Exit Sub
        Try
            DataGridViewPrinter.StartPrint(grid, True, True, "PROJECT HISTORY  -  " & GtiProjectCaption(projectNumber).ToUpper(), "")
        Catch ex As Exception
            MessageBox.Show("The history could not be printed." & vbCrLf & vbCrLf & ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

End Class
