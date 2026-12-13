Imports CommonLibrary.Commons

''' <summary>Small building blocks shared by the job operations screens.</summary>
Module GtiUi

    Public Const GtiAllItems As String = "--- ALL ---"

    ''' <summary>Gives a list grid the same look on every screen: read-only, one full row selected.</summary>
    Public Sub GtiStyleListGrid(ByVal grid As DataGridView)
        With grid
            .AllowUserToAddRows = False : .AllowUserToDeleteRows = False : .AllowUserToResizeRows = False
            .ReadOnly = True
            .RowHeadersVisible = False
            .SelectionMode = DataGridViewSelectionMode.FullRowSelect
            .MultiSelect = False
            .BackgroundColor = Color.White
            .AlternatingRowsDefaultCellStyle.BackColor = Color.WhiteSmoke
            .AutoGenerateColumns = True
        End With
    End Sub

    ''' <summary>The date of a picker, or nothing when its check box is switched off.</summary>
    Public Function GtiPickerDate(ByVal picker As DateTimePicker) As Date?
        If picker.ShowCheckBox Then
            ' An input window notes the tick of its date boxes when OK is clicked, because the box itself
            ' no longer answers reliably once the window is closed.
            Dim ticked As Boolean = If(TypeOf picker.Tag Is Boolean, CBool(picker.Tag), picker.Checked)
            If Not ticked Then Return Nothing
        End If
        Return picker.Value.Date
    End Function

    ''' <summary>Value of a named column of the selected grid row, or an empty text.</summary>
    Public Function GtiSelectedCell(ByVal grid As DataGridView, ByVal columnName As String) As String
        If grid.CurrentRow Is Nothing OrElse Not grid.Columns.Contains(columnName) Then Return ""
        Return Convert.ToString(grid.CurrentRow.Cells(columnName).Value)
    End Function

    ''' <summary>Selects the row again that was selected before a list was reloaded.</summary>
    Public Sub GtiReselect(ByVal grid As DataGridView, ByVal columnName As String, ByVal value As String)
        If value = "" OrElse Not grid.Columns.Contains(columnName) Then Exit Sub
        For Each row As DataGridViewRow In grid.Rows
            If Convert.ToString(row.Cells(columnName).Value) = value Then
                For Each cell As DataGridViewCell In row.Cells
                    If cell.Visible Then
                        grid.CurrentCell = cell
                        Exit Sub
                    End If
                Next
            End If
        Next
    End Sub

    ''' <summary>Shows a read-only list in its own window, with Print and Export.</summary>
    Public Sub GtiShowTable(ByVal owner As Form, ByVal title As String, ByVal table As DataTable, Optional ByVal name As String = "frmGtiList")
        Using window As New Form()
            window.Name = name
            window.Text = title
            window.Font = New Font("Segoe UI", 9.0F)
            window.StartPosition = FormStartPosition.CenterParent
            window.ClientSize = New Size(980, 480)
            window.MinimizeBox = False
            window.ShowInTaskbar = False
            window.ShowIcon = False
            Dim grid As New DataGridView()
            grid.Name = "gridList"
            GtiStyleListGrid(grid)
            grid.Dock = DockStyle.Fill
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells
            Dim bottom As New Panel() With {.Dock = DockStyle.Bottom, .Height = 44}
            Dim btnPrint As New Button() With {.Text = "Print"}
            btnPrint.SetBounds(10, 8, 90, 28)
            Dim btnExport As New Button() With {.Text = "Export to Excel"}
            btnExport.SetBounds(106, 8, 120, 28)
            Dim btnClose As New Button() With {.Text = "Close", .Anchor = AnchorStyles.Top Or AnchorStyles.Right}
            btnClose.SetBounds(window.ClientSize.Width - 100, 8, 90, 28)
            Dim count As New Label() With {.AutoSize = True, .ForeColor = Color.DimGray, .Text = table.Rows.Count & " line(s)."}
            count.Location = New Point(240, 14)
            bottom.Controls.AddRange(New Control() {btnPrint, btnExport, btnClose, count})
            window.Controls.Add(grid)
            window.Controls.Add(bottom)
            window.CancelButton = btnClose
            AddHandler btnClose.Click, Sub() window.Close()
            AddHandler btnExport.Click, Sub() GtiExportGrid(window, grid, title)
            AddHandler btnPrint.Click, Sub()
                                           If grid.Rows.Count = 0 Then Exit Sub
                                           Try
                                               DataGridViewPrinter.StartPrint(grid, True, True, title.ToUpper(), "")
                                           Catch ex As Exception
                                               MessageBox.Show("The list could not be printed." & vbCrLf & vbCrLf & ex.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Error)
                                           End Try
                                       End Sub
            grid.DataSource = table
            window.ShowDialog(owner)
        End Using
    End Sub

    ''' <summary>
    ''' Shows lines with a tick box in front and returns the lines the user ticked (nothing when cancelled).
    ''' Columns whose name starts with an underscore are not shown.
    ''' </summary>
    Public Function GtiPickRows(ByVal owner As Form, ByVal title As String, ByVal note As String, ByVal table As DataTable,
                                Optional ByVal tickAll As Boolean = True, Optional ByVal name As String = "frmGtiPick") As List(Of DataRow)
        Using window As New Form()
            window.Name = name
            window.Text = title
            window.Font = New Font("Segoe UI", 9.0F)
            window.StartPosition = FormStartPosition.CenterParent
            window.ClientSize = New Size(760, 440)
            window.MinimizeBox = False
            window.ShowInTaskbar = False
            window.ShowIcon = False
            Dim top As New Label() With {.Dock = DockStyle.Top, .Height = 34, .Text = note, .Padding = New Padding(8, 8, 8, 0), .ForeColor = Color.DimGray}
            Dim grid As New DataGridView()
            grid.Name = "gridPick"
            GtiStyleListGrid(grid)
            grid.ReadOnly = False
            grid.AutoGenerateColumns = False
            grid.Dock = DockStyle.Fill
            Dim tick As New DataGridViewCheckBoxColumn() With {.Name = "Tick", .HeaderText = "", .Width = 34}
            grid.Columns.Add(tick)
            For Each column As DataColumn In table.Columns
                If column.ColumnName.StartsWith("_") Then Continue For
                Dim textColumn As New DataGridViewTextBoxColumn() With {.Name = column.ColumnName, .HeaderText = column.ColumnName, .ReadOnly = True}
                textColumn.AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCells
                If column.DataType Is GetType(Double) OrElse column.DataType Is GetType(Decimal) Then
                    textColumn.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight
                    textColumn.DefaultCellStyle.Format = "#,##0.##"
                End If
                grid.Columns.Add(textColumn)
            Next
            For Each row As DataRow In table.Rows
                Dim index As Integer = grid.Rows.Add()
                grid.Rows(index).Cells(0).Value = tickAll
                For Each column As DataColumn In table.Columns
                    If Not column.ColumnName.StartsWith("_") Then grid.Rows(index).Cells(column.ColumnName).Value = row(column)
                Next
                grid.Rows(index).Tag = row
            Next
            Dim bottom As New Panel() With {.Dock = DockStyle.Bottom, .Height = 44}
            Dim btnAll As New Button() With {.Text = "Tick all"}
            btnAll.SetBounds(10, 8, 80, 28)
            Dim btnNone As New Button() With {.Text = "Tick none"}
            btnNone.SetBounds(96, 8, 80, 28)
            Dim btnOk As New Button() With {.Text = "OK", .Name = "btnOk", .Anchor = AnchorStyles.Top Or AnchorStyles.Right}
            btnOk.SetBounds(window.ClientSize.Width - 196, 8, 90, 28)
            Dim btnCancel As New Button() With {.Text = "Cancel", .Anchor = AnchorStyles.Top Or AnchorStyles.Right}
            btnCancel.SetBounds(window.ClientSize.Width - 100, 8, 90, 28)
            bottom.Controls.AddRange(New Control() {btnAll, btnNone, btnOk, btnCancel})
            window.Controls.Add(grid)
            window.Controls.Add(top)
            window.Controls.Add(bottom)
            window.CancelButton = btnCancel
            Dim setAll As Action(Of Boolean) = Sub(value As Boolean)
                                                   grid.EndEdit()
                                                   For Each row As DataGridViewRow In grid.Rows
                                                       row.Cells(0).Value = value
                                                   Next
                                               End Sub
            AddHandler btnAll.Click, Sub() setAll(True)
            AddHandler btnNone.Click, Sub() setAll(False)
            AddHandler btnCancel.Click, Sub() window.Close()
            AddHandler btnOk.Click, Sub()
                                        grid.EndEdit()
                                        window.DialogResult = DialogResult.OK
                                        window.Close()
                                    End Sub
            If window.ShowDialog(owner) <> DialogResult.OK Then Return Nothing
            Dim picked As New List(Of DataRow)
            For Each row As DataGridViewRow In grid.Rows
                If Convert.ToBoolean(row.Cells(0).Value) Then picked.Add(DirectCast(row.Tag, DataRow))
            Next
            Return picked
        End Using
    End Function

End Module

''' <summary>
''' A small input window that is built line by line: caption on the left, field on the right, OK and Cancel below.
''' </summary>
Public Class GtiInputDialog
    Inherits Form

    Private nextTop As Integer = 14
    Private Const CaptionLeft As Integer = 14
    Private Const FieldLeft As Integer = 170
    Private Const FieldWidth As Integer = 340
    Private WithEvents btnOk As New Button()
    Private WithEvents btnCancel As New Button()

    ''' <summary>Returns the message to show when something is missing or wrong, or an empty text when all is well.</summary>
    Public Check As Func(Of String)
    ''' <summary>Optional last step (for example a warning the user can accept). False keeps the window open.</summary>
    Public Confirm As Func(Of Boolean)

    Public Sub New(ByVal title As String, ByVal name As String)
        Me.Name = name
        Me.Text = title
        Me.Font = New Font("Segoe UI", 9.0F)
        Me.BackColor = Color.White
        Me.StartPosition = FormStartPosition.CenterParent
        Me.FormBorderStyle = FormBorderStyle.FixedDialog
        Me.MaximizeBox = False
        Me.MinimizeBox = False
        Me.ShowInTaskbar = False
        Me.ShowIcon = False
        btnOk.Name = "btnOk"
        btnOk.Text = "OK"
        btnCancel.Name = "btnCancel"
        btnCancel.Text = "Cancel"
        Me.AcceptButton = btnOk
        Me.CancelButton = btnCancel
    End Sub

    Public WriteOnly Property OkText As String
        Set(ByVal value As String)
            btnOk.Text = value
        End Set
    End Property

    Private Sub AddCaption(ByVal caption As String)
        Dim label As New Label() With {.Text = caption, .AutoSize = True}
        label.Location = New Point(CaptionLeft, nextTop + 4)
        Me.Controls.Add(label)
    End Sub

    Public Function AddText(ByVal caption As String, ByVal name As String, Optional ByVal value As String = "",
                            Optional ByVal maxLength As Integer = 0, Optional ByVal lines As Integer = 1, Optional ByVal width As Integer = FieldWidth) As TextBox
        AddCaption(caption)
        Dim box As New TextBox()
        box.Name = name
        box.Text = value
        If maxLength > 0 Then box.MaxLength = maxLength
        If lines > 1 Then
            box.Multiline = True
            box.ScrollBars = ScrollBars.Vertical
            box.AcceptsReturn = True
        End If
        box.SetBounds(FieldLeft, nextTop, width, If(lines > 1, 18 * lines + 8, 23))
        Me.Controls.Add(box)
        nextTop += box.Height + 9
        Return box
    End Function

    Public Function AddCombo(ByVal caption As String, ByVal name As String, ByVal items As IEnumerable(Of String),
                             Optional ByVal value As String = "", Optional ByVal editable As Boolean = False) As ComboBox
        AddCaption(caption)
        Dim combo As New ComboBox()
        combo.Name = name
        combo.DropDownStyle = If(editable, ComboBoxStyle.DropDown, ComboBoxStyle.DropDownList)
        combo.SetBounds(FieldLeft, nextTop, FieldWidth, 23)
        For Each item As String In items
            combo.Items.Add(item)
        Next
        If editable Then
            combo.AutoCompleteMode = AutoCompleteMode.SuggestAppend
            combo.AutoCompleteSource = AutoCompleteSource.ListItems
            combo.Text = value
        Else
            Dim index As Integer = combo.FindStringExact(value)
            If index < 0 AndAlso value <> "" Then index = combo.Items.Add(value)
            If index < 0 AndAlso combo.Items.Count > 0 Then index = 0
            combo.SelectedIndex = index
        End If
        Me.Controls.Add(combo)
        nextTop += 32
        Return combo
    End Function

    Public Function AddDate(ByVal caption As String, ByVal name As String, ByVal value As Date?, Optional ByVal canBeEmpty As Boolean = False) As DateTimePicker
        AddCaption(caption)
        Dim picker As New DateTimePicker()
        picker.Name = name
        picker.Format = DateTimePickerFormat.Custom
        picker.CustomFormat = "dd-MM-yyyy"
        picker.SetBounds(FieldLeft, nextTop, 130, 23)
        picker.ShowCheckBox = canBeEmpty
        picker.Value = If(value.HasValue, value.Value.Date, Date.Today)
        If canBeEmpty Then picker.Checked = value.HasValue
        Me.Controls.Add(picker)
        nextTop += 32
        Return picker
    End Function

    ''' <summary>A line of explanation over the full width.</summary>
    Public Function AddNote(ByVal text As String, Optional ByVal lines As Integer = 1) As Label
        Dim label As New Label() With {.Text = text, .ForeColor = Color.DimGray}
        label.SetBounds(CaptionLeft, nextTop, FieldLeft + FieldWidth - CaptionLeft, 17 * lines + 2)
        Me.Controls.Add(label)
        nextTop += label.Height + 8
        Return label
    End Function

    Protected Overrides Sub OnLoad(ByVal e As EventArgs)
        Dim width As Integer = FieldLeft + FieldWidth + 16
        btnOk.SetBounds(width - 16 - 90 - 96, nextTop + 8, 90, 28)
        btnCancel.SetBounds(width - 16 - 90, nextTop + 8, 90, 28)
        Me.Controls.Add(btnOk)
        Me.Controls.Add(btnCancel)
        Me.ClientSize = New Size(width, nextTop + 50)
        MyBase.OnLoad(e)
    End Sub

    Private Sub btnOk_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnOk.Click
        For Each control As Control In Me.Controls
            Dim picker As DateTimePicker = TryCast(control, DateTimePicker)
            If picker IsNot Nothing AndAlso picker.ShowCheckBox Then picker.Tag = picker.Checked
        Next
        If Check IsNot Nothing Then
            Dim message As String = Check()
            If Not String.IsNullOrEmpty(message) Then
                MessageBox.Show(message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Exclamation)
                Exit Sub
            End If
        End If
        If Confirm IsNot Nothing AndAlso Not Confirm() Then Exit Sub
        Me.DialogResult = DialogResult.OK
        Me.Close()
    End Sub

    Private Sub btnCancel_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnCancel.Click
        Me.DialogResult = DialogResult.Cancel
        Me.Close()
    End Sub

End Class
