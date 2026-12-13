Imports CommonLibrary.Commons

' Purchase order: link to a project and its material list.
' With a project chosen, the order lines that are on the project's material list are checked against the quoted
' quantities before the order is saved (over-ordering and duplicate buying), and are recorded as bought.
Partial Public Class frmOrdersPlacement

    Private WithEvents cboGtiProject As New ComboBox()
    Private WithEvents btnGtiMaterials As New Button()
    Private ReadOnly gtiProjectNumbers As New List(Of Integer)
    Private gtiWarningAccepted As Boolean = False

    ' Adds the Project box and the Materials button to the bottom line of the order. Called from the form's Load.
    Private Sub GtiInitProjectLink()
        Try
            Dim caption As New Label() With {.Text = "Project", .AutoSize = True, .BackColor = Color.Transparent}
            caption.Location = New Point(18, 398)
            cboGtiProject.Name = "cboGtiProject"
            cboGtiProject.DropDownStyle = ComboBoxStyle.DropDownList
            cboGtiProject.SetBounds(64, 394, 186, 21)
            cboGtiProject.DropDownWidth = 360
            btnGtiMaterials.Name = "btnGtiMaterials"
            btnGtiMaterials.Text = "Materials..."
            btnGtiMaterials.SetBounds(254, 393, 80, 25)
            Me.Controls.Add(caption)
            Me.Controls.Add(cboGtiProject)
            Me.Controls.Add(btnGtiMaterials)
            caption.BringToFront()
            cboGtiProject.BringToFront()
            btnGtiMaterials.BringToFront()

            Dim linked As Integer = 0
            If boolEditStatus Then linked = CInt(GtiNumber(GtiScalar("SELECT ProjectNumber FROM PurchasesOrderMain WHERE OrderNumber = ?", intSelectedTransaction)))
            cboGtiProject.Items.Add("(no project)")
            gtiProjectNumbers.Add(0)
            For Each row As DataRow In GtiTable("SELECT ContractNumber, ContractName FROM ProjectsMain WHERE ISNULL(ProjectStatus, 'Active') <> 'Completed' " _
                    & "OR ContractNumber = ? ORDER BY ContractNumber DESC", linked).Rows
                gtiProjectNumbers.Add(CInt(row("ContractNumber")))
                cboGtiProject.Items.Add(Convert.ToString(row("ContractNumber")) & " - " & Convert.ToString(row("ContractName")))
            Next
            cboGtiProject.SelectedIndex = Math.Max(0, gtiProjectNumbers.IndexOf(linked))
        Catch ex As Exception
            ' The order still works without the project link.
            cboGtiProject.Enabled = False
            btnGtiMaterials.Enabled = False
        End Try
    End Sub

    Private Function GtiOrderProject() As Integer
        If cboGtiProject.SelectedIndex < 0 OrElse cboGtiProject.SelectedIndex >= gtiProjectNumbers.Count Then Return 0
        Return gtiProjectNumbers(cboGtiProject.SelectedIndex)
    End Function

    ' Lets the user tick materials of the project; they are added to the order with the quantity that is still to buy.
    Private Sub btnGtiMaterials_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnGtiMaterials.Click
        Dim project As Integer = GtiOrderProject()
        If project <= 0 Then
            MessageBox.Show("Please choose the project first.", "Project Materials", MessageBoxButtons.OK, MessageBoxIcon.Information)
            cboGtiProject.Focus()
            Exit Sub
        End If
        Try
            Dim order As Integer = CInt(GtiNumber(txtOrderNumber.Text))
            Dim source As DataTable = GtiTable("SELECT MaterialId, Description, Unit, QuotedQty FROM GtiProjectMaterials WHERE ProjectNumber = ? ORDER BY MaterialId", project)
            If source.Rows.Count = 0 Then
                MessageBox.Show("This project has no material list yet." & vbCrLf & vbCrLf _
                    & "Open Projects, Project Summary, select the project and click Materials to make the list (it can be imported from the quotation).",
                    "Project Materials", MessageBoxButtons.OK, MessageBoxIcon.Information)
                Exit Sub
            End If
            Dim table As New DataTable()
            table.Columns.Add("Description", GetType(String))
            table.Columns.Add("Unit", GetType(String))
            table.Columns.Add("Quoted", GetType(Double))
            table.Columns.Add("Bought", GetType(Double))
            table.Columns.Add("Still to buy", GetType(Double))
            For Each row As DataRow In source.Rows
                Dim quoted As Double = GtiNumber(row("QuotedQty"))
                Dim bought As Double = GtiMaterialBought(CInt(row("MaterialId")), order)
                table.Rows.Add(Convert.ToString(row("Description")), Convert.ToString(row("Unit")), quoted, bought, Math.Max(0, quoted - bought))
            Next
            Dim picked As List(Of DataRow) = GtiPickRows(Me, "Materials of project " & cboGtiProject.Text,
                "Tick the materials to put on this order. The quantity that is still to buy is filled in and can be changed on the order.", table, False, "frmGtiOrderMaterials")
            If picked Is Nothing OrElse picked.Count = 0 Then Exit Sub
            Dim nextRow As Integer = 0
            For Each line As DataRow In picked
                For p As Integer = nextRow To dGrid.Rows.Count - 1
                    If Convert.ToString(dGrid.Rows(p).Cells(0).Value) = "" Then
                        Dim quantity As Double = Math.Ceiling(GtiNumber(line("Still to buy")))
                        If quantity <= 0 Then quantity = 1
                        dGrid.Rows(p).Cells(0).Value = Strings.Left(Convert.ToString(line("Description")), 250)
                        dGrid.Rows(p).Cells(1).Value = quantity.ToString("0")
                        dGrid.Rows(p).Cells(2).Value = "0.00"
                        dGrid.Rows(p).Cells(3).Value = "0.00"
                        nextRow = p + 1
                        Exit For
                    End If
                Next
            Next
            ComputeTotals()
        Catch ex As Exception
            MessageBox.Show("The project materials could not be shown." & vbCrLf & vbCrLf & ex.Message, "Project Materials", MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

    ' The order lines that are on the material list of the chosen project: material id -> quantity and unit price.
    Private Function GtiMatchedLines(ByVal project As Integer) As List(Of Object())
        Dim matched As New List(Of Object())
        If project <= 0 Then Return matched
        Dim materials As New Dictionary(Of String, Integer)(StringComparer.OrdinalIgnoreCase)
        For Each row As DataRow In GtiTable("SELECT MaterialId, Description FROM GtiProjectMaterials WHERE ProjectNumber = ?", project).Rows
            ' The order keeps at most 250 characters of a description.
            materials(Strings.Left(Trim(Convert.ToString(row("Description"))), 250)) = CInt(row("MaterialId"))
        Next
        If materials.Count = 0 Then Return matched
        For i As Integer = 0 To dGrid.Rows.Count - 1
            Dim description As String = Trim(Convert.ToString(dGrid.Rows(i).Cells(0).Value))
            If description = "" OrElse Not materials.ContainsKey(description) Then Continue For
            ' Same reading of quantity and price as the order itself uses when it is saved.
            Dim quantity As Double = 1
            Dim price As Double = 0
            If IsNumeric(Convert.ToString(dGrid.Rows(i).Cells(1).Value)) Then quantity = CLng(Convert.ToString(dGrid.Rows(i).Cells(1).Value))
            If IsNumeric(Convert.ToString(dGrid.Rows(i).Cells(2).Value)) Then price = CDbl(Convert.ToString(dGrid.Rows(i).Cells(2).Value))
            matched.Add(New Object() {materials(description), quantity, price})
        Next
        Return matched
    End Function

    ' Called before the order is saved. False means the user wants to go back and change the order.
    Private Function GtiCheckProjectMaterials() As Boolean
        gtiWarningAccepted = False
        Try
            Dim project As Integer = GtiOrderProject()
            If project <= 0 Then Return True
            dGrid.EndEdit()
            Dim order As Integer = CInt(GtiNumber(txtOrderNumber.Text))
            Dim totals As New Dictionary(Of Integer, Double)
            For Each line As Object() In GtiMatchedLines(project)
                Dim id As Integer = CInt(line(0))
                If totals.ContainsKey(id) Then totals(id) += CDbl(line(1)) Else totals(id) = CDbl(line(1))
            Next
            Dim warnings As New List(Of String)
            For Each pair As KeyValuePair(Of Integer, Double) In totals
                warnings.AddRange(GtiPurchaseWarnings(pair.Key, pair.Value, txtAccountName.Text, "", order))
            Next
            gtiWarningAccepted = warnings.Count > 0
            Return GtiConfirmPurchaseWarnings(Me, warnings, "Purchase Warning")
        Catch ex As Exception
            Return MessageBox.Show("The order could not be checked against the project materials." & vbCrLf & vbCrLf & ex.Message & vbCrLf & vbCrLf _
                & "Save the order anyway?", "Purchase Warning", MessageBoxButtons.YesNo, MessageBoxIcon.Exclamation) = DialogResult.Yes
        End Try
    End Function

    ' Called while the order is saved: stores the project on the order and records the matched lines as bought.
    Private Sub GtiSaveProjectPurchases()
        Try
            Dim project As Integer = GtiOrderProject()
            Dim order As Integer = CInt(GtiNumber(txtOrderNumber.Text))
            If order <= 0 Then Exit Sub
            GtiExecute("UPDATE PurchasesOrderMain SET ProjectNumber = ? WHERE OrderNumber = ?", project, order)
            GtiExecute("DELETE FROM GtiMaterialPurchases WHERE Source = 'Order' AND OrderNumber = ?", order)
            Dim count As Integer = 0
            For Each line As Object() In GtiMatchedLines(project)
                GtiExecute("INSERT INTO GtiMaterialPurchases (MaterialId, ProjectNumber, PurchaseDate, Supplier, OrderNumber, Quantity, UnitCost, UserName, Source) " _
                    & "VALUES (?, ?, CONVERT(SMALLDATETIME, ?, 120), ?, ?, ?, ?, ?, 'Order')",
                    CInt(line(0)), project, dpDate.Value.ToString("yyyy-MM-dd"), Trim(txtAccountName.Text), order, CDbl(line(1)), CDbl(line(2)), strUserName & "")
                count += 1
            Next
            If count > 0 Then
                GtiLogActivity("GtiMaterialPurchases", "Order " & order & ": " & count & " line(s) booked against the materials of project " & project _
                    & If(gtiWarningAccepted, " (saved after a purchase warning)", ""))
            End If
        Catch ex As Exception
            MessageBox.Show("The order was saved, but its link to the project materials could not be saved." & vbCrLf & vbCrLf & ex.Message,
                "Project Materials", MessageBoxButtons.OK, MessageBoxIcon.Exclamation)
        End Try
    End Sub

End Class
