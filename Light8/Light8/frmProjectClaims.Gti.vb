Imports CommonLibrary.Commons

' Phase 2 additions to the Project Claims screen:
'   - variations register (the Variation Orders total comes from it)
'   - the two adjustment lines are free "Other" lines with a label the user types
'   - per claim: value of work done, certification date, retention percent and retention held
'   - a history of changes to claim amounts (the certified amount replaces the claimed amount; the old figure is kept here)
Partial Public Class frmProjectClaims

    Private Const GtiColWorkDone As Integer = 16
    Private Const GtiColCertifiedDate As Integer = 17
    Private Const GtiColRetentionPercent As Integer = 18
    Private Const GtiColRetention As Integer = 19
    Private Const GtiColOriginalId As Integer = 20

    Private gtiReady As Boolean = False
    Private txtOther1Label As TextBox
    Private txtOther2Label As TextBox
    Private txtDefaultRetention As TextBox
    Private lblRetentionHeld As Label
    Private lblVariationsInfo As Label
    Private WithEvents btnGtiVariations As DevComponents.DotNetBar.ButtonItem
    Private WithEvents btnGtiHistory As DevComponents.DotNetBar.ButtonItem

    ' Claim lines as they were when the project was opened: TransactionId -> claim number and amount.
    Private ReadOnly gtiLoaded As New Dictionary(Of Integer, KeyValuePair(Of Integer, Double))

    Private Sub frmProjectClaims_GtiLoad(ByVal sender As Object, ByVal e As EventArgs) Handles MyBase.Load
        GtiSetup()
    End Sub

    Private Sub GtiSetup()
        If gtiReady Then Exit Sub
        gtiReady = True

        ' --- extra claim columns -------------------------------------------------
        GtiAddColumn("Work done", 85, True, False, "Value of work done to date (excl. VAT)")
        GtiAddColumn("Cert. date", 80, False, False, "Date the claim was certified, typed as dd-mm-yyyy")
        GtiAddColumn("Ret. %", 55, True, False, "Retention percent of this claim")
        GtiAddColumn("Retention", 85, True, True, "Retention held on this claim: claim amount x retention percent")
        dgrid.Columns(GtiAddColumn("OriginalId", 10, False, True, "")).Visible = False

        ' --- the two "Other" lines: the label is typed by the user ---------------
        txtOther1Label = GtiLabelBox(Label19)
        txtOther2Label = GtiLabelBox(Label18)
        Label14.Text = "Variations (approved)"

        ' The variations total comes from the variations register.
        txtVariationOrders.ReadOnly = True
        txtVariationOrders.TabStop = False

        ' --- toolbar ------------------------------------------------------------
        btnGtiVariations = New DevComponents.DotNetBar.ButtonItem("btnGtiVariations", "Variations")
        btnGtiVariations.BeginGroup = True
        btnGtiVariations.Tooltip = "Variations of this project: quoted and approved amounts, status and instruction"
        btnGtiHistory = New DevComponents.DotNetBar.ButtonItem("btnGtiHistory", "History")
        btnGtiHistory.BeginGroup = True
        btnGtiHistory.Tooltip = "Changes made to the claim amounts of this project"
        Dim position As Integer = Bar3.Items.IndexOf(btnPrintClaim)
        Bar3.Items.Insert(position + 1, btnGtiVariations)
        Bar3.Items.Insert(position + 2, btnGtiHistory)
        Bar3.RecalcLayout()

        ' --- retention strip between the project panel and the claim lines --------
        Dim strip As New Panel()
        strip.Height = 30
        strip.Dock = DockStyle.Top
        strip.BackColor = Color.FromArgb(247, 247, 247)
        Dim caption As New Label() With {.Text = "Retention % for new claim lines", .AutoSize = True, .Location = New Point(12, 8)}
        strip.Controls.Add(caption)
        txtDefaultRetention = New TextBox() With {.Location = New Point(200, 5), .Width = 60, .TextAlign = HorizontalAlignment.Right, .Text = "0.00", .MaxLength = 6}
        AddHandler txtDefaultRetention.KeyPress, AddressOf CheckCell
        AddHandler txtDefaultRetention.Validating, AddressOf GtiDefaultRetention_Validating
        strip.Controls.Add(txtDefaultRetention)
        Dim heldCaption As New Label() With {.Text = "Retention held", .AutoSize = True, .Location = New Point(290, 8)}
        strip.Controls.Add(heldCaption)
        lblRetentionHeld = New Label() With {.Location = New Point(385, 5), .Size = New Size(120, 20), .TextAlign = ContentAlignment.MiddleRight,
            .BorderStyle = BorderStyle.FixedSingle, .BackColor = Color.White, .Font = New Font("Arial", 8.0F, FontStyle.Bold), .Text = "0.00"}
        strip.Controls.Add(lblRetentionHeld)
        lblVariationsInfo = New Label() With {.AutoSize = True, .Location = New Point(530, 8), .ForeColor = Color.DimGray}
        strip.Controls.Add(lblVariationsInfo)

        Dim host As Control = KryptonPanel3.Parent
        host.Controls.Add(strip)
        ' Docked directly below the project panel.
        host.Controls.SetChildIndex(strip, host.Controls.GetChildIndex(KryptonPanel3))

        AddHandler btnAddLine.Click, AddressOf GtiLineAdded
    End Sub

    Private Function GtiAddColumn(ByVal header As String, ByVal width As Integer, ByVal isAmount As Boolean, ByVal isReadOnly As Boolean, ByVal tip As String) As Integer
        Dim col As New DataGridViewTextBoxColumn()
        col.HeaderText = header
        col.Name = "gti" & header.Replace(" ", "").Replace(".", "").Replace("%", "Pct")
        col.Width = width
        col.ToolTipText = tip
        col.ReadOnly = isReadOnly
        col.SortMode = DataGridViewColumnSortMode.NotSortable
        If isAmount Then col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight
        If isReadOnly Then col.DefaultCellStyle.BackColor = Color.Gainsboro
        Return dgrid.Columns.Add(col)
    End Function

    ' Puts a text box where the fixed label of an adjustment line was.
    Private Function GtiLabelBox(ByVal oldLabel As Label) As TextBox
        Dim box As New TextBox()
        box.Location = oldLabel.Location
        box.Size = oldLabel.Size
        box.Font = oldLabel.Font
        box.MaxLength = 60
        box.Text = "Other"
        oldLabel.Parent.Controls.Add(box)
        box.BringToFront()
        oldLabel.Visible = False
        Return box
    End Function

    ''' <summary>Columns this file looks after; the older number formatting of the grid must leave them alone.</summary>
    Private Function GtiIsTextColumn(ByVal columnIndex As Integer) As Boolean
        Return columnIndex = GtiColCertifiedDate OrElse columnIndex >= GtiColOriginalId
    End Function

    Private Sub GtiDefaultRetention_Validating(ByVal sender As Object, ByVal e As System.ComponentModel.CancelEventArgs)
        Dim value As Double = GtiNumber(txtDefaultRetention.Text)
        If value < 0 OrElse value > 100 Then
            MessageBox.Show("The retention percent must be between 0 and 100.", "Retention", MessageBoxButtons.OK, MessageBoxIcon.Exclamation)
            e.Cancel = True
            Exit Sub
        End If
        txtDefaultRetention.Text = value.ToString("0.00")
    End Sub

    ''' <summary>Opens the claims of one project directly (used by the project summary).</summary>
    Public Sub OpenProject(ByVal projectNumber As Integer)
        GtiSetup()
        Dim table As DataTable = GtiTable("SELECT p.ContractName, p.CustomerNumber, c.AccountName FROM ProjectsMain p " _
            & "LEFT OUTER JOIN Customers c ON c.AccountNumber = p.CustomerNumber WHERE p.ContractNumber = ?", projectNumber)
        If table.Rows.Count = 0 Then Exit Sub
        intSelectedProjectNumber = projectNumber
        strSelectedDescription = Convert.ToString(table.Rows(0)("ContractName"))
        strSelectedProjectOwnerNumber = Convert.ToString(table.Rows(0)("CustomerNumber"))
        strSelectedAccountName = Convert.ToString(table.Rows(0)("AccountName"))
        SelectProject()
    End Sub

    ' Called from LoadClaimHistory after the claim lines are in the grid.
    Private Sub GtiAfterLoad()
        GtiSetup()
        gtiLoaded.Clear()
        Dim extras As DataTable = GtiTable("SELECT TransactionId, ClaimNumber, ClaimAmount, WorkDoneValue, CertifiedDate, RetentionPercent " _
            & "FROM ConstructionClaimsHistory WHERE ProjectNumber = ? ORDER BY TransactionId", intSelectedProjectNumber)
        For i As Integer = 0 To Math.Min(extras.Rows.Count, dgrid.Rows.Count) - 1
            Dim source As DataRow = extras.Rows(i)
            Dim id As Integer = CInt(source("TransactionId"))
            With dgrid.Rows(i)
                .Cells(GtiColWorkDone).Value = GtiNumber(source("WorkDoneValue")).ToString("0.00")
                .Cells(GtiColCertifiedDate).Value = GtiShowDate(source("CertifiedDate"))
                .Cells(GtiColRetentionPercent).Value = GtiNumber(source("RetentionPercent")).ToString("0.00")
                .Cells(GtiColOriginalId).Value = id
            End With
            gtiLoaded(id) = New KeyValuePair(Of Integer, Double)(CInt(GtiNumber(source("ClaimNumber"))), GtiNumber(source("ClaimAmount")))
        Next

        Dim project As DataTable = GtiTable("SELECT Other1Label, Other2Label, RetentionPercent FROM ProjectsMain WHERE ContractNumber = ?", intSelectedProjectNumber)
        If project.Rows.Count > 0 Then
            txtOther1Label.Text = GtiLabelOrDefault(project.Rows(0)("Other1Label"))
            txtOther2Label.Text = GtiLabelOrDefault(project.Rows(0)("Other2Label"))
            txtDefaultRetention.Text = GtiNumber(project.Rows(0)("RetentionPercent")).ToString("0.00")
        End If
        GtiShowVariationsInfo()
    End Sub

    Private Shared Function GtiLabelOrDefault(ByVal value As Object) As String
        Dim text As String = Trim(Convert.ToString(value))
        If text = "" Then Return "Other"
        Return text
    End Function

    Private Shared Function GtiShowDate(ByVal value As Object) As String
        If value Is Nothing OrElse IsDBNull(value) Then Return ""
        Dim d As Date = CDate(value)
        If d.Year <= 1900 Then Return ""
        Return d.ToString("dd-MM-yyyy")
    End Function

    Private Sub GtiShowVariationsInfo()
        If lblVariationsInfo Is Nothing Then Exit Sub
        If Not IsNumeric(lblProjectNo.Text) Then
            lblVariationsInfo.Text = ""
            Exit Sub
        End If
        Dim count As Integer = GtiVariationCount(CInt(lblProjectNo.Text))
        If count = 0 Then
            lblVariationsInfo.Text = "No variations registered. Click Variations to add one."
        Else
            lblVariationsInfo.Text = count & " variation(s) registered. Click Variations to see or change them."
        End If
    End Sub

    ' Called at the end of RecalculateAmountTotals.
    Private Sub GtiRecalcRetention()
        If Not gtiReady Then Exit Sub
        Dim total As Double = 0
        For Each row As DataGridViewRow In dgrid.Rows
            Dim held As Double = Math.Round(GtiNumber(row.Cells(2).Value) * GtiNumber(row.Cells(GtiColRetentionPercent).Value) / 100, 2)
            row.Cells(GtiColRetention).Value = held.ToString("0.00")
            total += held
        Next
        lblRetentionHeld.Text = total.ToString("#,##0.00")
    End Sub

    ' A new claim line gets the next claim number and the retention percent of the project.
    Private Sub GtiLineAdded(ByVal sender As Object, ByVal e As EventArgs)
        If dgrid.Rows.Count = 0 OrElse Not IsNumeric(lblProjectNo.Text) Then Exit Sub
        Dim row As DataGridViewRow = dgrid.Rows(dgrid.Rows.Count - 1)
        If Convert.ToString(row.Cells(1).Value) <> "" OrElse Convert.ToString(row.Cells(GtiColOriginalId).Value) <> "" Then Exit Sub
        Dim nextNumber As Integer = 1
        For Each other As DataGridViewRow In dgrid.Rows
            nextNumber = Math.Max(nextNumber, CInt(GtiNumber(other.Cells(1).Value)) + 1)
        Next
        row.Cells(1).Value = nextNumber
        row.Cells(GtiColWorkDone).Value = "0.00"
        row.Cells(GtiColRetentionPercent).Value = GtiNumber(txtDefaultRetention.Text).ToString("0.00")
        row.Cells(GtiColRetention).Value = "0.00"
    End Sub

    ' Checked before the claims are saved. Returns False when the user has to correct something first.
    Private Function GtiValidateBeforeSave() As Boolean
        dgrid.EndEdit()
        Dim warnings As New List(Of String)
        For i As Integer = 0 To dgrid.Rows.Count - 1
            Dim row As DataGridViewRow = dgrid.Rows(i)
            Dim label As String = "Line " & (i + 1) & ": "
            Dim certified As Date
            Dim certifiedText As String = Trim(Convert.ToString(row.Cells(GtiColCertifiedDate).Value))
            If certifiedText <> "" AndAlso Not GtiTryParseGridDate(certifiedText, certified) Then
                MessageBox.Show(label & "the certification date '" & certifiedText & "' is not valid." & vbCrLf _
                    & "Type it as dd-mm-yyyy, for example 27-11-2026.", "Project Claims", MessageBoxButtons.OK, MessageBoxIcon.Exclamation)
                dgrid.CurrentCell = row.Cells(GtiColCertifiedDate)
                Return False
            End If
            Dim percent As Double = GtiNumber(row.Cells(GtiColRetentionPercent).Value)
            If percent < 0 OrElse percent > 100 Then
                MessageBox.Show(label & "the retention percent must be between 0 and 100.", "Project Claims", MessageBoxButtons.OK, MessageBoxIcon.Exclamation)
                dgrid.CurrentCell = row.Cells(GtiColRetentionPercent)
                Return False
            End If
            ' A receipt cannot be dated before its invoice.
            Dim invoiceDate As Date
            If GtiTryParseGridDate(row.Cells(3).Value, invoiceDate) Then
                For Each receiptColumn As Integer In New Integer() {11, 13}
                    Dim receiptDate As Date
                    If GtiTryParseGridDate(row.Cells(receiptColumn).Value, receiptDate) AndAlso receiptDate < invoiceDate _
                            AndAlso GtiNumber(row.Cells(receiptColumn + 1).Value) <> 0 Then
                        warnings.Add(label & "receipt date " & receiptDate.ToString("dd-MM-yyyy") & " is before the invoice date " & invoiceDate.ToString("dd-MM-yyyy") & ".")
                    End If
                Next
            End If
        Next
        If warnings.Count > 0 Then
            Dim text As String = String.Join(vbCrLf, warnings.GetRange(0, Math.Min(warnings.Count, 8)).ToArray())
            If warnings.Count > 8 Then text &= vbCrLf & "... and " & (warnings.Count - 8) & " more."
            If MessageBox.Show(text & vbCrLf & vbCrLf & "Save anyway?", "Project Claims", MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) <> DialogResult.Yes Then Return False
        End If
        Return True
    End Function

    ' Called from SaveProjectData after the claim lines were written again.
    Private Sub GtiAfterSave()
        Dim projectNumber As Integer = CInt(lblProjectNo.Text)
        Dim saved As DataTable = GtiTable("SELECT TransactionId FROM ConstructionClaimsHistory WHERE ProjectNumber = ? ORDER BY TransactionId", projectNumber)
        Dim stillThere As New List(Of Integer)
        Dim newLoaded As New Dictionary(Of Integer, KeyValuePair(Of Integer, Double))

        For i As Integer = 0 To Math.Min(saved.Rows.Count, dgrid.Rows.Count) - 1
            Dim row As DataGridViewRow = dgrid.Rows(i)
            Dim newId As Integer = CInt(saved.Rows(i)("TransactionId"))
            Dim certified As Date
            Dim certifiedValue As Object = DBNull.Value
            Dim hasCertified As Boolean = GtiTryParseGridDate(row.Cells(GtiColCertifiedDate).Value, certified)
            If hasCertified Then certifiedValue = certified.ToString("yyyy-MM-dd")
            GtiExecute("UPDATE ConstructionClaimsHistory SET WorkDoneValue = ?, CertifiedDate = CONVERT(SMALLDATETIME, ?, 120), RetentionPercent = ? " _
                & "WHERE TransactionId = ?", GtiNumber(row.Cells(GtiColWorkDone).Value), certifiedValue,
                GtiNumber(row.Cells(GtiColRetentionPercent).Value), newId)

            Dim claimNumber As Integer = CInt(GtiNumber(row.Cells(1).Value))
            Dim amount As Double = GtiNumber(row.Cells(2).Value)
            Dim oldId As Integer = CInt(GtiNumber(row.Cells(GtiColOriginalId).Value))
            If oldId > 0 AndAlso gtiLoaded.ContainsKey(oldId) Then
                stillThere.Add(oldId)
                Dim oldAmount As Double = gtiLoaded(oldId).Value
                If Math.Abs(oldAmount - amount) >= 0.005 Then
                    Dim detail As String = "Claim amount changed from " & oldAmount.ToString("#,##0.00") & " to " & amount.ToString("#,##0.00")
                    If hasCertified Then detail &= " (certified " & certified.ToString("dd-MM-yyyy") & ")"
                    GtiLogClaim(projectNumber, claimNumber, detail)
                End If
            ElseIf amount <> 0 OrElse claimNumber <> 0 Then
                GtiLogClaim(projectNumber, claimNumber, "Claim line added: " & amount.ToString("#,##0.00"))
            End If
            row.Cells(GtiColOriginalId).Value = newId
            newLoaded(newId) = New KeyValuePair(Of Integer, Double)(claimNumber, amount)
        Next

        For Each pair As KeyValuePair(Of Integer, KeyValuePair(Of Integer, Double)) In gtiLoaded
            If Not stillThere.Contains(pair.Key) Then
                GtiLogClaim(projectNumber, pair.Value.Key, "Claim line removed (amount was " & pair.Value.Value.ToString("#,##0.00") & ")")
            End If
        Next
        gtiLoaded.Clear()
        For Each pair As KeyValuePair(Of Integer, KeyValuePair(Of Integer, Double)) In newLoaded
            gtiLoaded(pair.Key) = pair.Value
        Next

        GtiExecute("UPDATE ProjectsMain SET Other1Label = ?, Other2Label = ?, RetentionPercent = ? WHERE ContractNumber = ?",
            Trim(txtOther1Label.Text), Trim(txtOther2Label.Text), GtiNumber(txtDefaultRetention.Text), projectNumber)
    End Sub

    Private Sub btnGtiVariations_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnGtiVariations.Click
        If Not IsNumeric(lblProjectNo.Text) Then
            MessageBox.Show("Please open a project first.", "Project Variations", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Exit Sub
        End If
        Dim projectNumber As Integer = CInt(lblProjectNo.Text)
        Using frm As New frmGtiVariations(projectNumber, lblProject.Text)
            frm.ShowDialog(Me)
            If frm.Saved Then
                ' Only the variations total changes on this screen; unsaved claim lines stay as they are.
                txtVariationOrders.Text = GtiApprovedVariations(projectNumber).ToString("0.00")
                CalcuteRevisedValue()
            End If
        End Using
        GtiShowVariationsInfo()
    End Sub

    Private Sub btnGtiHistory_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnGtiHistory.Click
        If Not IsNumeric(lblProjectNo.Text) Then
            MessageBox.Show("Please open a project first.", "Claim History", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Exit Sub
        End If
        Dim table As DataTable = GtiTable("SELECT CONVERT(NVARCHAR(16), ChangedOn, 120) AS [Date and time], UserName AS [User], " _
            & "ClaimNumber AS [Claim no.], Detail AS [Change] FROM GtiClaimLog WHERE ProjectNumber = ? ORDER BY LogId DESC", CInt(lblProjectNo.Text))
        Using frm As New Form()
            frm.Text = "Claim History - project " & lblProjectNo.Text
            frm.StartPosition = FormStartPosition.CenterParent
            frm.ClientSize = New Size(760, 380)
            frm.MinimizeBox = False : frm.ShowInTaskbar = False
            frm.Font = New Font("Segoe UI", 9.0F)
            Dim grid As New DataGridView()
            grid.Dock = DockStyle.Fill
            grid.ReadOnly = True
            grid.AllowUserToAddRows = False : grid.AllowUserToDeleteRows = False
            grid.RowHeadersVisible = False
            grid.BackgroundColor = Color.White
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect
            grid.DataSource = table
            frm.Controls.Add(grid)
            AddHandler frm.Shown, Sub()
                                      If grid.Columns.Count = 4 Then
                                          grid.Columns(0).Width = 120 : grid.Columns(1).Width = 100 : grid.Columns(2).Width = 70
                                          grid.Columns(3).AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill
                                      End If
                                  End Sub
            If table.Rows.Count = 0 Then frm.Text &= " (no changes recorded yet)"
            frm.ShowDialog(Me)
        End Using
    End Sub

End Class
