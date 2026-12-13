Imports CommonLibrary.Commons

''' <summary>
''' List of job sheets. Office users see every job sheet and can create new ones.
''' A technician sees only the job sheets that are allocated to him or her.
''' </summary>
Public Class frmGtiJobSheets
    Inherits Form

    Private WithEvents grid As New DataGridView()
    Private WithEvents cboStatus As New ComboBox()
    Private WithEvents cboTechnician As New ComboBox()
    Private WithEvents txtSearch As New TextBox()
    Private WithEvents btnNew As New Button()
    Private WithEvents btnOpen As New Button()
    Private WithEvents btnDelete As New Button()
    Private WithEvents btnPrint As New Button()
    Private WithEvents btnExport As New Button()
    Private WithEvents btnRefresh As New Button()
    Private lblCount As New Label()
    Private pnlTop As New Panel()
    Private data As DataTable
    Private loading As Boolean = False

    Private Const AllItems As String = "--- ALL ---"
    Private Const OpenItems As String = "Open (not completed)"

    Public Sub New()
        Me.Name = "frmGtiJobSheets"
        Me.Text = "Job Sheets"
        Me.Font = New Font("Segoe UI", 9.0F)
        Me.BackColor = Color.White
        Me.ClientSize = New Size(1100, 600)
        Me.StartPosition = FormStartPosition.CenterParent

        pnlTop.Dock = DockStyle.Top
        pnlTop.Height = 74
        pnlTop.BackColor = Color.FromArgb(247, 247, 247)

        AddCaption("Status", 12, 12)
        cboStatus.Name = "cboStatus"
        cboStatus.SetBounds(60, 8, 170, 23) : cboStatus.DropDownStyle = ComboBoxStyle.DropDownList
        cboStatus.Items.Add(AllItems) : cboStatus.Items.Add(OpenItems)
        cboStatus.Items.AddRange(GtiJobStatuses)
        pnlTop.Controls.Add(cboStatus)
        AddCaption("Technician", 246, 12)
        cboTechnician.Name = "cboTechnician"
        cboTechnician.SetBounds(318, 8, 170, 23) : cboTechnician.DropDownStyle = ComboBoxStyle.DropDownList
        pnlTop.Controls.Add(cboTechnician)
        AddCaption("Search", 504, 12)
        txtSearch.Name = "txtSearch"
        txtSearch.SetBounds(554, 8, 220, 23)
        pnlTop.Controls.Add(txtSearch)

        btnNew.SetBounds(12, 40, 110, 28) : btnNew.Text = "New job sheet"
        btnOpen.SetBounds(128, 40, 80, 28) : btnOpen.Text = "Open"
        btnPrint.SetBounds(214, 40, 80, 28) : btnPrint.Text = "Print"
        btnExport.SetBounds(300, 40, 120, 28) : btnExport.Text = "Export to Excel"
        btnDelete.SetBounds(426, 40, 80, 28) : btnDelete.Text = "Delete"
        btnRefresh.SetBounds(512, 40, 80, 28) : btnRefresh.Text = "Refresh"
        pnlTop.Controls.AddRange(New Control() {btnNew, btnOpen, btnPrint, btnExport, btnDelete, btnRefresh})
        lblCount.SetBounds(606, 46, 480, 20)
        lblCount.ForeColor = Color.DimGray
        pnlTop.Controls.Add(lblCount)

        With grid
            .Name = "gridJobSheets"
            .Dock = DockStyle.Fill
            .AllowUserToAddRows = False : .AllowUserToDeleteRows = False : .AllowUserToResizeRows = False
            .ReadOnly = True
            .RowHeadersVisible = False
            .SelectionMode = DataGridViewSelectionMode.FullRowSelect
            .MultiSelect = False
            .BackgroundColor = Color.White
            .AlternatingRowsDefaultCellStyle.BackColor = Color.WhiteSmoke
            .AutoGenerateColumns = True
        End With

        Me.Controls.Add(grid)
        Me.Controls.Add(pnlTop)
    End Sub

    Private Sub AddCaption(ByVal text As String, ByVal x As Integer, ByVal y As Integer)
        Dim label As New Label() With {.Text = text, .AutoSize = True}
        label.Location = New Point(x, y)
        pnlTop.Controls.Add(label)
    End Sub

    Private Sub frmGtiJobSheets_Load(ByVal sender As Object, ByVal e As EventArgs) Handles MyBase.Load
        loading = True
        cboStatus.SelectedIndex = If(GtiIsTechnician(), 1, 0)
        cboTechnician.Items.Add(AllItems)
        For Each name As String In GtiUserNames()
            cboTechnician.Items.Add(name)
        Next
        cboTechnician.SelectedIndex = 0
        If GtiIsTechnician() Then
            ' A technician works on his or her own job sheets only.
            cboTechnician.SelectedIndex = Math.Max(0, cboTechnician.FindStringExact(strUserName & ""))
            cboTechnician.Enabled = False
            btnNew.Visible = False
            btnDelete.Visible = False
            btnExport.Visible = False
        End If
        loading = False
        LoadData()
    End Sub

    Private Sub LoadData()
        Try
            Cursor = Cursors.WaitCursor
            Dim sql As String = "SELECT j.JobNumber, j.JobDate, j.CustomerName, j.SiteName, j.ProjectNumber, ISNULL(p.ContractName, '') AS ProjectName, " _
                & "j.JobType, j.Technician, j.ScheduledDate, j.Status, j.CompletedOn, " _
                & "(SELECT ISNULL(SUM(l.Hours), 0) FROM GtiJobLabour l WHERE l.JobNumber = j.JobNumber) AS Hours, " _
                & "(SELECT COUNT(*) FROM GtiJobPhotos f WHERE f.JobNumber = j.JobNumber) AS Photos, " _
                & "CASE WHEN j.Signature IS NULL THEN 'No' ELSE 'Yes' END AS Signed " _
                & "FROM GtiJobSheets j LEFT OUTER JOIN ProjectsMain p ON p.ContractNumber = j.ProjectNumber "
            Dim source As DataTable
            If GtiIsTechnician() Then
                source = GtiTable(sql & "WHERE j.Status <> 'Deleted' AND j.Technician = ? ORDER BY j.JobNumber DESC", strUserName & "")
            Else
                source = GtiTable(sql & "WHERE j.Status <> 'Deleted' ORDER BY j.JobNumber DESC")
            End If

            data = New DataTable()
            For Each name As String In New String() {"Job #", "Date", "Customer", "Site", "Project", "Type", "Technician", "Scheduled", "Status", "Completed", "Hours", "Photos", "Signed"}
                data.Columns.Add(name, GetType(String))
            Next
            For Each row As DataRow In source.Rows
                Dim project As String = ""
                If CInt(GtiNumber(row("ProjectNumber"))) > 0 Then project = Convert.ToString(row("ProjectNumber")) & " - " & Convert.ToString(row("ProjectName"))
                data.Rows.Add(Convert.ToString(row("JobNumber")), GtiDateText(row("JobDate")), Convert.ToString(row("CustomerName")),
                    Convert.ToString(row("SiteName")), project, Convert.ToString(row("JobType")), Convert.ToString(row("Technician")),
                    GtiDateText(row("ScheduledDate")), Convert.ToString(row("Status")), GtiDateText(row("CompletedOn")),
                    GtiNumber(row("Hours")).ToString("0.##"), Convert.ToString(row("Photos")), Convert.ToString(row("Signed")))
            Next
            ShowRows()
        Catch ex As Exception
            MessageBox.Show("The job sheets could not be loaded." & vbCrLf & vbCrLf & ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
            Cursor = Cursors.Default
        End Try
    End Sub

    Private Sub ShowRows()
        If data Is Nothing Then Exit Sub
        Dim selectedJob As Integer = SelectedJobNumber()
        Dim view As DataTable = data.Clone()
        Dim status As String = Convert.ToString(cboStatus.SelectedItem)
        Dim technician As String = Convert.ToString(cboTechnician.SelectedItem)
        Dim search As String = Trim(txtSearch.Text)
        For Each row As DataRow In data.Rows
            Dim rowStatus As String = Convert.ToString(row("Status"))
            If status = OpenItems Then
                If rowStatus = GtiJobCompleted OrElse rowStatus = GtiJobReviewed Then Continue For
            ElseIf status <> "" AndAlso status <> AllItems AndAlso Not String.Equals(rowStatus, status, StringComparison.OrdinalIgnoreCase) Then
                Continue For
            End If
            If technician <> "" AndAlso technician <> AllItems AndAlso Not String.Equals(Convert.ToString(row("Technician")), technician, StringComparison.OrdinalIgnoreCase) Then Continue For
            If search <> "" Then
                Dim haystack As String = Convert.ToString(row("Job #")) & " " & Convert.ToString(row("Customer")) & " " & Convert.ToString(row("Site")) & " " & Convert.ToString(row("Project"))
                If haystack.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0 Then Continue For
            End If
            view.ImportRow(row)
        Next
        grid.DataSource = view
        Dim widths As Integer() = {55, 80, 200, 150, 190, 90, 100, 80, 85, 80, 50, 50, 50}
        For i As Integer = 0 To grid.Columns.Count - 1
            grid.Columns(i).SortMode = DataGridViewColumnSortMode.NotSortable
            grid.Columns(i).Width = widths(i)
        Next
        grid.Columns("Hours").DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight
        grid.Columns("Photos").DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight
        For Each row As DataGridViewRow In grid.Rows
            If CInt(GtiNumber(row.Cells("Job #").Value)) = selectedJob AndAlso selectedJob > 0 Then
                grid.CurrentCell = row.Cells(0)
                Exit For
            End If
        Next
        lblCount.Text = view.Rows.Count & " job sheet(s) shown."
    End Sub

    Private Function SelectedJobNumber() As Integer
        If grid.CurrentRow Is Nothing OrElse grid.Columns.Count = 0 Then Return 0
        Return CInt(GtiNumber(grid.CurrentRow.Cells(0).Value))
    End Function

    Private Sub Filter_Changed(ByVal sender As Object, ByVal e As EventArgs) Handles cboStatus.SelectedIndexChanged, cboTechnician.SelectedIndexChanged, txtSearch.TextChanged
        If loading Then Exit Sub
        ShowRows()
    End Sub

    Private Sub btnRefresh_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnRefresh.Click
        LoadData()
    End Sub

    Private Sub btnNew_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnNew.Click
        OpenJob(0)
    End Sub

    Private Sub btnOpen_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnOpen.Click
        OpenSelected()
    End Sub

    Private Sub grid_CellDoubleClick(ByVal sender As Object, ByVal e As DataGridViewCellEventArgs) Handles grid.CellDoubleClick
        If e.RowIndex >= 0 Then OpenSelected()
    End Sub

    Private Sub OpenSelected()
        Dim jobNumber As Integer = SelectedJobNumber()
        If jobNumber <= 0 Then
            MessageBox.Show("Please select a job sheet first.", Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Information)
            Exit Sub
        End If
        OpenJob(jobNumber)
    End Sub

    Private Sub OpenJob(ByVal jobNumber As Integer)
        Using frm As New frmGtiJobSheet(jobNumber)
            frm.ShowDialog(Me)
        End Using
        LoadData()
    End Sub

    Private Sub btnPrint_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnPrint.Click
        Dim jobNumber As Integer = SelectedJobNumber()
        If jobNumber <= 0 Then
            MessageBox.Show("Please select a job sheet first.", Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Information)
            Exit Sub
        End If
        GtiJobSheetPrinter.Preview(Me, jobNumber)
    End Sub

    Private Sub btnExport_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnExport.Click
        GtiExportGrid(Me, grid, "Job Sheets")
    End Sub

    Private Sub btnDelete_Click(ByVal sender As Object, ByVal e As EventArgs) Handles btnDelete.Click
        Dim jobNumber As Integer = SelectedJobNumber()
        If jobNumber <= 0 Then
            MessageBox.Show("Please select a job sheet first.", Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Information)
            Exit Sub
        End If
        Dim status As String = Convert.ToString(GtiScalar("SELECT Status FROM GtiJobSheets WHERE JobNumber = ?", jobNumber))
        If status <> GtiJobNew AndAlso status <> GtiJobAssigned Then
            MessageBox.Show("Job sheet " & jobNumber & " has already been started, so it cannot be deleted." & vbCrLf _
                & "Only a job sheet with status New or Assigned can be deleted.", Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Information)
            Exit Sub
        End If
        If MessageBox.Show("Delete job sheet " & jobNumber & "?" & vbCrLf & vbCrLf & "Its number is not used again.", Me.Text,
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) <> DialogResult.Yes Then Exit Sub
        Dim transaction As OleDb.OleDbTransaction = Nothing
        Try
            transaction = cnn.BeginTransaction()
            For Each table As String In New String() {"GtiJobLabour", "GtiJobMaterials", "GtiJobPhotos"}
                GtiRunLong(transaction, "DELETE FROM " & table & " WHERE JobNumber = ?", jobNumber)
            Next
            ' The row is kept as a cancelled number so the sequence has no gap that could be reused.
            GtiRunLong(transaction, "UPDATE GtiJobSheets SET Status = 'Deleted', ChangedBy = ?, ChangedOn = GETDATE() WHERE JobNumber = ?", strUserName & "", jobNumber)
            transaction.Commit()
            GtiLogActivity("GtiJobSheets", "Job sheet " & jobNumber & " deleted")
        Catch ex As Exception
            If transaction IsNot Nothing Then
                Try
                    transaction.Rollback()
                Catch
                End Try
            End If
            MessageBox.Show("The job sheet could not be deleted. Nothing was changed." & vbCrLf & vbCrLf & ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
        LoadData()
    End Sub

End Class
