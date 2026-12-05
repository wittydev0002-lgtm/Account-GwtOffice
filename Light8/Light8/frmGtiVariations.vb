Imports CommonLibrary.Commons

''' <summary>
''' Variations register of one project: what was quoted, what was finally approved, the status,
''' and the instruction (site instruction, engineer's instruction, client order) each variation came from.
''' Only the approved amount of an approved variation adds to the contract value.
''' </summary>
Public Class frmGtiVariations
    Inherits Form

    Private ReadOnly projectNumber As Integer
    Private ReadOnly projectName As String

    Private WithEvents grid As New DataGridView()
    Private WithEvents btnAdd As New Button()
    Private WithEvents btnRemove As New Button()
    Private WithEvents btnSave As New Button()
    Private WithEvents btnClose As New Button()
    Private lblProject As New Label()
    Private lblInfo As New Label()
    Private lblTotals As New Label()

    Private ReadOnly removedIds As New List(Of Integer)
    Private loading As Boolean = False
    Private dirty As Boolean = False
    Private broughtForward As Boolean = False

    ''' <summary>True when the register was saved, so the caller reloads the project figures.</summary>
    Public Property Saved As Boolean = False

    Private Const ColId As String = "colId"
    Private Const ColNumber As String = "colNumber"
    Private Const ColDate As String = "colDate"
    Private Const ColDescription As String = "colDescription"
    Private Const ColQuoted As String = "colQuoted"
    Private Const ColApproved As String = "colApproved"
    Private Const ColStatus As String = "colStatus"
    Private Const ColInstructionType As String = "colInstructionType"
    Private Const ColInstructionNumber As String = "colInstructionNumber"
    Private Const ColInstructionDate As String = "colInstructionDate"

    Public Sub New(ByVal number As Integer, ByVal name As String)
        projectNumber = number
        projectName = name & ""

        Me.Name = "frmGtiVariations"
        Me.Text = "Project Variations"
        Me.StartPosition = FormStartPosition.CenterParent
        Me.FormBorderStyle = FormBorderStyle.FixedDialog
        Me.MaximizeBox = False : Me.MinimizeBox = False
        Me.ShowInTaskbar = False
        Me.Font = New Font("Segoe UI", 9.0F)
        Me.ClientSize = New Size(1040, 470)
        Me.BackColor = Color.White

        lblProject.SetBounds(12, 10, 1016, 24)
        lblProject.Font = New Font(Me.Font.FontFamily, 11.0F, FontStyle.Bold)
        lblProject.UseMnemonic = False
        lblProject.Text = "Project " & projectNumber & "   " & projectName
        Me.Controls.Add(lblProject)

        lblInfo.SetBounds(12, 36, 1016, 20)
        lblInfo.ForeColor = Color.DimGray
        lblInfo.Text = "Only variations with status Approved add to the contract value, at their approved amount. Dates are typed as dd-mm-yyyy."
        Me.Controls.Add(lblInfo)

        btnAdd.SetBounds(12, 62, 120, 28) : btnAdd.Text = "Add variation"
        btnRemove.SetBounds(138, 62, 120, 28) : btnRemove.Text = "Remove line"
        Me.Controls.Add(btnAdd) : Me.Controls.Add(btnRemove)

        With grid
            .SetBounds(12, 98, 1016, 290)
            .AllowUserToAddRows = False : .AllowUserToDeleteRows = False : .AllowUserToResizeRows = False
            .RowHeadersVisible = False
            .SelectionMode = DataGridViewSelectionMode.CellSelect
            .MultiSelect = False
            .BackgroundColor = Color.White
            .AlternatingRowsDefaultCellStyle.BackColor = Color.WhiteSmoke
            .AutoGenerateColumns = False
            .EditMode = DataGridViewEditMode.EditOnEnter
        End With
        AddTextColumn(ColId, "Id", 10, False).Visible = False
        Dim numberColumn As DataGridViewColumn = AddTextColumn(ColNumber, "No.", 45, False)
        numberColumn.ReadOnly = True
        numberColumn.DefaultCellStyle.BackColor = Color.Gainsboro
        AddTextColumn(ColDate, "Date", 85, False)
        AddTextColumn(ColDescription, "Description", 100, False).AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill
        AddTextColumn(ColQuoted, "Quoted (excl. VAT)", 120, True)
        AddTextColumn(ColApproved, "Approved (excl. VAT)", 125, True)
        AddComboColumn(ColStatus, "Status", 90, New String() {GtiVariationPending, GtiVariationApproved, GtiVariationRejected})
        AddComboColumn(ColInstructionType, "Instruction type", 150,
            New String() {"", "Site instruction", "Engineer's instruction", "Client order", "Other"})
        AddTextColumn(ColInstructionNumber, "Instruction no.", 100, False)
        AddTextColumn(ColInstructionDate, "Instruction date", 100, False)
        Me.Controls.Add(grid)

        lblTotals.SetBounds(12, 394, 1016, 22)
        lblTotals.Font = New Font(Me.Font, FontStyle.Bold)
        Me.Controls.Add(lblTotals)

        btnSave.SetBounds(842, 430, 90, 28) : btnSave.Text = "Save"
        btnClose.SetBounds(938, 430, 90, 28) : btnClose.Text = "Close"
        Me.Controls.Add(btnSave) : Me.Controls.Add(btnClose)
        Me.CancelButton = btnClose
    End Sub

    Private Function AddTextColumn(ByVal name As String, ByVal header As String, ByVal width As Integer, ByVal isAmount As Boolean) As DataGridViewColumn
        Dim col As New DataGridViewTextBoxColumn()
        col.Name = name : col.HeaderText = header : col.Width = width
        col.SortMode = DataGridViewColumnSortMode.NotSortable
        If isAmount Then col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight
        grid.Columns.Add(col)
        Return col
    End Function

    Private Sub AddComboColumn(ByVal name As String, ByVal header As String, ByVal width As Integer, ByVal items As String())
        Dim col As New DataGridViewComboBoxColumn()
        col.Name = name : col.HeaderText = header : col.Width = width
        col.SortMode = DataGridViewColumnSortMode.NotSortable
        col.FlatStyle = FlatStyle.Flat
        col.Items.AddRange(items)
        grid.Columns.Add(col)
    End Sub

    Private Sub frmGtiVariations_Load(ByVal sender As Object, ByVal e As EventArgs) Handles MyBase.Load
        LoadVariations()
    End Sub

    Private Shared Function ShowDate(ByVal value As Object) As String
        If value Is Nothing OrElse IsDBNull(value) Then Return ""
        Dim d As Date = CDate(value)
        If d.Year <= 1900 Then Return ""
        Return d.ToString("dd-MM-yyyy")
    End Function

    Private Sub LoadVariations()
        loading = True
        Try
            grid.Rows.Clear()
            removedIds.Clear()
            Dim table As DataTable = GtiTable("SELECT VariationId, VariationNumber, VariationDate, Description, QuotedAmount, ApprovedAmount, " _
                & "Status, InstructionType, InstructionNumber, InstructionDate FROM GtiProjectVariations " _
                & "WHERE ProjectNumber = ? ORDER BY VariationNumber, VariationId", projectNumber)
            For Each row As DataRow In table.Rows
                Dim status As String = Convert.ToString(row("Status"))
                If status <> GtiVariationApproved AndAlso status <> GtiVariationRejected Then status = GtiVariationPending
                Dim instructionType As String = Convert.ToString(row("InstructionType"))
                Dim typeColumn As DataGridViewComboBoxColumn = DirectCast(grid.Columns(ColInstructionType), DataGridViewComboBoxColumn)
                If Not typeColumn.Items.Contains(instructionType) Then typeColumn.Items.Add(instructionType)
                grid.Rows.Add(row("VariationId"), row("VariationNumber"), ShowDate(row("VariationDate")), Convert.ToString(row("Description")),
                    GtiNumber(row("QuotedAmount")).ToString("0.00"), GtiNumber(row("ApprovedAmount")).ToString("0.00"), status,
                    instructionType, Convert.ToString(row("InstructionNumber")), ShowDate(row("InstructionDate")))
            Next

            ' A project that had a variations total typed in before this register existed:
            ' that total is carried as one approved line, so the contract value does not change.
            broughtForward = False
            If table.Rows.Count = 0 Then
                Dim existing As Double = GtiNumber(GtiScalar("SELECT VariationOrders FROM ProjectsMain WHERE ContractNumber = ?", projectNumber))
                If Math.Abs(existing) >= 0.005 Then
                    grid.Rows.Add(0, 1, "", "Variations brought forward", existing.ToString("0.00"), existing.ToString("0.00"),
                        GtiVariationApproved, "", "", "")
                    broughtForward = True
                End If
            End If
            dirty = broughtForward
        Catch ex As Exception
            MessageBox.Show("The variations of this project could not be loaded." & vbCrLf & vbCrLf & ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
            loading = False
        End Try
        ShowTotals()
    End Sub

    Private Function CellText(ByVal row As DataGridViewRow, ByVal column As String) As String
        Return Trim(Convert.ToString(row.Cells(column).Value))
    End Function

    Private Sub ShowTotals()
        Dim quoted As Double = 0, approved As Double = 0, pending As Double = 0
        For Each row As DataGridViewRow In grid.Rows
            quoted += GtiNumber(row.Cells(ColQuoted).Value)
            Select Case CellText(row, ColStatus)
                Case GtiVariationApproved : approved += GtiNumber(row.Cells(ColApproved).Value)
                Case GtiVariationPending : pending += GtiNumber(row.Cells(ColQuoted).Value)
            End Select
        Next
        lblTotals.Text = "Quoted: " & quoted.ToString("N2") & "      Pending: " & pending.ToString("N2") _
            & "      Approved (added to the contract value): " & approved.ToString("N2")
    End Sub

    Private Sub btnAdd_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnAdd.Click
        Dim nextNumber As Integer = 1
        For Each row As DataGridViewRow In grid.Rows
            nextNumber = Math.Max(nextNumber, CInt(GtiNumber(row.Cells(ColNumber).Value)) + 1)
        Next
        Dim index As Integer = grid.Rows.Add(0, nextNumber, Date.Today.ToString("dd-MM-yyyy"), "", "0.00", "0.00", GtiVariationPending, "", "", "")
        grid.CurrentCell = grid.Rows(index).Cells(ColDescription)
        dirty = True
        grid.Focus()
    End Sub

    Private Sub btnRemove_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnRemove.Click
        If grid.CurrentRow Is Nothing Then Exit Sub
        Dim row As DataGridViewRow = grid.CurrentRow
        If MessageBox.Show("Remove variation " & CellText(row, ColNumber) & " from this project?", Me.Text,
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) <> DialogResult.Yes Then Exit Sub
        Dim id As Integer = CInt(GtiNumber(row.Cells(ColId).Value))
        If id > 0 Then removedIds.Add(id)
        grid.Rows.Remove(row)
        dirty = True
        ShowTotals()
    End Sub

    Private Sub grid_CellEndEdit(ByVal sender As Object, ByVal e As DataGridViewCellEventArgs) Handles grid.CellEndEdit
        If loading OrElse e.RowIndex < 0 Then Exit Sub
        dirty = True
        Dim row As DataGridViewRow = grid.Rows(e.RowIndex)
        Dim name As String = grid.Columns(e.ColumnIndex).Name
        If name = ColQuoted OrElse name = ColApproved Then
            row.Cells(e.ColumnIndex).Value = GtiNumber(row.Cells(e.ColumnIndex).Value).ToString("0.00")
        End If
        ShowTotals()
    End Sub

    Private Sub grid_CellValueChanged(ByVal sender As Object, ByVal e As DataGridViewCellEventArgs) Handles grid.CellValueChanged
        If loading OrElse e.RowIndex < 0 Then Exit Sub
        If grid.Columns(e.ColumnIndex).Name <> ColStatus Then Exit Sub
        ' When a variation is approved the approved amount starts as the quoted amount; it stays editable.
        Dim row As DataGridViewRow = grid.Rows(e.RowIndex)
        If CellText(row, ColStatus) = GtiVariationApproved AndAlso GtiNumber(row.Cells(ColApproved).Value) = 0 Then
            row.Cells(ColApproved).Value = GtiNumber(row.Cells(ColQuoted).Value).ToString("0.00")
        End If
        dirty = True
        ShowTotals()
    End Sub

    Private Sub grid_CurrentCellDirtyStateChanged(ByVal sender As Object, ByVal e As EventArgs) Handles grid.CurrentCellDirtyStateChanged
        ' A choice in a drop-down list takes effect at once, not only when the cell is left.
        If grid.IsCurrentCellDirty AndAlso TypeOf grid.CurrentCell Is DataGridViewComboBoxCell Then
            grid.CommitEdit(DataGridViewDataErrorContexts.Commit)
        End If
    End Sub

    Private Sub grid_DataError(ByVal sender As Object, ByVal e As DataGridViewDataErrorEventArgs) Handles grid.DataError
        e.ThrowException = False
    End Sub

    Private Function Validated(ByRef message As String) As Boolean
        For Each row As DataGridViewRow In grid.Rows
            Dim label As String = "Variation " & CellText(row, ColNumber) & ": "
            If CellText(row, ColDescription) = "" Then
                message = label & "please type a description."
                grid.CurrentCell = row.Cells(ColDescription)
                Return False
            End If
            Dim d As Date
            If CellText(row, ColDate) <> "" AndAlso Not GtiTryParseGridDate(row.Cells(ColDate).Value, d) Then
                message = label & "the date is not valid. Type it as dd-mm-yyyy, for example 27-11-2026."
                grid.CurrentCell = row.Cells(ColDate)
                Return False
            End If
            If CellText(row, ColInstructionDate) <> "" AndAlso Not GtiTryParseGridDate(row.Cells(ColInstructionDate).Value, d) Then
                message = label & "the instruction date is not valid. Type it as dd-mm-yyyy, for example 27-11-2026."
                grid.CurrentCell = row.Cells(ColInstructionDate)
                Return False
            End If
            For Each column As String In New String() {ColQuoted, ColApproved}
                Dim text As String = CellText(row, column)
                Dim amount As Double
                If text <> "" AndAlso Not Double.TryParse(text, amount) Then
                    message = label & "'" & text & "' is not an amount."
                    grid.CurrentCell = row.Cells(column)
                    Return False
                End If
            Next
        Next
        Return True
    End Function

    Private Shared Function DateOrNull(ByVal value As Object) As Object
        Dim d As Date
        If GtiTryParseGridDate(value, d) Then Return d.ToString("yyyy-MM-dd")
        Return DBNull.Value
    End Function

    Private Function SaveVariations() As Boolean
        grid.EndEdit()
        Dim message As String = Nothing
        If Not Validated(message) Then
            MessageBox.Show(message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Exclamation)
            Return False
        End If

        Dim before As Double = GtiNumber(GtiScalar("SELECT VariationOrders FROM ProjectsMain WHERE ContractNumber = ?", projectNumber))
        Dim transaction As OleDb.OleDbTransaction = cnn.BeginTransaction()
        Try
            For Each id As Integer In removedIds
                Run(transaction, "DELETE FROM GtiProjectVariations WHERE VariationId = ? AND ProjectNumber = ?", id, projectNumber)
            Next
            For Each row As DataGridViewRow In grid.Rows
                Dim id As Integer = CInt(GtiNumber(row.Cells(ColId).Value))
                Dim values As Object() = {
                    CInt(GtiNumber(row.Cells(ColNumber).Value)), DateOrNull(row.Cells(ColDate).Value), CellText(row, ColDescription),
                    GtiNumber(row.Cells(ColQuoted).Value), GtiNumber(row.Cells(ColApproved).Value), CellText(row, ColStatus),
                    CellText(row, ColInstructionType), CellText(row, ColInstructionNumber), DateOrNull(row.Cells(ColInstructionDate).Value),
                    strUserName & ""}
                If id > 0 Then
                    Dim args As New List(Of Object)(values)
                    args.Add(id) : args.Add(projectNumber)
                    Run(transaction, "UPDATE GtiProjectVariations SET VariationNumber = ?, VariationDate = CONVERT(SMALLDATETIME, ?, 120), " _
                        & "Description = ?, QuotedAmount = ?, ApprovedAmount = ?, Status = ?, InstructionType = ?, InstructionNumber = ?, " _
                        & "InstructionDate = CONVERT(SMALLDATETIME, ?, 120), UserName = ?, SavedOn = GETDATE() " _
                        & "WHERE VariationId = ? AND ProjectNumber = ?", args.ToArray())
                Else
                    Dim args As New List(Of Object)
                    args.Add(projectNumber) : args.AddRange(values)
                    Run(transaction, "INSERT INTO GtiProjectVariations (ProjectNumber, VariationNumber, VariationDate, Description, QuotedAmount, " _
                        & "ApprovedAmount, Status, InstructionType, InstructionNumber, InstructionDate, UserName) VALUES " _
                        & "(?, ?, CONVERT(SMALLDATETIME, ?, 120), ?, ?, ?, ?, ?, ?, CONVERT(SMALLDATETIME, ?, 120), ?)", args.ToArray())
                End If
            Next
            transaction.Commit()
        Catch ex As Exception
            Try
                transaction.Rollback()
            Catch
            End Try
            MessageBox.Show("The variations could not be saved. Nothing was changed." & vbCrLf & vbCrLf & ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
            Return False
        End Try

        Try
            GtiApplyVariationsToProject(projectNumber)
            Dim after As Double = GtiApprovedVariations(projectNumber)
            GtiLogActivity("GtiProjectVariations", "Variations saved for project " & projectNumber & ": approved total " _
                & before.ToString("0.00") & " > " & after.ToString("0.00"))
        Catch ex As Exception
            MessageBox.Show("The variations were saved, but the project totals could not be updated." & vbCrLf & vbCrLf & ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Warning)
        End Try

        Saved = True
        LoadVariations()
        Return True
    End Function

    Private Shared Sub Run(ByVal transaction As OleDb.OleDbTransaction, ByVal sql As String, ByVal ParamArray args As Object())
        Using cmd As New OleDb.OleDbCommand(sql, cnn, transaction)
            For Each arg As Object In args
                cmd.Parameters.AddWithValue("?", If(arg, DBNull.Value))
            Next
            cmd.ExecuteNonQuery()
        End Using
    End Sub

    Private Sub btnSave_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnSave.Click
        If SaveVariations() Then
            MessageBox.Show("The variations have been saved.", Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Information)
        End If
    End Sub

    Private Sub btnClose_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnClose.Click
        Me.Close()
    End Sub

    Private Sub frmGtiVariations_FormClosing(ByVal sender As Object, ByVal e As FormClosingEventArgs) Handles MyBase.FormClosing
        grid.EndEdit()
        ' The brought-forward line alone is not a change the user made.
        If Not dirty OrElse (broughtForward AndAlso grid.Rows.Count = 1 AndAlso removedIds.Count = 0 AndAlso Not userEdited) Then Exit Sub
        Select Case MessageBox.Show("Save the changes to the variations?", Me.Text, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question)
            Case DialogResult.Yes
                If Not SaveVariations() Then e.Cancel = True
            Case DialogResult.Cancel
                e.Cancel = True
        End Select
    End Sub

    Private userEdited As Boolean = False

    Private Sub grid_CellBeginEdit(ByVal sender As Object, ByVal e As DataGridViewCellCancelEventArgs) Handles grid.CellBeginEdit
        userEdited = True
    End Sub

End Class
