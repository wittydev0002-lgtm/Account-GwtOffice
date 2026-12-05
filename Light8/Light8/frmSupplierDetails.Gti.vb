Imports CommonLibrary.Commons

' Phase 2 addition to the supplier card: company registration number.
Partial Public Class frmSupplierDetails

    Private txtGtiRegistrationNumber As ComponentFactory.Krypton.Toolkit.KryptonTextBox

    Private Sub frmSupplierDetails_GtiLoad(ByVal sender As Object, ByVal e As EventArgs) Handles MyBase.Load
        If txtGtiRegistrationNumber IsNot Nothing Then Exit Sub
        Dim host As Control = txtVatNumber.Parent
        Dim caption As New ComponentFactory.Krypton.Toolkit.KryptonLabel()
        caption.Values.Text = "Company Reg. No."
        caption.Location = New Point(txtVatNumber.Right + 10, txtVatNumber.Top)
        host.Controls.Add(caption)
        txtGtiRegistrationNumber = New ComponentFactory.Krypton.Toolkit.KryptonTextBox()
        txtGtiRegistrationNumber.Name = "txtGtiRegistrationNumber"
        txtGtiRegistrationNumber.MaxLength = 50
        txtGtiRegistrationNumber.Location = New Point(txtVatNumber.Right + 125, txtVatNumber.Top)
        txtGtiRegistrationNumber.Size = New Size(Math.Max(120, txtEmailAddress.Right - (txtVatNumber.Right + 125)), txtVatNumber.Height)
        txtGtiRegistrationNumber.TabIndex = txtVatNumber.TabIndex + 1
        host.Controls.Add(txtGtiRegistrationNumber)
        caption.BringToFront()
        txtGtiRegistrationNumber.BringToFront()
    End Sub

    ' The supplier's details are in the boxes by now; read the registration number that goes with them.
    Private Sub frmSupplierDetails_GtiShown(ByVal sender As Object, ByVal e As EventArgs) Handles MyBase.Shown
        Try
            If txtGtiRegistrationNumber Is Nothing OrElse Trim(txtAccountNo.Text) = "" Then Exit Sub
            txtGtiRegistrationNumber.Text = Convert.ToString(GtiScalar("SELECT RegistrationNumber FROM Suppliers WHERE AccountNumber = ?", Trim(txtAccountNo.Text)))
        Catch ex As Exception
            ' A missing value must not stop the card from opening.
        End Try
    End Sub

    ' Called from SaveAccountDetails after the supplier record was written.
    Private Sub GtiSaveRegistrationNumber()
        If txtGtiRegistrationNumber Is Nothing Then Exit Sub
        GtiExecute("UPDATE Suppliers SET RegistrationNumber = ? WHERE AccountNumber = ?", Trim(txtGtiRegistrationNumber.Text), txtAccountNo.Text)
    End Sub

End Class
