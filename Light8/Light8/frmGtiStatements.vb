Imports System.Drawing.Printing
Imports System.IO
Imports CommonLibrary.Commons

''' <summary>
''' Customer statements: for one customer or for many at once, with all transactions of a period or the unpaid
''' invoices only. Statements are previewed, printed, saved as PDF files or e-mailed.
''' </summary>
Public Class frmGtiStatements
    Inherits Form

    Private ReadOnly dtFrom As New DateTimePicker()
    Private ReadOnly dtTo As New DateTimePicker()
    Private ReadOnly cboType As New ComboBox()
    Private ReadOnly chkBalanceOnly As New CheckBox()
    Private ReadOnly txtSearch As New TextBox()
    Private ReadOnly grid As New DataGridView()
    Private ReadOnly lblCount As New Label()
    Private ReadOnly presetAccount As String
    Private loading As Boolean

    Public Const TypeAll As String = "All transactions of the period"
    Public Const TypeUnpaid As String = "Unpaid invoices only"

    Public Shared Sub ShowFor(ByVal owner As Form, Optional ByVal account As String = "")
        Using frm As New frmGtiStatements(account)
            frm.ShowDialog(owner)
        End Using
    End Sub

    Public Sub New(Optional ByVal account As String = "")
        presetAccount = Trim(account & "")
        Me.Name = "frmGtiStatements"
        Me.Text = "Customer Statements"
        Me.Font = New Font("Segoe UI", 9.0F)
        Me.BackColor = Color.White
        Me.StartPosition = FormStartPosition.CenterParent
        Me.ClientSize = New Size(980, 600)
        Me.MinimizeBox = False
        Me.ShowInTaskbar = False
        Me.ShowIcon = False

        Dim top As New Panel() With {.Dock = DockStyle.Top, .Height = 76}
        Dim addLabel As Action(Of String, Integer, Integer) = Sub(text As String, x As Integer, y As Integer)
                                                                  Dim label As New Label() With {.Text = text, .AutoSize = True}
                                                                  label.Location = New Point(x, y)
                                                                  top.Controls.Add(label)
                                                              End Sub
        addLabel("From", 12, 15)
        dtFrom.Name = "dtFrom"
        dtFrom.Format = DateTimePickerFormat.Custom
        dtFrom.CustomFormat = "dd-MM-yyyy"
        dtFrom.SetBounds(52, 11, 110, 23)
        dtFrom.Value = New Date(Date.Today.Year, Date.Today.Month, 1)
        addLabel("Statement date", 178, 15)
        dtTo.Name = "dtTo"
        dtTo.Format = DateTimePickerFormat.Custom
        dtTo.CustomFormat = "dd-MM-yyyy"
        dtTo.SetBounds(272, 11, 110, 23)
        dtTo.Value = Date.Today
        addLabel("Show", 400, 15)
        cboType.Name = "cboType"
        cboType.DropDownStyle = ComboBoxStyle.DropDownList
        cboType.Items.AddRange(New Object() {TypeAll, TypeUnpaid})
        cboType.SelectedIndex = 0
        cboType.SetBounds(440, 11, 210, 23)
        chkBalanceOnly.Name = "chkBalanceOnly"
        chkBalanceOnly.Text = "Only customers who owe money"
        chkBalanceOnly.AutoSize = True
        chkBalanceOnly.Checked = presetAccount = ""
        chkBalanceOnly.Location = New Point(668, 13)
        addLabel("Search", 12, 47)
        txtSearch.Name = "txtSearch"
        txtSearch.SetBounds(62, 43, 240, 23)
        lblCount.AutoSize = True
        lblCount.ForeColor = Color.DimGray
        lblCount.Location = New Point(316, 47)
        top.Controls.AddRange(New Control() {dtFrom, dtTo, cboType, chkBalanceOnly, txtSearch, lblCount})

        grid.Name = "gridCustomers"
        GtiStyleListGrid(grid)
        grid.ReadOnly = False
        grid.AutoGenerateColumns = False
        grid.Dock = DockStyle.Fill
        grid.Columns.Add(New DataGridViewCheckBoxColumn() With {.Name = "Tick", .HeaderText = "", .Width = 34})
        grid.Columns.Add(New DataGridViewTextBoxColumn() With {.Name = "Account", .HeaderText = "Account", .Width = 100, .ReadOnly = True})
        grid.Columns.Add(New DataGridViewTextBoxColumn() With {.Name = "Customer", .HeaderText = "Customer", .ReadOnly = True, .AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill})
        grid.Columns.Add(New DataGridViewTextBoxColumn() With {.Name = "Email", .HeaderText = "E-mail", .Width = 220, .ReadOnly = True})
        Dim balance As New DataGridViewTextBoxColumn() With {.Name = "Balance", .HeaderText = "Balance", .Width = 120, .ReadOnly = True}
        balance.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight
        balance.DefaultCellStyle.Format = "#,##0.00"
        grid.Columns.Add(balance)

        Dim bottom As New Panel() With {.Dock = DockStyle.Bottom, .Height = 46}
        Dim left As Integer = 10
        Dim add As Func(Of String, String, Integer, Button) =
            Function(name As String, text As String, width As Integer) As Button
                Dim button As New Button() With {.Name = name, .Text = text}
                button.SetBounds(left, 9, width, 28)
                bottom.Controls.Add(button)
                left += width + 6
                Return button
            End Function
        Dim btnPreview As Button = add("btnPreview", "Preview", 80)
        Dim btnAll As Button = add("btnTickAll", "Tick all", 70)
        Dim btnNone As Button = add("btnTickNone", "Tick none", 76)
        Dim btnPrint As Button = add("btnPrintTicked", "Print ticked...", 104)
        Dim btnPdf As Button = add("btnPdfTicked", "Save ticked as PDF...", 140)
        Dim btnExport As Button = add("btnExport", "Export list to Excel", 130)
        Dim btnClose As New Button() With {.Name = "btnClose", .Text = "Close", .Anchor = AnchorStyles.Top Or AnchorStyles.Right}
        btnClose.SetBounds(Me.ClientSize.Width - 100, 9, 90, 28)
        bottom.Controls.Add(btnClose)
        Me.CancelButton = btnClose

        Me.Controls.Add(grid)
        Me.Controls.Add(top)
        Me.Controls.Add(bottom)

        AddHandler btnClose.Click, Sub() Me.Close()
        AddHandler btnPreview.Click, Sub() PreviewSelected()
        AddHandler grid.CellDoubleClick, Sub(sender As Object, e As DataGridViewCellEventArgs)
                                             If e.RowIndex >= 0 AndAlso e.ColumnIndex > 0 Then PreviewSelected()
                                         End Sub
        AddHandler btnAll.Click, Sub() TickAll(True)
        AddHandler btnNone.Click, Sub() TickAll(False)
        AddHandler btnPrint.Click, Sub() PrintTicked()
        AddHandler btnPdf.Click, Sub() SaveTicked()
        AddHandler btnExport.Click, Sub() GtiExportGrid(Me, grid, "Customer balances")
        AddHandler dtTo.ValueChanged, Sub() LoadCustomers()
        AddHandler chkBalanceOnly.CheckedChanged, Sub() LoadCustomers()
        AddHandler txtSearch.TextChanged, Sub() LoadCustomers()
    End Sub

    Protected Overrides Sub OnLoad(ByVal e As EventArgs)
        MyBase.OnLoad(e)
        LoadCustomers()
    End Sub

    Private ReadOnly Property UnpaidOnly As Boolean
        Get
            Return Convert.ToString(cboType.SelectedItem) = TypeUnpaid
        End Get
    End Property

    Private Sub LoadCustomers()
        If loading Then Exit Sub
        loading = True
        Try
            Dim endText As String = dtTo.Value.Date.AddDays(1).ToString("yyyy-MM-dd")
            Dim table As DataTable = GtiTable("SELECT c.AccountNumber, c.AccountName, c.EmailAddress, " _
                & "ISNULL((SELECT SUM(t.Amount) FROM CustomerTransactions t WHERE t.AccountNumber = c.AccountNumber AND t.TransactionDate < ?), 0) AS Balance " _
                & "FROM Customers c ORDER BY c.AccountName", endText)
            Dim search As String = LCase(Trim(txtSearch.Text))
            grid.Rows.Clear()
            Dim total As Double = 0
            For Each row As DataRow In table.Rows
                Dim account As String = Trim(Convert.ToString(row("AccountNumber")))
                Dim name As String = Trim(Convert.ToString(row("AccountName")))
                Dim amount As Double = Math.Round(GtiNumber(row("Balance")), 2)
                If chkBalanceOnly.Checked AndAlso amount <= 0.004 AndAlso account <> presetAccount Then Continue For
                If search <> "" AndAlso Not (LCase(account).Contains(search) OrElse LCase(name).Contains(search)) Then Continue For
                Dim index As Integer
                If account = presetAccount Then
                    grid.Rows.Insert(0, 1)
                    index = 0
                Else
                    index = grid.Rows.Add()
                End If
                grid.Rows(index).Cells("Tick").Value = account = presetAccount
                grid.Rows(index).Cells("Account").Value = account
                grid.Rows(index).Cells("Customer").Value = name
                grid.Rows(index).Cells("Email").Value = Trim(Convert.ToString(row("EmailAddress")))
                grid.Rows(index).Cells("Balance").Value = amount
                total += amount
            Next
            lblCount.Text = grid.Rows.Count & " customer(s). Total balance: " & GtiMoney(total, GtiBaseCurrency())
            If grid.Rows.Count > 0 Then grid.CurrentCell = grid.Rows(0).Cells("Account")
        Catch ex As Exception
            MessageBox.Show("The customers could not be read." & vbCrLf & vbCrLf & ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
            loading = False
        End Try
    End Sub

    Private Sub TickAll(ByVal value As Boolean)
        grid.EndEdit()
        For Each row As DataGridViewRow In grid.Rows
            row.Cells("Tick").Value = value
        Next
    End Sub

    Private Function CheckDates() As Boolean
        If dtFrom.Value.Date > dtTo.Value.Date Then
            MessageBox.Show("The From date is after the statement date.", Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Exclamation)
            Return False
        End If
        Return True
    End Function

    Private Function TickedAccounts() As List(Of String)
        grid.EndEdit()
        Dim accounts As New List(Of String)
        For Each row As DataGridViewRow In grid.Rows
            If Convert.ToBoolean(row.Cells("Tick").Value) Then accounts.Add(Convert.ToString(row.Cells("Account").Value))
        Next
        If accounts.Count = 0 Then
            MessageBox.Show("Please tick the customers first (the box in front of each line), or click Tick all.", Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Information)
        End If
        Return accounts
    End Function

    Private Sub PreviewSelected()
        If grid.CurrentRow Is Nothing OrElse Not CheckDates() Then Exit Sub
        Dim account As String = Convert.ToString(grid.CurrentRow.Cells("Account").Value)
        Try
            Dim job As GtiPrintJob = GtiStatementJob(account, dtFrom.Value.Date, dtTo.Value.Date, UnpaidOnly)
            If job Is Nothing Then Exit Sub
            frmGtiDocumentViewer.ShowJob(Me, job)
        Catch ex As Exception
            MessageBox.Show("The statement could not be shown." & vbCrLf & vbCrLf & ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

    Private Sub PrintTicked()
        If Not CheckDates() Then Exit Sub
        Dim accounts As List(Of String) = TickedAccounts()
        If accounts.Count = 0 Then Exit Sub
        Using dialog As New PrintDialog()
            dialog.UseEXDialog = True
            dialog.AllowSomePages = False
            If dialog.ShowDialog(Me) <> DialogResult.OK Then Exit Sub
            Dim printed As Integer = 0
            Try
                Cursor = Cursors.WaitCursor
                For Each account As String In accounts
                    Dim job As GtiPrintJob = GtiStatementJob(account, dtFrom.Value.Date, dtTo.Value.Date, UnpaidOnly)
                    If job Is Nothing Then Continue For
                    Using printer As GtiPagePrinter = job.CreatePrinter()
                        Using document As PrintDocument = printer.CreateDocument()
                            document.PrinterSettings = dialog.PrinterSettings
                            document.PrintController = New StandardPrintController()
                            document.Print()
                        End Using
                    End Using
                    printed += 1
                Next
                Cursor = Cursors.Default
                GtiLogActivity("Statements", printed & " customer statement(s) printed to " & dtTo.Value.ToString("dd-MM-yyyy"))
                MessageBox.Show(printed & " statement(s) were sent to the printer.", Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Information)
            Catch ex As Exception
                Cursor = Cursors.Default
                MessageBox.Show("Printing stopped after " & printed & " statement(s)." & vbCrLf & vbCrLf & ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
            End Try
        End Using
    End Sub

    Private Sub SaveTicked()
        If Not CheckDates() Then Exit Sub
        Dim accounts As List(Of String) = TickedAccounts()
        If accounts.Count = 0 Then Exit Sub
        Dim folder As String
        Using dialog As New FolderBrowserDialog()
            dialog.Description = "Folder for the statement PDF files"
            dialog.SelectedPath = GtiLocalSetting("StatementFolder", GtiDefaultFolder("Statements"))
            Try
                If Not Directory.Exists(dialog.SelectedPath) Then Directory.CreateDirectory(dialog.SelectedPath)
            Catch ex As Exception
            End Try
            If dialog.ShowDialog(Me) <> DialogResult.OK Then Exit Sub
            folder = dialog.SelectedPath
        End Using
        Dim saved As Integer = SaveStatements(accounts, folder, dtFrom.Value.Date, dtTo.Value.Date, UnpaidOnly, Me)
        If saved < 0 Then Exit Sub
        GtiSaveLocalSetting("StatementFolder", folder)
        GtiLogActivity("Statements", saved & " customer statement(s) saved as PDF to " & dtTo.Value.ToString("dd-MM-yyyy"))
        If MessageBox.Show(saved & " statement(s) were saved to:" & vbCrLf & folder & vbCrLf & vbCrLf & "Open the folder now?", Me.Text,
                MessageBoxButtons.YesNo, MessageBoxIcon.Information) = DialogResult.Yes Then
            Process.Start(folder)
        End If
    End Sub

    ''' <summary>
    ''' Saves one PDF statement per customer into a folder. Returns the number of files, or -1 when it failed
    ''' (a message was shown). Also used by the monthly filing.
    ''' </summary>
    Public Shared Function SaveStatements(ByVal accounts As List(Of String), ByVal folder As String, ByVal fromDate As Date, ByVal toDate As Date,
                                          ByVal unpaidOnly As Boolean, ByVal owner As Form) As Integer
        Dim saved As Integer = 0
        Try
            If owner IsNot Nothing Then owner.Cursor = Cursors.WaitCursor
            For Each account As String In accounts
                Dim job As GtiPrintJob = GtiStatementJob(account, fromDate, toDate, unpaidOnly)
                If job Is Nothing Then Continue For
                Dim name As String = GtiSafeFileName("Statement " & toDate.ToString("yyyy-MM-dd") & " " & account & " " & job.CustomerName) & ".pdf"
                job.SavePdf(Path.Combine(folder, name))
                saved += 1
                Application.DoEvents()
            Next
            Return saved
        Catch ex As Exception
            MessageBox.Show("Saving stopped after " & saved & " statement(s)." & vbCrLf & vbCrLf & ex.Message, "Customer Statements", MessageBoxButtons.OK, MessageBoxIcon.Error)
            Return -1
        Finally
            If owner IsNot Nothing Then owner.Cursor = Cursors.Default
        End Try
    End Function

End Class
