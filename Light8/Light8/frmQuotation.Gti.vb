Imports CommonLibrary.Commons

' Phase 2 addition to the Quotation screen: a saved quote can be turned into a pro forma invoice
' (as well as into an invoice). The quote itself stays as it is.
' Later addition: labour (quantity and rate) on every line and a P&G percentage on the subtotal.
Partial Public Class frmQuotation

    Private WithEvents btnGtiConvertProforma As DevComponents.DotNetBar.ButtonItem

    Private gtiLabourQtyColumn As Integer = -1
    Private gtiLabourRateColumn As Integer = -1
    Private gtiExtrasPanel As Panel
    Private WithEvents txtGtiPg As TextBox
    Private lblGtiLabour As Label
    Private lblGtiPg As Label
    Private lblGtiVat As Label
    Private lblGtiTotal As Label
    Private gtiExtrasLoaded As Boolean

    ' Adds the two labour columns to the lines and a bar with the P&G percentage and the quote total under them.
    Private Sub GtiAddExtras()
        If gtiLabourQtyColumn >= 0 Then Exit Sub
        Dim right As New DataGridViewCellStyle() With {.Alignment = DataGridViewContentAlignment.MiddleRight}
        Dim qty As New DataGridViewTextBoxColumn() With {.Name = "colGtiLabourQty", .HeaderText = "Labour Qty", .Width = 72, .DefaultCellStyle = right,
            .SortMode = DataGridViewColumnSortMode.NotSortable, .ToolTipText = "Labour for this line: hours, days or units"}
        Dim rate As New DataGridViewTextBoxColumn() With {.Name = "colGtiLabourRate", .HeaderText = "Labour Rate", .Width = 78, .DefaultCellStyle = right,
            .SortMode = DataGridViewColumnSortMode.NotSortable, .ToolTipText = "Labour cost for one hour, day or unit, without VAT"}
        gtiLabourQtyColumn = dGrid.Columns.Add(qty)
        gtiLabourRateColumn = dGrid.Columns.Add(rate)
        ' Room for the new columns.
        If dGrid.Columns(0).Width > 100 Then dGrid.Columns(0).Width = 100
        If dGrid.Columns(1).Width > 150 Then dGrid.Columns(1).Width = 150
        If dGrid.Columns(6).Width > 70 Then dGrid.Columns(6).Width = 70

        gtiExtrasPanel = New Panel() With {.Name = "pnlGtiExtras", .Height = 30, .Dock = DockStyle.Bottom, .BackColor = Color.WhiteSmoke, .Width = pnlMain.Width}
        Dim font As New Font("Segoe UI", 8.25F)
        Dim bold As New Font("Segoe UI", 8.25F, FontStyle.Bold)
        Dim left As Integer = 8
        Dim caption As Func(Of String, Label) =
            Function(text As String) As Label
                Dim label As New Label() With {.Text = text, .AutoSize = True, .Font = font, .Location = New Point(left, 8)}
                gtiExtrasPanel.Controls.Add(label)
                left += TextRenderer.MeasureText(text, font).Width + 2
                Return label
            End Function
        Dim value As Func(Of String, Font, Label) =
            Function(name As String, valueFont As Font) As Label
                Dim label As New Label() With {.Name = name, .Text = "0.00", .AutoSize = False, .Font = valueFont, .TextAlign = ContentAlignment.MiddleRight,
                    .BackColor = Color.White, .BorderStyle = BorderStyle.FixedSingle}
                label.SetBounds(left, 5, 88, 20)
                gtiExtrasPanel.Controls.Add(label)
                left += 98
                Return label
            End Function
        caption("Labour")
        lblGtiLabour = value("lblGtiLabour", font)
        caption("P&&G %")
        txtGtiPg = New TextBox() With {.Name = "txtGtiPg", .Font = font, .TextAlign = HorizontalAlignment.Right, .MaxLength = 6}
        txtGtiPg.SetBounds(left, 5, 44, 20)
        gtiExtrasPanel.Controls.Add(txtGtiPg)
        left += 50
        lblGtiPg = value("lblGtiPg", font)
        caption("VAT")
        lblGtiVat = value("lblGtiVat", font)
        caption("Quote total")
        lblGtiTotal = value("lblGtiTotal", bold)
        Dim tip As New ToolTip()
        tip.SetToolTip(txtGtiPg, "Preliminaries and general: a percentage of the subtotal (items less discount, plus labour)")
        tip.SetToolTip(lblGtiTotal, "Items, labour and P&G, with VAT. This is the total printed on the quotation.")
        pnlMain.Controls.Add(gtiExtrasPanel)
        gtiExtrasPanel.SendToBack()
    End Sub

    Private Shared Function GtiCellNumber(ByVal value As Object) As Double
        Dim text As String = Trim(Convert.ToString(value))
        If text = "" OrElse Not IsNumeric(text) Then Return 0
        Return CDbl(text)
    End Function

    ''' <summary>Labour of all lines on the screen.</summary>
    Private Function GtiScreenLabour() As Double
        Dim labour As Double = 0
        If gtiLabourQtyColumn < 0 Then Return 0
        For Each row As DataGridViewRow In dGrid.Rows
            If Trim(Convert.ToString(row.Cells(0).Value)) = "" Then Continue For
            labour += Math.Round(GtiCellNumber(row.Cells(gtiLabourQtyColumn).Value) * GtiCellNumber(row.Cells(gtiLabourRateColumn).Value), 2)
        Next
        Return labour
    End Function

    ''' <summary>The sums of the quote as it stands on the screen.</summary>
    Private Function GtiScreenSums() As GtiQuoteExtras.GtiQuoteTotals
        Dim pg As Double = 0
        If txtGtiPg IsNot Nothing Then pg = GtiCellNumber(txtGtiPg.Text)
        Return GtiQuoteSums(GtiCellNumber(lblSubTotal.Text), GtiCellNumber(lblDiscounts.Text), GtiCellNumber(lblTaxes.Text), GtiScreenLabour(), pg,
            If(dblSalesTaxRate > 0, dblSalesTaxRate, dblDefaultVatRate))
    End Function

    Private Sub GtiShowExtras()
        If gtiExtrasPanel Is Nothing Then Exit Sub
        Try
            Dim sums As GtiQuoteExtras.GtiQuoteTotals = GtiScreenSums()
            lblGtiLabour.Text = Format(sums.Labour, "#,##0.00")
            lblGtiPg.Text = Format(sums.Pg, "#,##0.00")
            lblGtiVat.Text = Format(sums.Vat, "#,##0.00")
            lblGtiTotal.Text = Format(sums.Total, "#,##0.00")
        Catch ex As Exception
        End Try
    End Sub

    ' An opened quote: its labour goes back onto its lines. Runs after the lines themselves were loaded.
    Private Sub frmQuotation_GtiShown(ByVal sender As Object, ByVal e As EventArgs) Handles MyBase.Shown
        GtiLoadExtras()
    End Sub

    ''' <summary>Shows the stored labour and P&amp;G of the opened quote (also used by the tests).</summary>
    Public Sub GtiLoadExtras()
        If gtiExtrasLoaded Then Exit Sub
        gtiExtrasLoaded = True
        Try
            GtiAddExtras()
            If boolEditStatusTwo AndAlso intSelectedTransaction > 0 Then
                For Each pair As KeyValuePair(Of Integer, Double()) In GtiQuoteLabourLines(intSelectedTransaction)
                    If pair.Key < 0 OrElse pair.Key >= dGrid.Rows.Count Then Continue For
                    dGrid.Rows(pair.Key).Cells(gtiLabourQtyColumn).Value = Format(pair.Value(0), "##0.00")
                    dGrid.Rows(pair.Key).Cells(gtiLabourRateColumn).Value = Format(pair.Value(1), "##0.00")
                Next
                Dim pg As Double = GtiQuotePgPercent(intSelectedTransaction)
                txtGtiPg.Text = If(pg > 0, pg.ToString("0.##"), "")
            End If
        Catch ex As Exception
        End Try
        GtiShowExtras()
    End Sub

    Private Sub dGrid_GtiCellEndEdit(ByVal sender As Object, ByVal e As DataGridViewCellEventArgs) Handles dGrid.CellEndEdit
        GtiShowExtras()
    End Sub

    Private Sub lblPayable_GtiTextChanged(ByVal sender As Object, ByVal e As EventArgs) Handles lblPayable.TextChanged
        GtiShowExtras()
    End Sub

    Private Sub txtGtiPg_TextChanged(ByVal sender As Object, ByVal e As EventArgs) Handles txtGtiPg.TextChanged
        GtiShowExtras()
    End Sub

    Private Sub txtGtiPg_KeyPress(ByVal sender As Object, ByVal e As KeyPressEventArgs) Handles txtGtiPg.KeyPress
        If Char.IsControl(e.KeyChar) OrElse Char.IsDigit(e.KeyChar) Then Exit Sub
        If e.KeyChar = "."c AndAlso Not txtGtiPg.Text.Contains(".") Then Exit Sub
        e.Handled = True
    End Sub

    ''' <summary>
    ''' Called when the quote was saved: stores the labour of its lines and the P&amp;G percentage, and puts the full
    ''' total (items, labour and P&amp;G) on the quote, so the list of quotations shows the same total as the printed quote.
    ''' </summary>
    Public Sub GtiSaveQuoteExtras()
        Try
            If gtiLabourQtyColumn < 0 Then Exit Sub
            Dim number As Integer = CInt(Val(txtReference.Text))
            If number <= 0 Then Exit Sub
            ' Same order as the lines were saved in: every row with an item, from the top.
            Dim labour As New Dictionary(Of Integer, Double())
            Dim index As Integer = 0
            For Each row As DataGridViewRow In dGrid.Rows
                If Trim(Convert.ToString(row.Cells(0).Value)) = "" Then Continue For
                Dim qty As Double = GtiCellNumber(row.Cells(gtiLabourQtyColumn).Value)
                Dim rate As Double = GtiCellNumber(row.Cells(gtiLabourRateColumn).Value)
                If Math.Abs(qty * rate) > 0.000001 Then labour(index) = New Double() {qty, rate}
                index += 1
            Next
            Dim sums As GtiQuoteExtras.GtiQuoteTotals = GtiScreenSums()
            GtiSaveQuoteExtraData(number, labour, sums.PgPercent)
            If sums.HasExtras Then
                GtiExecute("UPDATE QuoteMain SET QuoteValue = ?, TotalTaxes = ? WHERE ReferenceNumber = ?", sums.Total, sums.Vat, number)
            End If
        Catch ex As Exception
            MessageBox.Show("The quote was saved, but its labour and P&G could not be stored." & vbCrLf & vbCrLf & ex.Message, "Quotation",
                MessageBoxButtons.OK, MessageBoxIcon.Exclamation)
        End Try
    End Sub

    ''' <summary>
    ''' An invoice made from a quote gets the item lines only. When the quote has labour or P&amp;G the user is told,
    ''' so they can add them to the invoice as lines.
    ''' </summary>
    Private Function GtiConfirmConvertWithExtras() As Boolean
        Try
            Dim sums As GtiQuoteExtras.GtiQuoteTotals = GtiScreenSums()
            If Not sums.HasExtras Then Return True
            Return MessageBox.Show("This quote has labour of " & Format(sums.Labour, "#,##0.00") & " and P&G of " & Format(sums.Pg, "#,##0.00") & "." & vbCrLf & vbCrLf _
                & "The invoice is made from the item lines only. Add the labour and the P&G to the invoice as lines of their own." & vbCrLf & vbCrLf _
                & "Tip: Convert to Pro Forma adds these two lines for you." & vbCrLf & vbCrLf & "Continue?",
                "Convert to Invoice", MessageBoxButtons.YesNo, MessageBoxIcon.Information) = DialogResult.Yes
        Catch ex As Exception
            Return True
        End Try
    End Function

    ' A pro forma has no labour columns: the labour and the P&G of the quote become two lines of the pro forma.
    Private Sub GtiAddExtraLinesToProforma(ByVal transaction As OleDb.OleDbTransaction, ByVal sums As GtiQuoteExtras.GtiQuoteTotals, ByVal proformaNumber As Integer)
        If Not sums.HasExtras Then Exit Sub
        Dim rate As Double = If(Math.Abs(sums.Labour + sums.Pg) > 0.004, sums.ExtraVat / (sums.Labour + sums.Pg), 0)
        Dim inclusive As Boolean = UCase(Trim(strTaxComputationType & "")) = "INCLUSIVE"
        Dim lines As New List(Of KeyValuePair(Of String, Double))
        If Math.Abs(sums.Labour) > 0.004 Then lines.Add(New KeyValuePair(Of String, Double)("LABOUR", sums.Labour))
        If Math.Abs(sums.Pg) > 0.004 Then lines.Add(New KeyValuePair(Of String, Double)("P&G (" & sums.PgPercent.ToString("0.##") & "%)", sums.Pg))
        Dim taxLeft As Double = sums.ExtraVat
        For i As Integer = 0 To lines.Count - 1
            Dim net As Double = lines(i).Value
            Dim tax As Double = If(i = lines.Count - 1, Math.Round(taxLeft, 2), Math.Round(net * rate, 2))
            taxLeft -= tax
            GtiRun(transaction, "INSERT INTO ProformaDetails ([ReferenceNumber], [Quantity], [ItemCode], [Description], [UnitPrice], [Discount], [Tax], " _
                & "[Payable], [SubTotal], [EntryType]) VALUES (?, 1, '--- AN ITEM ---', ?, ?, 0, ?, ?, ?, 'Item')",
                proformaNumber, lines(i).Key, If(inclusive, net + tax, net), tax, net + tax, net)
        Next
    End Sub

    Private Sub frmQuotation_GtiLoad(ByVal sender As Object, ByVal e As EventArgs) Handles MyBase.Load
        If btnGtiConvertProforma IsNot Nothing Then Exit Sub
        btnGtiConvertProforma = New DevComponents.DotNetBar.ButtonItem("btnGtiConvertProforma", "Convert to Pro Forma")
        btnGtiConvertProforma.BeginGroup = True
        btnGtiConvertProforma.Tooltip = "Create a pro forma invoice from this saved quote"
        ' Like "Convert to Invoice": only for a quote that has already been saved.
        btnGtiConvertProforma.Enabled = boolEditStatusTwo
        Bar1.Items.Insert(Bar1.Items.IndexOf(btnConvert) + 1, btnGtiConvertProforma)
        Bar1.RecalcLayout()
        Try
            GtiAddExtras()
        Catch ex As Exception
        End Try
    End Sub

    Private Sub btnGtiConvertProforma_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnGtiConvertProforma.Click
        If IntPublicInvoicing <> 2 Then
            Dim common As New CommonLibrary.Commons.CommonFunctions
            common.DenyAccess()
            Exit Sub
        End If
        Dim quoteNumber As Integer = intSelectedTransaction
        If quoteNumber <= 0 OrElse CInt(GtiNumber(GtiScalar("SELECT COUNT(*) FROM QuoteMain WHERE ReferenceNumber = ?", quoteNumber))) = 0 Then
            MessageBox.Show("Please save the quote first, then open it again to convert it.", "Convert to Pro Forma", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Exit Sub
        End If
        If MessageBox.Show("Create a pro forma invoice from quote " & quoteNumber & "?" & vbCrLf & vbCrLf _
                & "The pro forma is made from the quote as it was last saved. The quote itself is kept.",
                "Convert to Pro Forma", MessageBoxButtons.YesNo, MessageBoxIcon.Question) <> DialogResult.Yes Then Exit Sub

        Dim proformaNumber As Integer = 0
        Dim transaction As OleDb.OleDbTransaction = Nothing
        Try
            Cursor = Cursors.WaitCursor
            ' Next free pro forma number
            proformaNumber = CInt(GtiNumber(GtiScalar("SELECT Proforma FROM ControlNumbers"))) + 1
            While CInt(GtiNumber(GtiScalar("SELECT COUNT(*) FROM ProformaMain WHERE ReferenceNumber = ?", proformaNumber))) > 0
                proformaNumber += 1
            End While

            ' Read before the transaction starts: labour and P&G of the quote become two lines of the pro forma.
            Dim extras As GtiQuoteExtras.GtiQuoteTotals = GtiSavedQuoteSums(quoteNumber)

            transaction = cnn.BeginTransaction()
            GtiRun(transaction, "INSERT INTO ProformaMain ([TransDate], [SalesAgent], [CustomerName], [Address1], [Address2], [Address3], [Address4], " _
                & "[ContactNumber], [EmailAddress], [UserName], [UserBranch], [ReferenceNumber], [Terms], [QuoteValue], [TotalDiscount], [TotalTaxes], " _
                & "[TaxNumber], [CustomerAccountNumber], [IsCustomerStatus], [VatRate]) " _
                & "SELECT CONVERT(SMALLDATETIME, CONVERT(CHAR(10), GETDATE(), 120), 120), [SalesAgent], [CustomerName], [Address1], [Address2], [Address3], [Address4], " _
                & "[ContactNumber], [EmailAddress], ?, ?, ?, [Terms], [QuoteValue], [TotalDiscount], [TotalTaxes], " _
                & "[TaxNumber], [CustomerAccountNumber], [IsCustomerStatus], [VatRate] FROM QuoteMain WHERE ReferenceNumber = ?",
                strUserName & "", strUserBranch & "", proformaNumber, quoteNumber)
            GtiRun(transaction, "INSERT INTO ProformaDetails ([ReferenceNumber], [Quantity], [ItemCode], [Description], [UnitPrice], [Discount], [Tax], " _
                & "[Payable], [SubTotal], [EntryType]) " _
                & "SELECT ?, [Quantity], [ItemCode], [Description], [UnitPrice], [Discount], [Tax], [Payable], [SubTotal], [EntryType] " _
                & "FROM QuoteDetails WHERE ReferenceNumber = ? ORDER BY TransactionId", proformaNumber, quoteNumber)
            GtiAddExtraLinesToProforma(transaction, extras, proformaNumber)
            GtiRun(transaction, "UPDATE ControlNumbers SET Proforma = ? WHERE ISNULL(Proforma, 0) < ?", proformaNumber, proformaNumber)
            transaction.Commit()
            transaction = Nothing
            Try
                GtiCopyDocumentPictures(GtiDocQuotation, quoteNumber, GtiDocProforma, proformaNumber)
            Catch
                ' The pro forma is made; pictures can be added to it again by hand.
            End Try

            GtiLogActivity("ProformaMain", "Quote " & quoteNumber & " converted to pro forma " & proformaNumber)
            Cursor = Cursors.Default
            MessageBox.Show("Pro forma invoice " & proformaNumber & " was created from quote " & quoteNumber & "." & vbCrLf & vbCrLf _
                & "You can open it under Pro Forma Invoices.", "Convert to Pro Forma", MessageBoxButtons.OK, MessageBoxIcon.Information)
        Catch ex As Exception
            If transaction IsNot Nothing Then
                Try
                    transaction.Rollback()
                Catch
                End Try
            End If
            Cursor = Cursors.Default
            MessageBox.Show("The pro forma could not be created. Nothing was changed." & vbCrLf & vbCrLf & ex.Message,
                "Convert to Pro Forma", MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

    Private Shared Sub GtiRun(ByVal transaction As OleDb.OleDbTransaction, ByVal sql As String, ByVal ParamArray args As Object())
        Using cmd As New OleDb.OleDbCommand(sql, cnn, transaction)
            For Each arg As Object In args
                cmd.Parameters.AddWithValue("?", If(arg, DBNull.Value))
            Next
            cmd.ExecuteNonQuery()
        End Using
    End Sub

End Class
