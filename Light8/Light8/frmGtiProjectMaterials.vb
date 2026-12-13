Imports System.Data.OleDb
Imports CommonLibrary.Commons

''' <summary>
''' Materials of one project: the quantities that were quoted, what was bought against them and what is still to buy.
''' Buying more than was quoted, or what looks like the same purchase twice, gives a warning before it is saved.
''' </summary>
Public Class frmGtiProjectMaterials
    Inherits Form

    Private ReadOnly projectNumber As Integer
    Private customerNumber As String = ""
    Private WithEvents grid As New DataGridView()
    Private WithEvents btnAdd As New Button()
    Private WithEvents btnEdit As New Button()
    Private WithEvents btnDelete As New Button()
    Private WithEvents btnImport As New Button()
    Private WithEvents btnPurchase As New Button()
    Private WithEvents btnPurchases As New Button()
    Private WithEvents btnPrint As New Button()
    Private WithEvents btnExport As New Button()
    Private WithEvents btnClose As New Button()
    Private lblCount As New Label()
    Private pnlTop As New Panel()

    Public Sub New(ByVal number As Integer)
        projectNumber = number
        Me.Name = "frmGtiProjectMaterials"
        Me.Text = "Project Materials"
        Me.Font = New Font("Segoe UI", 9.0F)
        Me.BackColor = Color.White
        Me.ClientSize = New Size(1120, 560)
        Me.StartPosition = FormStartPosition.CenterParent
        Me.MinimizeBox = False
        Me.ShowInTaskbar = False
        Me.ShowIcon = False

        pnlTop.Dock = DockStyle.Top
        pnlTop.Height = 70
        pnlTop.BackColor = Color.FromArgb(247, 247, 247)
        btnAdd.SetBounds(12, 8, 100, 28) : btnAdd.Text = "Add material"
        btnEdit.SetBounds(118, 8, 70, 28) : btnEdit.Text = "Edit"
        btnDelete.SetBounds(194, 8, 70, 28) : btnDelete.Text = "Delete"
        btnImport.SetBounds(270, 8, 150, 28) : btnImport.Text = "Import from quotation"
        btnPurchase.SetBounds(436, 8, 120, 28) : btnPurchase.Text = "Record purchase"
        btnPurchases.SetBounds(562, 8, 90, 28) : btnPurchases.Text = "Purchases"
        btnPrint.SetBounds(668, 8, 70, 28) : btnPrint.Text = "Print"
        btnExport.SetBounds(744, 8, 120, 28) : btnExport.Text = "Export to Excel"
        btnClose.SetBounds(1018, 8, 90, 28) : btnClose.Text = "Close" : btnClose.Anchor = AnchorStyles.Top Or AnchorStyles.Right
        pnlTop.Controls.AddRange(New Control() {btnAdd, btnEdit, btnDelete, btnImport, btnPurchase, btnPurchases, btnPrint, btnExport, btnClose})
        lblCount.Name = "lblCount"
        lblCount.SetBounds(12, 44, 1000, 20)
        lblCount.ForeColor = Color.DimGray
        pnlTop.Controls.Add(lblCount)

        grid.Name = "gridMaterials"
        GtiStyleListGrid(grid)
        grid.Dock = DockStyle.Fill
        Me.Controls.Add(grid)
        Me.Controls.Add(pnlTop)
        Me.CancelButton = btnClose
    End Sub

    Private Sub frmGtiProjectMaterials_Load(ByVal sender As Object, ByVal e As EventArgs) Handles MyBase.Load
        Me.Text = "Project Materials - " & GtiProjectCaption(projectNumber)
        customerNumber = Convert.ToString(GtiScalar("SELECT CustomerNumber FROM ProjectsMain WHERE ContractNumber = ?", projectNumber))
        LoadData()
    End Sub

#Region "List"

    Private Sub LoadData()
        Try
            Cursor = Cursors.WaitCursor
            Dim keep As String = GtiSelectedCell(grid, "MaterialId")
            ' A purchase order that was deleted no longer counts as bought.
            GtiExecute("DELETE FROM GtiMaterialPurchases WHERE ProjectNumber = ? AND Source = 'Order' " _
                & "AND OrderNumber NOT IN (SELECT OrderNumber FROM PurchasesOrderMain WHERE ProjectNumber = ?)", projectNumber, projectNumber)
            Dim source As DataTable = GtiTable("SELECT m.MaterialId, m.Description, m.Unit, m.QuotedQty, m.QuoteNumber, m.Notes, " _
                & "ISNULL(b.Bought, 0) AS Bought, ISNULL(b.Cost, 0) AS Cost, b.LastDate, ISNULL(b.Times, 0) AS Times " _
                & "FROM GtiProjectMaterials m LEFT OUTER JOIN (SELECT MaterialId, SUM(Quantity) AS Bought, SUM(Quantity * UnitCost) AS Cost, " _
                & "MAX(PurchaseDate) AS LastDate, COUNT(*) AS Times FROM GtiMaterialPurchases GROUP BY MaterialId) b ON b.MaterialId = m.MaterialId " _
                & "WHERE m.ProjectNumber = ? ORDER BY m.MaterialId", projectNumber)
            Dim view As New DataTable()
            view.Columns.Add("MaterialId", GetType(String))
            view.Columns.Add("Description", GetType(String))
            view.Columns.Add("Unit", GetType(String))
            view.Columns.Add("Quoted", GetType(Decimal))
            view.Columns.Add("Bought", GetType(Decimal))
            view.Columns.Add("Still to buy", GetType(Decimal))
            view.Columns.Add("Status", GetType(String))
            view.Columns.Add("Purchases", GetType(String))
            view.Columns.Add("Last bought", GetType(String))
            view.Columns.Add("Cost", GetType(Decimal))
            view.Columns.Add("Quotation", GetType(String))
            view.Columns.Add("Notes", GetType(String))
            Dim over As Integer = 0
            Dim totalCost As Decimal = 0
            For Each row As DataRow In source.Rows
                Dim quoted As Double = GtiNumber(row("QuotedQty"))
                Dim bought As Double = GtiNumber(row("Bought"))
                Dim status As String
                If bought > quoted + 0.0001 Then
                    status = "OVER by " & GtiQuantityText(bought - quoted)
                    over += 1
                ElseIf bought <= 0 Then
                    status = "Not bought"
                ElseIf bought >= quoted - 0.0001 Then
                    status = "Fully bought"
                Else
                    status = "Partly bought"
                End If
                Dim quote As Integer = CInt(GtiNumber(row("QuoteNumber")))
                totalCost += CDec(Math.Round(GtiNumber(row("Cost")), 2))
                view.Rows.Add(Convert.ToString(row("MaterialId")), Convert.ToString(row("Description")), Convert.ToString(row("Unit")),
                    CDec(quoted), CDec(bought), CDec(Math.Max(0, quoted - bought)), status, Convert.ToString(row("Times")), GtiDateText(row("LastDate")),
                    CDec(Math.Round(GtiNumber(row("Cost")), 2)), If(quote > 0, quote.ToString(), ""), Convert.ToString(row("Notes")))
            Next
            grid.DataSource = view
            grid.Columns("MaterialId").Visible = False
            grid.Columns("Description").Width = 300
            grid.Columns("Unit").Width = 55
            For Each name As String In New String() {"Quoted", "Bought", "Still to buy", "Cost"}
                grid.Columns(name).Width = 85
                grid.Columns(name).DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight
                grid.Columns(name).DefaultCellStyle.Format = If(name = "Cost", "N2", "#,##0.##")
            Next
            grid.Columns("Status").Width = 110
            grid.Columns("Purchases").Width = 70
            grid.Columns("Last bought").Width = 85
            grid.Columns("Quotation").Width = 80
            grid.Columns("Notes").Width = 200
            For Each row As DataGridViewRow In grid.Rows
                Dim status As String = Convert.ToString(row.Cells("Status").Value)
                If status.StartsWith("OVER") Then
                    row.Cells("Status").Style.ForeColor = Color.Firebrick
                    row.Cells("Status").Style.Font = New Font(grid.Font, FontStyle.Bold)
                ElseIf status = "Fully bought" Then
                    row.Cells("Status").Style.ForeColor = Color.ForestGreen
                End If
            Next
            lblCount.Text = view.Rows.Count & " material(s).   " & over & " over the quoted quantity.   Bought so far: " & totalCost.ToString("N2")
            lblCount.ForeColor = If(over > 0, Color.Firebrick, Color.DimGray)
            GtiReselect(grid, "MaterialId", keep)
        Catch ex As Exception
            MessageBox.Show("The materials could not be loaded." & vbCrLf & vbCrLf & ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
            Cursor = Cursors.Default
        End Try
    End Sub

    Private Function SelectedMaterialId() As Integer
        Dim id As Integer = CInt(GtiNumber(GtiSelectedCell(grid, "MaterialId")))
        If id <= 0 Then MessageBox.Show("Please select a material first.", Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Information)
        Return id
    End Function

    Private Sub btnClose_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnClose.Click
        Me.Close()
    End Sub

    Private Sub btnExport_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnExport.Click
        GtiExportGrid(Me, grid, "Project " & projectNumber & " Materials")
    End Sub

    Private Sub btnPrint_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnPrint.Click
        If grid.Rows.Count = 0 Then Exit Sub
        Try
            DataGridViewPrinter.StartPrint(grid, True, True, "PROJECT MATERIALS  -  " & GtiProjectCaption(projectNumber).ToUpper(), "")
        Catch ex As Exception
            MessageBox.Show("The list could not be printed." & vbCrLf & vbCrLf & ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

#End Region

#Region "Materials"

    Private Sub btnAdd_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnAdd.Click
        If EditMaterial(0) Then LoadData()
    End Sub

    Private Sub btnEdit_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnEdit.Click
        Dim id As Integer = SelectedMaterialId()
        If id > 0 AndAlso EditMaterial(id) Then LoadData()
    End Sub

    Private Sub grid_CellDoubleClick(ByVal sender As Object, ByVal e As DataGridViewCellEventArgs) Handles grid.CellDoubleClick
        If e.RowIndex >= 0 Then btnEdit_Click(sender, e)
    End Sub

    Private Function EditMaterial(ByVal materialId As Integer) As Boolean
        Dim row As DataRow = Nothing
        If materialId > 0 Then
            Dim table As DataTable = GtiTable("SELECT * FROM GtiProjectMaterials WHERE MaterialId = ?", materialId)
            If table.Rows.Count = 0 Then Return False
            row = table.Rows(0)
        End If
        Using dialog As New GtiInputDialog(If(materialId > 0, "Edit Material", "Add Material"), "frmGtiMaterialCard")
            Dim txtDescription As TextBox = dialog.AddText("Description", "txtDescription", If(row Is Nothing, "", Convert.ToString(row("Description"))), 450, 2)
            Dim txtUnit As TextBox = dialog.AddText("Unit", "txtUnit", If(row Is Nothing, "", Convert.ToString(row("Unit"))), 20, 1, 80)
            Dim txtQuoted As TextBox = dialog.AddText("Quoted quantity", "txtQuotedQty", If(row Is Nothing, "", GtiNumber(row("QuotedQty")).ToString("0.##")), 12, 1, 100)
            Dim txtNotes As TextBox = dialog.AddText("Notes", "txtNotes", If(row Is Nothing, "", Convert.ToString(row("Notes"))), 300, 2)
            dialog.Check = Function() As String
                               If Trim(txtDescription.Text) = "" Then Return "Please type the description of the material."
                               Dim quantity As Double
                               If Not Double.TryParse(Trim(txtQuoted.Text), quantity) OrElse quantity < 0 Then Return "The quoted quantity must be a number (0 or more)."
                               If CInt(GtiNumber(GtiScalar("SELECT COUNT(*) FROM GtiProjectMaterials WHERE ProjectNumber = ? AND Description = ? AND MaterialId <> ?",
                                       projectNumber, Trim(txtDescription.Text), materialId))) > 0 Then
                                   Return "This material is already on the list of this project. Change the quoted quantity of that line instead."
                               End If
                               Return ""
                           End Function
            If dialog.ShowDialog(Me) <> DialogResult.OK Then Return False
            Try
                If materialId > 0 Then
                    GtiExecute("UPDATE GtiProjectMaterials SET Description = ?, Unit = ?, QuotedQty = ?, Notes = ? WHERE MaterialId = ?",
                        Trim(txtDescription.Text), Trim(txtUnit.Text), GtiNumber(Trim(txtQuoted.Text)), Trim(txtNotes.Text), materialId)
                    If GtiNumber(row("QuotedQty")) <> GtiNumber(Trim(txtQuoted.Text)) Then
                        GtiLogActivity("GtiProjectMaterials", "Project " & projectNumber & ": quoted quantity of " & Trim(txtDescription.Text) & " changed from " _
                            & GtiQuantityText(GtiNumber(row("QuotedQty"))) & " to " & GtiQuantityText(GtiNumber(Trim(txtQuoted.Text))))
                    End If
                Else
                    GtiExecute("INSERT INTO GtiProjectMaterials (ProjectNumber, Description, Unit, QuotedQty, Notes) VALUES (?, ?, ?, ?, ?)",
                        projectNumber, Trim(txtDescription.Text), Trim(txtUnit.Text), GtiNumber(Trim(txtQuoted.Text)), Trim(txtNotes.Text))
                End If
                Return True
            Catch ex As Exception
                MessageBox.Show("The material could not be saved." & vbCrLf & vbCrLf & ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
                Return False
            End Try
        End Using
    End Function

    Private Sub btnDelete_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnDelete.Click
        Dim id As Integer = SelectedMaterialId()
        If id <= 0 Then Exit Sub
        Dim description As String = GtiSelectedCell(grid, "Description")
        If CInt(GtiNumber(GtiScalar("SELECT COUNT(*) FROM GtiMaterialPurchases WHERE MaterialId = ?", id))) > 0 Then
            MessageBox.Show(description & vbCrLf & vbCrLf & "Purchases were recorded for this material, so it cannot be deleted.", Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Information)
            Exit Sub
        End If
        If MessageBox.Show("Delete this material from the project?" & vbCrLf & vbCrLf & description, Me.Text, MessageBoxButtons.YesNo,
                MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) <> DialogResult.Yes Then Exit Sub
        Try
            GtiExecute("DELETE FROM GtiProjectMaterials WHERE MaterialId = ?", id)
            GtiLogActivity("GtiProjectMaterials", "Project " & projectNumber & ": material deleted: " & description)
            LoadData()
        Catch ex As Exception
            MessageBox.Show("The material could not be deleted." & vbCrLf & vbCrLf & ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

    ' Takes the lines of a quotation over as the quoted quantities of this project.
    Private Sub btnImport_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnImport.Click
        Dim quotes As New List(Of String)
        For Each q As DataRow In GtiTable("SELECT TOP 200 ReferenceNumber, TransDate, QuoteValue FROM QuoteMain WHERE CustomerAccountNumber = ? AND ? <> '' " _
                & "ORDER BY TransDate DESC, ReferenceNumber DESC", customerNumber, customerNumber).Rows
            quotes.Add(Convert.ToString(q("ReferenceNumber")) & "  -  " & GtiDateText(q("TransDate")) & "  -  " & GtiNumber(q("QuoteValue")).ToString("N2"))
        Next
        Dim quoteNumber As Integer
        Using dialog As New GtiInputDialog("Import from Quotation", "frmGtiQuotePick")
            dialog.AddNote("Choose a quotation of this client, or type a quotation number.")
            Dim cboQuote As ComboBox = dialog.AddCombo("Quotation", "cboQuotation", quotes, "", True)
            dialog.OkText = "Next"
            dialog.Check = Function() As String
                               Dim text As String = Trim(cboQuote.Text)
                               If text.IndexOf(" "c) > 0 Then text = text.Substring(0, text.IndexOf(" "c))
                               If Not Integer.TryParse(text, quoteNumber) OrElse quoteNumber <= 0 Then Return "Please choose a quotation or type its number."
                               If CInt(GtiNumber(GtiScalar("SELECT COUNT(*) FROM QuoteDetails WHERE ReferenceNumber = ?", quoteNumber))) = 0 Then
                                   Return "Quotation " & quoteNumber & " was not found, or it has no lines."
                               End If
                               Return ""
                           End Function
            If dialog.ShowDialog(Me) <> DialogResult.OK Then Exit Sub
        End Using

        Dim lines As DataTable = GtiTable("SELECT LTRIM(RTRIM(Description)) AS Description, SUM(ISNULL(Quantity, 0)) AS Quantity FROM QuoteDetails " _
            & "WHERE ReferenceNumber = ? AND LTRIM(RTRIM(ISNULL(Description, ''))) <> '' GROUP BY LTRIM(RTRIM(Description)) ORDER BY MIN(TransactionId)", quoteNumber)
        Dim picked As List(Of DataRow) = GtiPickRows(Me, "Quotation " & quoteNumber,
            "Tick the lines that are materials to buy. Lines such as labour can be left out.", lines, True, "frmGtiQuoteLines")
        If picked Is Nothing OrElse picked.Count = 0 Then Exit Sub

        Dim added As Integer = 0
        Dim skipped As Integer = 0
        Dim transaction As OleDbTransaction = Nothing
        Try
            transaction = cnn.BeginTransaction()
            For Each line As DataRow In picked
                Dim description As String = Strings.Left(Convert.ToString(line("Description")), 450)
                If CInt(GtiNumber(GtiScalarLong(transaction, "SELECT COUNT(*) FROM GtiProjectMaterials WHERE ProjectNumber = ? AND Description = ?", projectNumber, description))) > 0 Then
                    skipped += 1
                    Continue For
                End If
                GtiRunLong(transaction, "INSERT INTO GtiProjectMaterials (ProjectNumber, Description, QuotedQty, QuoteNumber) VALUES (?, ?, ?, ?)",
                    projectNumber, description, GtiNumber(line("Quantity")), quoteNumber)
                added += 1
            Next
            transaction.Commit()
            GtiLogActivity("GtiProjectMaterials", "Project " & projectNumber & ": " & added & " material(s) imported from quotation " & quoteNumber)
        Catch ex As Exception
            If transaction IsNot Nothing Then
                Try
                    transaction.Rollback()
                Catch
                End Try
            End If
            MessageBox.Show("The quotation lines could not be imported." & vbCrLf & vbCrLf & ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
            Exit Sub
        End Try
        LoadData()
        MessageBox.Show(added & " material(s) added from quotation " & quoteNumber & "." _
            & If(skipped > 0, vbCrLf & skipped & " line(s) were already on the list and were left as they are.", ""), Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Information)
    End Sub

#End Region

#Region "Purchases"

    Private Sub btnPurchase_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnPurchase.Click
        Dim materialId As Integer = SelectedMaterialId()
        If materialId <= 0 Then Exit Sub
        Dim material As DataTable = GtiTable("SELECT Description, Unit, QuotedQty FROM GtiProjectMaterials WHERE MaterialId = ?", materialId)
        If material.Rows.Count = 0 Then Exit Sub
        Dim description As String = Convert.ToString(material.Rows(0)("Description"))
        Dim unit As String = Convert.ToString(material.Rows(0)("Unit"))
        Dim quoted As Double = GtiNumber(material.Rows(0)("QuotedQty"))
        Dim bought As Double = GtiMaterialBought(materialId)
        Dim suppliers As New List(Of String)
        For Each s As DataRow In GtiTable("SELECT AccountName FROM Suppliers ORDER BY AccountName").Rows
            suppliers.Add(Trim(Convert.ToString(s(0))))
        Next

        Using dialog As New GtiInputDialog("Record Purchase", "frmGtiMaterialPurchase")
            dialog.AddNote(description, 2)
            dialog.AddNote("Quoted: " & GtiQuantityText(quoted) & " " & unit & "     Bought: " & GtiQuantityText(bought) & "     Still to buy: " & GtiQuantityText(Math.Max(0, quoted - bought)))
            Dim dpDate As DateTimePicker = dialog.AddDate("Date", "dpPurchaseDate", Date.Today)
            Dim cboSupplier As ComboBox = dialog.AddCombo("Supplier", "cboSupplier", suppliers, "", True)
            Dim txtInvoice As TextBox = dialog.AddText("Supplier invoice / receipt", "txtSupplierInvoice", "", 60, 1, 200)
            Dim txtOrder As TextBox = dialog.AddText("Our order number", "txtOrderNumber", "", 9, 1, 120)
            Dim txtQuantity As TextBox = dialog.AddText("Quantity bought", "txtQuantity", "", 12, 1, 100)
            Dim txtCost As TextBox = dialog.AddText("Unit cost", "txtUnitCost", "0.00", 15, 1, 100)
            Dim txtNotes As TextBox = dialog.AddText("Notes", "txtNotes", "", 300, 2)
            dialog.OkText = "Save"
            Dim quantity As Double
            Dim cost As Double
            Dim order As Integer
            Dim accepted As Boolean = False
            dialog.Check = Function() As String
                               If dpDate.Value.Date > Date.Today Then Return "The purchase date cannot be in the future."
                               If Not Double.TryParse(Trim(txtQuantity.Text), quantity) OrElse quantity <= 0 Then Return "The quantity must be a number above 0."
                               If Not Double.TryParse(Trim(txtCost.Text), cost) OrElse cost < 0 Then Return "The unit cost must be a number (0 or more)."
                               order = 0
                               If Trim(txtOrder.Text) <> "" AndAlso (Not Integer.TryParse(Trim(txtOrder.Text), order) OrElse order < 0) Then Return "The order number must be a number."
                               Return ""
                           End Function
            dialog.Confirm = Function() As Boolean
                                 Dim warnings As List(Of String) = GtiPurchaseWarnings(materialId, quantity, cboSupplier.Text, txtInvoice.Text, 0)
                                 accepted = warnings.Count > 0
                                 Return GtiConfirmPurchaseWarnings(dialog, warnings, "Purchase Warning")
                             End Function
            If dialog.ShowDialog(Me) <> DialogResult.OK Then Exit Sub
            Try
                GtiExecute("INSERT INTO GtiMaterialPurchases (MaterialId, ProjectNumber, PurchaseDate, Supplier, OrderNumber, SupplierInvoice, Quantity, UnitCost, Notes, UserName, Source) " _
                    & "VALUES (?, ?, CONVERT(SMALLDATETIME, ?, 120), ?, ?, ?, ?, ?, ?, ?, 'Manual')",
                    materialId, projectNumber, dpDate.Value.ToString("yyyy-MM-dd"), Trim(cboSupplier.Text), order, Trim(txtInvoice.Text), quantity, cost, Trim(txtNotes.Text), strUserName & "")
                GtiLogActivity("GtiMaterialPurchases", "Project " & projectNumber & ": bought " & GtiQuantityText(quantity) & " " & unit & " of " & description _
                    & If(accepted, " (saved after a purchase warning)", ""))
                LoadData()
            Catch ex As Exception
                MessageBox.Show("The purchase could not be saved." & vbCrLf & vbCrLf & ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
            End Try
        End Using
    End Sub

    ' The purchases of the selected material, with the option to take a wrong one out again.
    Private Sub btnPurchases_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnPurchases.Click
        Dim materialId As Integer = SelectedMaterialId()
        If materialId <= 0 Then Exit Sub
        Dim description As String = GtiSelectedCell(grid, "Description")
        Using window As New Form()
            window.Name = "frmGtiMaterialPurchases"
            window.Text = "Purchases - " & description
            window.Font = Me.Font
            window.StartPosition = FormStartPosition.CenterParent
            window.ClientSize = New Size(900, 380)
            window.MinimizeBox = False
            window.ShowInTaskbar = False
            window.ShowIcon = False
            Dim list As New DataGridView()
            list.Name = "gridPurchases"
            GtiStyleListGrid(list)
            list.Dock = DockStyle.Fill
            Dim bottom As New Panel() With {.Dock = DockStyle.Bottom, .Height = 44}
            Dim btnRemove As New Button() With {.Text = "Delete purchase"}
            btnRemove.SetBounds(10, 8, 120, 28)
            Dim btnDone As New Button() With {.Text = "Close", .Anchor = AnchorStyles.Top Or AnchorStyles.Right}
            btnDone.SetBounds(window.ClientSize.Width - 100, 8, 90, 28)
            bottom.Controls.AddRange(New Control() {btnRemove, btnDone})
            window.Controls.Add(list)
            window.Controls.Add(bottom)
            window.CancelButton = btnDone
            Dim fill As Action = Sub()
                                     Dim table As DataTable = GtiTable("SELECT PurchaseId, CONVERT(NVARCHAR, PurchaseDate, 105) AS [Date], Supplier, " _
                                         & "CASE WHEN OrderNumber > 0 THEN CAST(OrderNumber AS NVARCHAR) ELSE '' END AS [Order no.], SupplierInvoice AS [Supplier invoice], " _
                                         & "Quantity, UnitCost AS [Unit cost], Quantity * UnitCost AS [Cost], Notes, UserName AS [Recorded by], " _
                                         & "CASE WHEN Source = 'Order' THEN 'Purchase order' ELSE 'Typed here' END AS [From] " _
                                         & "FROM GtiMaterialPurchases WHERE MaterialId = ? ORDER BY PurchaseDate, PurchaseId", materialId)
                                     list.DataSource = table
                                     list.Columns("PurchaseId").Visible = False
                                     For Each name As String In New String() {"Quantity", "Unit cost", "Cost"}
                                         list.Columns(name).DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight
                                         list.Columns(name).DefaultCellStyle.Format = If(name = "Quantity", "#,##0.##", "N2")
                                     Next
                                     list.Columns("Supplier").Width = 180
                                 End Sub
            AddHandler btnDone.Click, Sub() window.Close()
            AddHandler btnRemove.Click,
                Sub()
                    Dim purchaseId As Integer = CInt(GtiNumber(GtiSelectedCell(list, "PurchaseId")))
                    If purchaseId <= 0 Then Exit Sub
                    If GtiSelectedCell(list, "From") = "Purchase order" Then
                        MessageBox.Show("This purchase comes from purchase order " & GtiSelectedCell(list, "Order no.") & "." & vbCrLf _
                            & "Change or delete the purchase order to change it.", window.Text, MessageBoxButtons.OK, MessageBoxIcon.Information)
                        Exit Sub
                    End If
                    If MessageBox.Show("Delete this purchase of " & GtiSelectedCell(list, "Quantity") & " on " & GtiSelectedCell(list, "Date") & "?", window.Text,
                            MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) <> DialogResult.Yes Then Exit Sub
                    GtiExecute("DELETE FROM GtiMaterialPurchases WHERE PurchaseId = ?", purchaseId)
                    GtiLogActivity("GtiMaterialPurchases", "Project " & projectNumber & ": purchase deleted: " & GtiSelectedCell(list, "Quantity") & " of " & description)
                    fill()
                End Sub
            fill()
            window.ShowDialog(Me)
        End Using
        LoadData()
    End Sub

#End Region

End Class
