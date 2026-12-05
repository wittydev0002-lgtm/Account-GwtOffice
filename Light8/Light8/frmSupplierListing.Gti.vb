Imports CommonLibrary.Commons

' Phase 2 addition to the Creditors and Suppliers list: the supplier invoices screen
' (enter supplier invoices, unpaid supplier invoices, supplier balances) is reachable from here.
Partial Public Class frmSupplierListing

    Private WithEvents btnGtiSupplierInvoices As DevComponents.DotNetBar.ButtonItem

    Private Sub frmSupplierListing_GtiLoad(ByVal sender As Object, ByVal e As EventArgs) Handles MyBase.Load
        If btnGtiSupplierInvoices IsNot Nothing Then Exit Sub
        btnGtiSupplierInvoices = New DevComponents.DotNetBar.ButtonItem("btnGtiSupplierInvoices", "Supplier Invoices")
        btnGtiSupplierInvoices.BeginGroup = True
        btnGtiSupplierInvoices.Tooltip = "Enter supplier invoices and see unpaid invoices and supplier balances"
        Bar14.Items.Insert(Bar14.Items.IndexOf(btnAccountSettlement), btnGtiSupplierInvoices)
        Bar14.RecalcLayout()
    End Sub

    Private Sub btnGtiSupplierInvoices_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnGtiSupplierInvoices.Click
        Using frm As New frmSupplierInvoicesListing
            frm.StartPosition = FormStartPosition.CenterParent
            frm.ShowInTaskbar = False
            frm.MinimizeBox = False
            frm.Size = New Size(1100, 620)
            frm.ShowDialog(Me)
        End Using
    End Sub

End Class
