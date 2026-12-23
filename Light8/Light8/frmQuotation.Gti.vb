Imports CommonLibrary.Commons

' Phase 2 addition to the Quotation screen: a saved quote can be turned into a pro forma invoice
' (as well as into an invoice). The quote itself stays as it is.
Partial Public Class frmQuotation

    Private WithEvents btnGtiConvertProforma As DevComponents.DotNetBar.ButtonItem

    Private Sub frmQuotation_GtiLoad(ByVal sender As Object, ByVal e As EventArgs) Handles MyBase.Load
        If btnGtiConvertProforma IsNot Nothing Then Exit Sub
        btnGtiConvertProforma = New DevComponents.DotNetBar.ButtonItem("btnGtiConvertProforma", "Convert to Pro Forma")
        btnGtiConvertProforma.BeginGroup = True
        btnGtiConvertProforma.Tooltip = "Create a pro forma invoice from this saved quote"
        ' Like "Convert to Invoice": only for a quote that has already been saved.
        btnGtiConvertProforma.Enabled = boolEditStatusTwo
        Bar1.Items.Insert(Bar1.Items.IndexOf(btnConvert) + 1, btnGtiConvertProforma)
        Bar1.RecalcLayout()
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
