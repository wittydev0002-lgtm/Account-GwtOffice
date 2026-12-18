Imports CommonLibrary.Commons

' Milestone 4 additions to lists that already existed: customer statements, and files attached to
' customers, suppliers and supplier invoices.

Partial Public Class frmCustomersListing

    Private WithEvents btnGtiStatements As DevComponents.DotNetBar.ButtonItem
    Private WithEvents btnGtiAttachments As DevComponents.DotNetBar.ButtonItem

    Private Sub frmCustomersListing_GtiDocumentsLoad(ByVal sender As Object, ByVal e As EventArgs) Handles MyBase.Load
        If btnGtiStatements IsNot Nothing Then Exit Sub
        btnGtiStatements = New DevComponents.DotNetBar.ButtonItem("btnGtiStatements", "Statements")
        btnGtiStatements.BeginGroup = True
        btnGtiStatements.Tooltip = "Statements for one or many customers: print, PDF or e-mail"
        btnGtiAttachments = New DevComponents.DotNetBar.ButtonItem("btnGtiAttachments", "Attachments")
        btnGtiAttachments.Tooltip = "Files that belong to the selected customer"
        Bar14.Items.Add(btnGtiStatements)
        Bar14.Items.Add(btnGtiAttachments)
        Bar14.RecalcLayout()
    End Sub

    Private Sub btnGtiStatements_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnGtiStatements.Click
        frmGtiStatements.ShowFor(Me.FindForm())
    End Sub

    Private Sub btnGtiAttachments_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnGtiAttachments.Click
        If dGridCustomers.CurrentRow Is Nothing Then Exit Sub
        GetSelectedCustomer()
        If Trim(strSelectedAccount & "") = "" Then Exit Sub
        GtiShowAttachments(Me.FindForm(), GtiAttachCustomer, Trim(strSelectedAccount), "Customer " & Trim(strSelectedAccount) & " " & Trim(strSelectedAccountName & ""))
    End Sub

End Class

Partial Public Class frmSupplierListing

    Private WithEvents btnGtiAttachments As DevComponents.DotNetBar.ButtonItem

    Private Sub frmSupplierListing_GtiDocumentsLoad(ByVal sender As Object, ByVal e As EventArgs) Handles MyBase.Load
        If btnGtiAttachments IsNot Nothing Then Exit Sub
        btnGtiAttachments = New DevComponents.DotNetBar.ButtonItem("btnGtiAttachments", "Attachments")
        btnGtiAttachments.BeginGroup = True
        btnGtiAttachments.Tooltip = "Files that belong to the selected supplier"
        Bar14.Items.Add(btnGtiAttachments)
        Bar14.RecalcLayout()
    End Sub

    Private Sub btnGtiAttachments_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnGtiAttachments.Click
        If dGridCreditors.CurrentRow Is Nothing Then
            MessageBox.Show("Please select a supplier first.", "Attachments", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Exit Sub
        End If
        Dim account As String = Trim(Convert.ToString(dGridCreditors.CurrentRow.Cells(0).Value))
        If account = "" Then Exit Sub
        Dim name As String = ""
        If dGridCreditors.Columns.Count > 1 Then name = Trim(Convert.ToString(dGridCreditors.CurrentRow.Cells(1).Value))
        GtiShowAttachments(Me.FindForm(), GtiAttachSupplier, account, "Supplier " & account & " " & name)
    End Sub

End Class

Partial Public Class frmSupplierInvoicesListing

    Private WithEvents btnGtiAttachments As DevComponents.DotNetBar.ButtonItem

    Private Sub frmSupplierInvoicesListing_GtiDocumentsLoad(ByVal sender As Object, ByVal e As EventArgs) Handles MyBase.Load
        If btnGtiAttachments IsNot Nothing Then Exit Sub
        btnGtiAttachments = New DevComponents.DotNetBar.ButtonItem("btnGtiAttachments", "Attachments")
        btnGtiAttachments.BeginGroup = True
        btnGtiAttachments.Tooltip = "The supplier's invoice or receipt as a file (scan, PDF, Excel) for the selected line"
        Bar9.Items.Add(btnGtiAttachments)
        Bar9.RecalcLayout()
    End Sub

    ' Files the supplier's invoice or receipt: the scan or PDF is kept with the supplier invoice.
    Private Sub btnGtiAttachments_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnGtiAttachments.Click
        If dGrid.CurrentRow Is Nothing Then
            MessageBox.Show("Please select a supplier invoice first.", "Attachments", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Exit Sub
        End If
        Dim number As String = Trim(Convert.ToString(dGrid.CurrentRow.Cells(1).Value))
        If number = "" Then Exit Sub
        GtiShowAttachments(Me.FindForm(), GtiAttachSupplierInvoice, number, "Supplier invoice " & number)
    End Sub

End Class
