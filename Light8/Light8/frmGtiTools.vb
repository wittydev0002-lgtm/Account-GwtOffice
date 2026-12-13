Imports System.Data.OleDb
Imports CommonLibrary.Commons

''' <summary>
''' Tool register: every tool with where it is now. A tool is given out to an employee, a job sheet or a project,
''' and comes back with a return date and condition. The history of each tool is kept.
''' </summary>
Public Class frmGtiTools
    Inherits Form

    Private WithEvents grid As New DataGridView()
    Private WithEvents cboShow As New ComboBox()
    Private WithEvents txtSearch As New TextBox()
    Private WithEvents btnNew As New Button()
    Private WithEvents btnEdit As New Button()
    Private WithEvents btnAllocate As New Button()
    Private WithEvents btnReturn As New Button()
    Private WithEvents btnHistory As New Button()
    Private WithEvents btnExport As New Button()
    Private WithEvents btnRefresh As New Button()
    Private lblCount As New Label()
    Private pnlTop As New Panel()
    Private data As DataTable
    Private loading As Boolean = False

    Private Const ShowAvailable As String = "Available"
    Private Const ShowAllocated As String = "Allocated (out)"
    Private Const ShowRetired As String = "Retired"
    Public Const StatusActive As String = "Active"
    Public Const StatusRetired As String = "Retired"

    Public Shared ReadOnly Conditions As String() = {"Good", "Fair", "Needs repair", "Damaged", "Lost"}

    Public Sub New()
        Me.Name = "frmGtiTools"
        Me.Text = "Tool Register"
        Me.Font = New Font("Segoe UI", 9.0F)
        Me.BackColor = Color.White
        Me.ClientSize = New Size(1100, 600)
        Me.StartPosition = FormStartPosition.CenterParent

        pnlTop.Dock = DockStyle.Top
        pnlTop.Height = 74
        pnlTop.BackColor = Color.FromArgb(247, 247, 247)

        AddCaption("Show", 12, 12)
        cboShow.Name = "cboShow"
        cboShow.SetBounds(60, 8, 170, 23) : cboShow.DropDownStyle = ComboBoxStyle.DropDownList
        cboShow.Items.AddRange(New Object() {GtiAllItems, ShowAvailable, ShowAllocated, ShowRetired})
        pnlTop.Controls.Add(cboShow)
        AddCaption("Search", 246, 12)
        txtSearch.Name = "txtSearch"
        txtSearch.SetBounds(296, 8, 240, 23)
        pnlTop.Controls.Add(txtSearch)

        btnNew.SetBounds(12, 40, 90, 28) : btnNew.Text = "New tool"
        btnEdit.SetBounds(108, 40, 80, 28) : btnEdit.Text = "Edit"
        btnAllocate.SetBounds(194, 40, 90, 28) : btnAllocate.Text = "Allocate"
        btnReturn.SetBounds(290, 40, 90, 28) : btnReturn.Text = "Return"
        btnHistory.SetBounds(386, 40, 90, 28) : btnHistory.Text = "History"
        btnExport.SetBounds(482, 40, 120, 28) : btnExport.Text = "Export to Excel"
        btnRefresh.SetBounds(608, 40, 80, 28) : btnRefresh.Text = "Refresh"
        pnlTop.Controls.AddRange(New Control() {btnNew, btnEdit, btnAllocate, btnReturn, btnHistory, btnExport, btnRefresh})
        lblCount.SetBounds(702, 46, 390, 20)
        lblCount.ForeColor = Color.DimGray
        pnlTop.Controls.Add(lblCount)

        grid.Name = "gridTools"
        GtiStyleListGrid(grid)
        grid.Dock = DockStyle.Fill
        Me.Controls.Add(grid)
        Me.Controls.Add(pnlTop)
    End Sub

    Private Sub AddCaption(ByVal text As String, ByVal x As Integer, ByVal y As Integer)
        Dim label As New Label() With {.Text = text, .AutoSize = True}
        label.Location = New Point(x, y)
        pnlTop.Controls.Add(label)
    End Sub

    Private Sub frmGtiTools_Load(ByVal sender As Object, ByVal e As EventArgs) Handles MyBase.Load
        loading = True
        cboShow.SelectedIndex = 0
        loading = False
        LoadData()
    End Sub

#Region "List"

    Private Sub LoadData()
        Try
            Cursor = Cursors.WaitCursor
            Dim keep As String = GtiSelectedCell(grid, "ToolId")
            Dim source As DataTable = GtiTable("SELECT t.ToolId, t.ToolCode, t.ToolName, t.Category, t.SerialNumber, t.Condition, t.Status, t.Notes, " _
                & "a.AllocationId, a.AllocatedType, a.EmployeeName, a.JobNumber, a.ProjectNumber, a.DateOut, ISNULL(p.ContractName, '') AS ProjectName " _
                & "FROM GtiTools t LEFT OUTER JOIN GtiToolAllocations a ON a.ToolId = t.ToolId AND a.DateReturned IS NULL " _
                & "LEFT OUTER JOIN ProjectsMain p ON p.ContractNumber = a.ProjectNumber ORDER BY t.ToolName, t.ToolCode")
            data = New DataTable()
            For Each name As String In New String() {"ToolId", "Code", "Tool", "Category", "Serial no.", "Condition", "Where", "Allocated to", "Since", "Notes"}
                data.Columns.Add(name, GetType(String))
            Next
            For Each row As DataRow In source.Rows
                Dim where As String = ShowAvailable
                Dim target As String = ""
                Dim since As String = ""
                If Convert.ToString(row("Status")) = StatusRetired Then
                    where = ShowRetired
                ElseIf Not IsDBNull(row("AllocationId")) Then
                    where = "Out"
                    target = AllocationText(row)
                    since = GtiDateText(row("DateOut"))
                End If
                data.Rows.Add(Convert.ToString(row("ToolId")), Convert.ToString(row("ToolCode")), Convert.ToString(row("ToolName")), Convert.ToString(row("Category")),
                    Convert.ToString(row("SerialNumber")), Convert.ToString(row("Condition")), where, target, since, Convert.ToString(row("Notes")))
            Next
            ShowRows()
            GtiReselect(grid, "ToolId", keep)
        Catch ex As Exception
            MessageBox.Show("The tool register could not be loaded." & vbCrLf & vbCrLf & ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
            Cursor = Cursors.Default
        End Try
    End Sub

    ''' <summary>"Employee: name", "Job sheet 12 (name)" or "Project 43 - name (name)".</summary>
    Public Shared Function AllocationText(ByVal row As DataRow) As String
        Dim person As String = Trim(Convert.ToString(row("EmployeeName")))
        Select Case Convert.ToString(row("AllocatedType"))
            Case GtiToolOnJob
                Return "Job sheet " & Convert.ToString(row("JobNumber")) & If(person = "", "", " (" & person & ")")
            Case GtiToolOnProject
                Dim name As String = Trim(Convert.ToString(row("ProjectName")))
                Return "Project " & Convert.ToString(row("ProjectNumber")) & If(name = "", "", " - " & name) & If(person = "", "", " (" & person & ")")
            Case Else
                Return "Employee: " & person
        End Select
    End Function

    Private Sub ShowRows()
        If data Is Nothing Then Exit Sub
        Dim view As DataTable = data.Clone()
        Dim show As String = Convert.ToString(cboShow.SelectedItem)
        Dim search As String = Trim(txtSearch.Text)
        Dim out As Integer = 0
        For Each row As DataRow In data.Rows
            Dim where As String = Convert.ToString(row("Where"))
            If where = "Out" Then out += 1
            If show = ShowAvailable AndAlso where <> ShowAvailable Then Continue For
            If show = ShowAllocated AndAlso where <> "Out" Then Continue For
            If show = ShowRetired AndAlso where <> ShowRetired Then Continue For
            If search <> "" Then
                Dim haystack As String = String.Join(" ", Array.ConvertAll(row.ItemArray, Function(x) Convert.ToString(x)))
                If haystack.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0 Then Continue For
            End If
            view.ImportRow(row)
        Next
        grid.DataSource = view
        grid.Columns("ToolId").Visible = False
        grid.Columns("Code").Width = 90
        grid.Columns("Tool").Width = 220
        grid.Columns("Category").Width = 100
        grid.Columns("Serial no.").Width = 120
        grid.Columns("Condition").Width = 90
        grid.Columns("Where").Width = 80
        grid.Columns("Allocated to").Width = 260
        grid.Columns("Since").Width = 80
        grid.Columns("Notes").Width = 240
        For Each row As DataGridViewRow In grid.Rows
            Select Case Convert.ToString(row.Cells("Where").Value)
                Case "Out" : row.Cells("Where").Style.ForeColor = Color.DarkOrange
                Case ShowRetired : row.DefaultCellStyle.ForeColor = Color.Gray
            End Select
        Next
        lblCount.Text = view.Rows.Count & " tool(s) shown.   " & out & " tool(s) are out."
    End Sub

    Private Sub Filter_Changed(ByVal sender As Object, ByVal e As EventArgs) Handles cboShow.SelectedIndexChanged, txtSearch.TextChanged
        If loading Then Exit Sub
        ShowRows()
    End Sub

    Private Sub btnRefresh_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnRefresh.Click
        LoadData()
    End Sub

    Private Sub btnExport_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnExport.Click
        GtiExportGrid(Me, grid, "Tool Register")
    End Sub

    Private Function SelectedToolId() As Integer
        Dim id As Integer = CInt(GtiNumber(GtiSelectedCell(grid, "ToolId")))
        If id <= 0 Then MessageBox.Show("Please select a tool first.", Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Information)
        Return id
    End Function

#End Region

#Region "Tool card"

    Private Sub btnNew_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnNew.Click
        If EditTool(0) Then LoadData()
    End Sub

    Private Sub btnEdit_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnEdit.Click
        Dim id As Integer = SelectedToolId()
        If id > 0 AndAlso EditTool(id) Then LoadData()
    End Sub

    Private Sub grid_CellDoubleClick(ByVal sender As Object, ByVal e As DataGridViewCellEventArgs) Handles grid.CellDoubleClick
        If e.RowIndex >= 0 Then btnEdit_Click(sender, e)
    End Sub

    Private Function EditTool(ByVal toolId As Integer) As Boolean
        Dim row As DataRow = Nothing
        If toolId > 0 Then
            Dim table As DataTable = GtiTable("SELECT * FROM GtiTools WHERE ToolId = ?", toolId)
            If table.Rows.Count = 0 Then Return False
            row = table.Rows(0)
        End If
        Dim categories As New List(Of String)
        For Each c As DataRow In GtiTable("SELECT DISTINCT Category FROM GtiTools WHERE Category <> '' ORDER BY Category").Rows
            categories.Add(Convert.ToString(c(0)))
        Next
        If Not categories.Contains("Tools") Then categories.Insert(0, "Tools")

        Using dialog As New GtiInputDialog(If(toolId > 0, "Edit Tool", "New Tool"), "frmGtiToolCard")
            Dim txtCode As TextBox = dialog.AddText("Tool code", "txtToolCode", If(row Is Nothing, "", Convert.ToString(row("ToolCode"))), 35, 1, 160)
            Dim txtName As TextBox = dialog.AddText("Tool name", "txtToolName", If(row Is Nothing, "", Convert.ToString(row("ToolName"))), 150)
            Dim cboCategory As ComboBox = dialog.AddCombo("Category", "cboCategory", categories, If(row Is Nothing, "Tools", Convert.ToString(row("Category"))), True)
            Dim txtSerial As TextBox = dialog.AddText("Serial number", "txtSerialNumber", If(row Is Nothing, "", Convert.ToString(row("SerialNumber"))), 100)
            Dim cboCondition As ComboBox = dialog.AddCombo("Condition", "cboCondition", Conditions, If(row Is Nothing, "Good", Convert.ToString(row("Condition"))), True)
            Dim dpAcquired As DateTimePicker = dialog.AddDate("Date bought", "dpDateAcquired", If(row Is Nothing, Nothing, GtiToDate(row("DateAcquired"))), True)
            Dim txtCost As TextBox = dialog.AddText("Cost", "txtCost", If(row Is Nothing, "0.00", GtiNumber(row("Cost")).ToString("0.00")), 15, 1, 120)
            Dim txtNotes As TextBox = dialog.AddText("Notes", "txtNotes", If(row Is Nothing, "", Convert.ToString(row("Notes"))), 500, 3)
            Dim cboStatus As ComboBox = dialog.AddCombo("Status", "cboStatus", New String() {StatusActive, StatusRetired}, If(row Is Nothing, StatusActive, Convert.ToString(row("Status"))))
            dialog.AddNote("A retired tool stays in the register with its history, but can no longer be allocated.")

            dialog.Check = Function() As String
                               If Trim(txtName.Text) = "" Then Return "Please type the name of the tool."
                               Dim cost As Double
                               If Trim(txtCost.Text) <> "" AndAlso (Not Double.TryParse(Trim(txtCost.Text), cost) OrElse cost < 0) Then Return "The cost must be a number."
                               If Trim(txtCode.Text) <> "" AndAlso CInt(GtiNumber(GtiScalar("SELECT COUNT(*) FROM GtiTools WHERE ToolCode = ? AND ToolId <> ?", Trim(txtCode.Text), toolId))) > 0 Then
                                   Return "Tool code " & Trim(txtCode.Text) & " is already used by another tool."
                               End If
                               If Convert.ToString(cboStatus.SelectedItem) = StatusRetired AndAlso toolId > 0 AndAlso
                                   CInt(GtiNumber(GtiScalar("SELECT COUNT(*) FROM GtiToolAllocations WHERE ToolId = ? AND DateReturned IS NULL", toolId))) > 0 Then
                                   Return "This tool is still out. Record its return before it is retired."
                               End If
                               Return ""
                           End Function
            If dialog.ShowDialog(Me) <> DialogResult.OK Then Return False

            Try
                Dim cost As Double = GtiNumber(Trim(txtCost.Text))
                Dim args As Object() = {Trim(txtCode.Text), Trim(txtName.Text), Trim(cboCategory.Text), Trim(txtSerial.Text), Trim(cboCondition.Text),
                    GtiDbDate(GtiPickerDate(dpAcquired)), cost, Trim(txtNotes.Text), Convert.ToString(cboStatus.SelectedItem)}
                If toolId > 0 Then
                    Dim withId As New List(Of Object)(args)
                    withId.Add(toolId)
                    GtiExecute("UPDATE GtiTools SET ToolCode = ?, ToolName = ?, Category = ?, SerialNumber = ?, Condition = ?, " _
                        & "DateAcquired = CONVERT(SMALLDATETIME, ?, 120), Cost = ?, Notes = ?, Status = ? WHERE ToolId = ?", withId.ToArray())
                    GtiLogActivity("GtiTools", "Tool changed: " & Trim(txtName.Text))
                Else
                    GtiExecute("INSERT INTO GtiTools (ToolCode, ToolName, Category, SerialNumber, Condition, DateAcquired, Cost, Notes, Status) " _
                        & "VALUES (?, ?, ?, ?, ?, CONVERT(SMALLDATETIME, ?, 120), ?, ?, ?)", args)
                    GtiLogActivity("GtiTools", "Tool added: " & Trim(txtName.Text))
                End If
                Return True
            Catch ex As Exception
                MessageBox.Show("The tool could not be saved." & vbCrLf & vbCrLf & ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
                Return False
            End Try
        End Using
    End Function

#End Region

#Region "Allocate and return"

    Private Sub btnAllocate_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnAllocate.Click
        Dim toolId As Integer = SelectedToolId()
        If toolId <= 0 Then Exit Sub
        Dim toolName As String = GtiSelectedCell(grid, "Tool")
        If GtiSelectedCell(grid, "Where") = ShowRetired Then
            MessageBox.Show(toolName & " is retired and cannot be allocated.", Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Information)
            Exit Sub
        End If
        Dim open As DataTable = OpenAllocation(toolId)
        If open.Rows.Count > 0 Then
            MessageBox.Show(toolName & " is already out:" & vbCrLf & vbCrLf & AllocationText(open.Rows(0)) & ", since " & GtiDateText(open.Rows(0)("DateOut")) & "." _
                & vbCrLf & vbCrLf & "Record its return first, then allocate it again.", Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Exclamation)
            Exit Sub
        End If

        Dim people As List(Of String) = GtiEmployeeNames()
        For Each name As String In GtiUserNames()
            If Not people.Contains(name) Then people.Add(name)
        Next
        Dim jobs As New List(Of String)
        Dim jobNumbers As New List(Of Integer)
        For Each job As DataRow In GtiTable("SELECT JobNumber, CustomerName, SiteName FROM GtiJobSheets WHERE Status NOT IN ('Deleted', ?, ?) ORDER BY JobNumber DESC", GtiJobCompleted, GtiJobReviewed).Rows
            jobNumbers.Add(CInt(job("JobNumber")))
            jobs.Add(Convert.ToString(job("JobNumber")) & " - " & Convert.ToString(job("CustomerName")) & If(Trim(Convert.ToString(job("SiteName"))) = "", "", " - " & Convert.ToString(job("SiteName"))))
        Next
        Dim projects As New List(Of String)
        Dim projectNumbers As New List(Of Integer)
        For Each project As DataRow In GtiTable("SELECT ContractNumber, ContractName FROM ProjectsMain WHERE ISNULL(ProjectStatus, 'Active') <> 'Completed' ORDER BY ContractNumber DESC").Rows
            projectNumbers.Add(CInt(project("ContractNumber")))
            projects.Add(Convert.ToString(project("ContractNumber")) & " - " & Convert.ToString(project("ContractName")))
        Next

        Using dialog As New GtiInputDialog("Allocate Tool", "frmGtiToolAllocate")
            dialog.AddNote("Tool: " & toolName)
            Dim cboType As ComboBox = dialog.AddCombo("Allocate to", "cboAllocateTo", New String() {GtiToolWithEmployee, GtiToolOnJob, GtiToolOnProject}, GtiToolWithEmployee)
            Dim cboPerson As ComboBox = dialog.AddCombo("Employee", "cboEmployee", people, "", True)
            Dim cboJob As ComboBox = dialog.AddCombo("Job sheet", "cboJobSheet", jobs)
            Dim cboProject As ComboBox = dialog.AddCombo("Project", "cboProject", projects)
            Dim dpOut As DateTimePicker = dialog.AddDate("Date out", "dpDateOut", Date.Today)
            Dim txtNotes As TextBox = dialog.AddText("Notes", "txtNotes", "", 300, 2)
            dialog.AddNote("For a job sheet or a project, the employee who takes the tool can be filled in as well.")
            dialog.OkText = "Allocate"
            Dim typeChanged As EventHandler = Sub()
                                                  Dim type As String = Convert.ToString(cboType.SelectedItem)
                                                  cboJob.Enabled = type = GtiToolOnJob
                                                  cboProject.Enabled = type = GtiToolOnProject
                                              End Sub
            AddHandler cboType.SelectedIndexChanged, typeChanged
            typeChanged(Nothing, EventArgs.Empty)

            dialog.Check = Function() As String
                               Select Case Convert.ToString(cboType.SelectedItem)
                                   Case GtiToolWithEmployee
                                       If Trim(cboPerson.Text) = "" Then Return "Please choose the employee who takes the tool."
                                   Case GtiToolOnJob
                                       If cboJob.SelectedIndex < 0 Then Return "There is no open job sheet to allocate the tool to."
                                   Case GtiToolOnProject
                                       If cboProject.SelectedIndex < 0 Then Return "There is no open project to allocate the tool to."
                               End Select
                               If dpOut.Value.Date > Date.Today Then Return "The date out cannot be in the future."
                               If OpenAllocation(toolId).Rows.Count > 0 Then Return "This tool was allocated by another user a moment ago. Close this window and refresh the list."
                               Return ""
                           End Function
            If dialog.ShowDialog(Me) <> DialogResult.OK Then Exit Sub

            Try
                Dim type As String = Convert.ToString(cboType.SelectedItem)
                Dim jobNumber As Integer = If(type = GtiToolOnJob, jobNumbers(cboJob.SelectedIndex), 0)
                Dim projectNumber As Integer = If(type = GtiToolOnProject, projectNumbers(cboProject.SelectedIndex), 0)
                GtiExecute("INSERT INTO GtiToolAllocations (ToolId, AllocatedType, EmployeeName, JobNumber, ProjectNumber, DateOut, Notes, UserName) " _
                    & "VALUES (?, ?, ?, ?, ?, CONVERT(SMALLDATETIME, ?, 120), ?, ?)",
                    toolId, type, Trim(cboPerson.Text), jobNumber, projectNumber, dpOut.Value.ToString("yyyy-MM-dd"), Trim(txtNotes.Text), strUserName & "")
                GtiLogActivity("GtiToolAllocations", "Tool " & toolName & " allocated to " & AllocationText(OpenAllocation(toolId).Rows(0)))
                LoadData()
            Catch ex As Exception
                MessageBox.Show("The allocation could not be saved." & vbCrLf & vbCrLf & ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
            End Try
        End Using
    End Sub

    Private Shared Function OpenAllocation(ByVal toolId As Integer) As DataTable
        Return GtiTable("SELECT a.*, ISNULL(p.ContractName, '') AS ProjectName FROM GtiToolAllocations a " _
            & "LEFT OUTER JOIN ProjectsMain p ON p.ContractNumber = a.ProjectNumber WHERE a.ToolId = ? AND a.DateReturned IS NULL", toolId)
    End Function

    Private Sub btnReturn_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnReturn.Click
        Dim toolId As Integer = SelectedToolId()
        If toolId <= 0 Then Exit Sub
        Dim toolName As String = GtiSelectedCell(grid, "Tool")
        Dim open As DataTable = OpenAllocation(toolId)
        If open.Rows.Count = 0 Then
            MessageBox.Show(toolName & " is not out, so there is nothing to return.", Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Information)
            Exit Sub
        End If
        Dim allocation As DataRow = open.Rows(0)
        Dim dateOut As Date = CDate(allocation("DateOut")).Date
        Dim condition As String = Convert.ToString(GtiScalar("SELECT Condition FROM GtiTools WHERE ToolId = ?", toolId))

        Using dialog As New GtiInputDialog("Return Tool", "frmGtiToolReturn")
            dialog.AddNote("Tool: " & toolName)
            dialog.AddNote("Out: " & AllocationText(allocation) & ", since " & dateOut.ToString("dd-MM-yyyy"))
            Dim dpBack As DateTimePicker = dialog.AddDate("Date returned", "dpDateReturned", Date.Today)
            Dim cboCondition As ComboBox = dialog.AddCombo("Condition", "cboReturnCondition", Conditions, If(condition = "", "Good", condition), True)
            Dim txtNotes As TextBox = dialog.AddText("Notes", "txtNotes", Convert.ToString(allocation("Notes")), 300, 2)
            dialog.OkText = "Return"
            dialog.Check = Function() As String
                               If dpBack.Value.Date < dateOut Then Return "The return date cannot be before the date out (" & dateOut.ToString("dd-MM-yyyy") & ")."
                               If dpBack.Value.Date > Date.Today Then Return "The return date cannot be in the future."
                               Return ""
                           End Function
            If dialog.ShowDialog(Me) <> DialogResult.OK Then Exit Sub

            Dim transaction As OleDbTransaction = Nothing
            Try
                transaction = cnn.BeginTransaction()
                GtiRunLong(transaction, "UPDATE GtiToolAllocations SET DateReturned = CONVERT(SMALLDATETIME, ?, 120), ReturnCondition = ?, Notes = ? WHERE AllocationId = ?",
                    dpBack.Value.ToString("yyyy-MM-dd"), Trim(cboCondition.Text), Trim(txtNotes.Text), CInt(allocation("AllocationId")))
                GtiRunLong(transaction, "UPDATE GtiTools SET Condition = ? WHERE ToolId = ?", Trim(cboCondition.Text), toolId)
                transaction.Commit()
                GtiLogActivity("GtiToolAllocations", "Tool " & toolName & " returned, condition " & Trim(cboCondition.Text))
                LoadData()
            Catch ex As Exception
                If transaction IsNot Nothing Then
                    Try
                        transaction.Rollback()
                    Catch
                    End Try
                End If
                MessageBox.Show("The return could not be saved." & vbCrLf & vbCrLf & ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
            End Try
        End Using
    End Sub

    Private Sub btnHistory_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnHistory.Click
        Dim toolId As Integer = SelectedToolId()
        If toolId <= 0 Then Exit Sub
        GtiShowTable(Me, "Tool History - " & GtiSelectedCell(grid, "Tool"), AllocationHistory("a.ToolId = ?", toolId), "frmGtiToolHistory")
    End Sub

    ''' <summary>Allocations as a list for the screen: one line per time a tool was given out.</summary>
    Public Shared Function AllocationHistory(ByVal filter As String, ByVal ParamArray args As Object()) As DataTable
        Dim source As DataTable = GtiTable("SELECT a.*, t.ToolName, t.ToolCode, ISNULL(p.ContractName, '') AS ProjectName FROM GtiToolAllocations a " _
            & "INNER JOIN GtiTools t ON t.ToolId = a.ToolId LEFT OUTER JOIN ProjectsMain p ON p.ContractNumber = a.ProjectNumber " _
            & "WHERE " & filter & " ORDER BY a.DateOut DESC, a.AllocationId DESC", args)
        Dim result As New DataTable()
        For Each name As String In New String() {"Code", "Tool", "Allocated to", "Date out", "Date returned", "Days", "Returned condition", "Notes", "Recorded by"}
            result.Columns.Add(name, GetType(String))
        Next
        For Each row As DataRow In source.Rows
            Dim dateOut As Date = CDate(row("DateOut")).Date
            Dim back As Date? = GtiToDate(row("DateReturned"))
            Dim days As Integer = CInt((If(back.HasValue, back.Value.Date, Date.Today) - dateOut).TotalDays)
            result.Rows.Add(Convert.ToString(row("ToolCode")), Convert.ToString(row("ToolName")), AllocationText(row), dateOut.ToString("dd-MM-yyyy"),
                If(back.HasValue, back.Value.ToString("dd-MM-yyyy"), "(still out)"), days.ToString(), Convert.ToString(row("ReturnCondition")),
                Convert.ToString(row("Notes")), Convert.ToString(row("UserName")))
        Next
        Return result
    End Function

#End Region

End Class
