Imports System.IO
Imports System.Text
Imports CommonLibrary.Commons

''' <summary>
''' Monthly filing: puts the documents and the lists of one month into one folder - the invoices, credit notes,
''' quotations and pro formas as PDF files, the customer statements, the completed job sheets, the files that were
''' attached during the month, and the month's lists as Excel files.
''' </summary>
Public Class frmGtiMonthlyFiling
    Inherits Form

    Private ReadOnly dtMonth As New DateTimePicker()
    Private ReadOnly txtFolder As New TextBox()
    Private ReadOnly checks As New Dictionary(Of String, CheckBox)
    Private ReadOnly grid As New DataGridView()
    Private ReadOnly lblProgress As New Label()
    Private ReadOnly btnFile As New Button()

    Private Shared ReadOnly Parts As String(,) = {
        {"Invoices", "Tax invoices (PDF)"},
        {"CreditNotes", "Credit notes (PDF)"},
        {"Quotations", "Quotations (PDF)"},
        {"Proformas", "Pro forma invoices (PDF)"},
        {"Statements", "Customer statements at month end (PDF)"},
        {"JobSheets", "Job sheets completed in the month (PDF)"},
        {"Attachments", "Files attached during the month"},
        {"Lists", "Lists for Excel: sales, credit notes, payments, suppliers, cash book, VAT, balances"}}

    Public Sub New()
        Me.Name = "frmGtiMonthlyFiling"
        Me.Text = "Monthly Filing"
        Me.Font = New Font("Segoe UI", 9.0F)
        Me.BackColor = Color.White
        Me.StartPosition = FormStartPosition.CenterParent
        Me.FormBorderStyle = FormBorderStyle.FixedDialog
        Me.ClientSize = New Size(700, 560)
        Me.MaximizeBox = False
        Me.MinimizeBox = False
        Me.ShowInTaskbar = False
        Me.ShowIcon = False

        Dim lblMonth As New Label() With {.Text = "Month", .AutoSize = True}
        lblMonth.Location = New Point(14, 18)
        dtMonth.Name = "dtMonth"
        dtMonth.Format = DateTimePickerFormat.Custom
        dtMonth.CustomFormat = "MMMM yyyy"
        dtMonth.ShowUpDown = True
        dtMonth.SetBounds(110, 14, 150, 23)
        dtMonth.Value = New Date(Date.Today.Year, Date.Today.Month, 1).AddMonths(-1)

        Dim lblFolder As New Label() With {.Text = "Filing folder", .AutoSize = True}
        lblFolder.Location = New Point(14, 50)
        txtFolder.Name = "txtFolder"
        txtFolder.SetBounds(110, 46, 480, 23)
        Dim btnBrowse As New Button() With {.Name = "btnBrowse", .Text = "Browse..."}
        btnBrowse.SetBounds(596, 44, 90, 27)
        Dim lblHint As New Label() With {.AutoSize = True, .ForeColor = Color.DimGray,
            .Text = "A folder with the name of the month (for example 2026-11) is made inside this folder."}
        lblHint.Location = New Point(110, 72)

        Dim lblParts As New Label() With {.Text = "What to file", .AutoSize = True, .Font = New Font(Me.Font, FontStyle.Bold)}
        lblParts.Location = New Point(14, 100)
        Me.Controls.AddRange(New Control() {lblMonth, dtMonth, lblFolder, txtFolder, btnBrowse, lblHint, lblParts})
        For i As Integer = 0 To Parts.GetLength(0) - 1
            Dim box As New CheckBox() With {.Name = "chk" & Parts(i, 0), .Text = Parts(i, 1), .Checked = True}
            box.SetBounds(14 + (i Mod 2) * 330, 122 + (i \ 2) * 24, 340, 22)
            If i = Parts.GetLength(0) - 1 Then box.SetBounds(14, 122 + ((i + 1) \ 2) * 24, 660, 22)
            checks(Parts(i, 0)) = box
            Me.Controls.Add(box)
        Next

        btnFile.Name = "btnFile"
        btnFile.Text = "File this month"
        btnFile.Font = New Font(Me.Font, FontStyle.Bold)
        btnFile.SetBounds(14, 252, 140, 32)
        lblProgress.Name = "lblProgress"
        lblProgress.SetBounds(164, 260, 520, 18)
        lblProgress.ForeColor = Color.DimGray

        Dim lblHistory As New Label() With {.Text = "Months filed so far", .AutoSize = True, .Font = New Font(Me.Font, FontStyle.Bold)}
        lblHistory.Location = New Point(14, 300)
        grid.Name = "gridFilings"
        GtiStyleListGrid(grid)
        grid.SetBounds(14, 320, 672, 186)
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill

        Dim btnOpen As New Button() With {.Name = "btnOpenFolder", .Text = "Open the folder"}
        btnOpen.SetBounds(14, 516, 130, 30)
        Dim btnClose As New Button() With {.Name = "btnClose", .Text = "Close"}
        btnClose.SetBounds(596, 516, 90, 30)
        Me.CancelButton = btnClose
        Me.Controls.AddRange(New Control() {btnFile, lblProgress, lblHistory, grid, btnOpen, btnClose})

        AddHandler btnClose.Click, Sub() Me.Close()
        AddHandler btnBrowse.Click, Sub()
                                        Using dialog As New FolderBrowserDialog()
                                            dialog.Description = "Folder in which the monthly filing folders are kept"
                                            If Directory.Exists(txtFolder.Text) Then dialog.SelectedPath = txtFolder.Text
                                            If dialog.ShowDialog(Me) = DialogResult.OK Then txtFolder.Text = dialog.SelectedPath
                                        End Using
                                    End Sub
        AddHandler btnFile.Click, Sub() FileMonth()
        AddHandler btnOpen.Click, Sub()
                                      Dim folder As String = GtiSelectedCell(grid, "Folder")
                                      If folder = "" OrElse Not Directory.Exists(folder) Then folder = Trim(txtFolder.Text)
                                      Try
                                          If Directory.Exists(folder) Then Process.Start(folder)
                                      Catch ex As Exception
                                      End Try
                                  End Sub
    End Sub

    Protected Overrides Sub OnLoad(ByVal e As EventArgs)
        MyBase.OnLoad(e)
        txtFolder.Text = GtiLocalSetting("FilingFolder", GtiDefaultFolder("Monthly Filing"))
        LoadHistory()
    End Sub

    Private Sub LoadHistory()
        Try
            grid.DataSource = GtiTable("SELECT FilingMonth AS [Month], FiledOn AS [Filed on], FiledBy AS [Filed by], Documents AS [Files], Summary, Folder " _
                & "FROM GtiFilingLog ORDER BY FilingId DESC")
            If grid.Columns.Contains("Filed on") Then grid.Columns("Filed on").DefaultCellStyle.Format = "dd-MM-yyyy HH:mm"
            If grid.Columns.Contains("Summary") Then grid.Columns("Summary").FillWeight = 240
        Catch ex As Exception
        End Try
    End Sub

    Private Sub Progress(ByVal text As String)
        lblProgress.Text = text
        lblProgress.Refresh()
        Application.DoEvents()
    End Sub

    Private Sub FileMonth()
        Dim root As String = Trim(txtFolder.Text)
        If root = "" Then
            MessageBox.Show("Please choose the filing folder.", Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Exclamation)
            Exit Sub
        End If
        Dim selected As New List(Of String)
        For Each pair As KeyValuePair(Of String, CheckBox) In checks
            If pair.Value.Checked Then selected.Add(pair.Key)
        Next
        If selected.Count = 0 Then
            MessageBox.Show("Please tick at least one item to file.", Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Exclamation)
            Exit Sub
        End If
        Dim first As New Date(dtMonth.Value.Year, dtMonth.Value.Month, 1)
        Dim folder As String = Path.Combine(root, first.ToString("yyyy-MM"))
        If Directory.Exists(folder) AndAlso Directory.GetFileSystemEntries(folder).Length > 0 Then
            If MessageBox.Show(first.ToString("MMMM yyyy") & " was filed before. The files in the folder are replaced by new ones." & vbCrLf & vbCrLf & "Go on?",
                    Me.Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) <> DialogResult.Yes Then Exit Sub
        End If
        Try
            btnFile.Enabled = False
            Cursor = Cursors.WaitCursor
            GtiSaveLocalSetting("FilingFolder", root)
            Dim summary As String = ""
            Dim files As Integer = RunFiling(first, folder, selected, AddressOf Progress, summary)
            GtiExecute("INSERT INTO GtiFilingLog (FilingMonth, FiledBy, Folder, Documents, Summary) VALUES (?, ?, ?, ?, ?)",
                first.ToString("yyyy-MM"), strUserName & "", folder, files, summary)
            GtiLogActivity("GtiFilingLog", "Monthly filing of " & first.ToString("yyyy-MM") & ": " & files & " file(s)")
            Cursor = Cursors.Default
            Progress("")
            LoadHistory()
            If MessageBox.Show(first.ToString("MMMM yyyy") & " has been filed: " & files & " file(s)." & vbCrLf & summary & vbCrLf & vbCrLf & folder & vbCrLf & vbCrLf _
                    & "Open the folder now?", Me.Text, MessageBoxButtons.YesNo, MessageBoxIcon.Information) = DialogResult.Yes Then
                Process.Start(folder)
            End If
        Catch ex As Exception
            Cursor = Cursors.Default
            Progress("")
            MessageBox.Show("The filing stopped." & vbCrLf & vbCrLf & ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
            btnFile.Enabled = True
        End Try
    End Sub

    ''' <summary>
    ''' Files one month into a folder and returns the number of files written. 'parts' names what to file
    ''' (Invoices, CreditNotes, Quotations, Proformas, Statements, JobSheets, Attachments, Lists).
    ''' </summary>
    Public Shared Function RunFiling(ByVal first As Date, ByVal folder As String, ByVal parts As List(Of String), ByVal progress As Action(Of String), ByRef summary As String) As Integer
        Dim last As Date = first.AddMonths(1).AddDays(-1)
        Dim fromText As String = first.ToString("yyyy-MM-dd")
        Dim endText As String = first.AddMonths(1).ToString("yyyy-MM-dd")
        Dim total As Integer = 0
        Dim notes As New List(Of String)
        If Not Directory.Exists(folder) Then Directory.CreateDirectory(folder)

        Dim documents As Action(Of String, String, String, String, String) =
            Sub(part As String, subFolder As String, documentType As String, sql As String, word As String)
                If Not parts.Contains(part) Then Exit Sub
                Dim table As DataTable = GtiTable(sql, fromText, endText)
                Dim target As String = Path.Combine(folder, subFolder)
                ClearFolder(target, "*.pdf")
                Dim count As Integer = 0
                For Each row As DataRow In table.Rows
                    Dim number As Long = CLng(GtiNumber(row(0)))
                    If progress IsNot Nothing Then progress(word & " " & number & "  (" & (count + 1) & " of " & table.Rows.Count & ")")
                    Dim job As GtiPrintJob = GtiDocumentJob(number, documentType)
                    If job Is Nothing Then Continue For
                    job.SavePdf(Path.Combine(target, GtiSafeFileName(job.Name & " " & job.CustomerName) & ".pdf"))
                    count += 1
                Next
                total += count
                notes.Add(count & " " & subFolder.ToLower())
            End Sub

        documents("Invoices", "Invoices", GtiDocInvoice,
            "SELECT InvoiceNumber FROM CustomerSalesMain WHERE TransDate >= ? AND TransDate < ? ORDER BY InvoiceNumber", "Invoice")
        documents("CreditNotes", "Credit notes", GtiDocCreditNote,
            "SELECT NoteNumber FROM CreditNotesMain WHERE TransDate >= ? AND TransDate < ? ORDER BY NoteNumber", "Credit note")
        documents("Quotations", "Quotations", GtiDocQuotation,
            "SELECT ReferenceNumber FROM QuoteMain WHERE TransDate >= ? AND TransDate < ? ORDER BY ReferenceNumber", "Quotation")
        documents("Proformas", "Pro formas", GtiDocProforma,
            "SELECT ReferenceNumber FROM ProformaMain WHERE TransDate >= ? AND TransDate < ? ORDER BY ReferenceNumber", "Pro forma")

        If parts.Contains("Statements") Then
            ' Every customer who owes money at month end or had a transaction in the month.
            Dim table As DataTable = GtiTable("SELECT c.AccountNumber FROM Customers c WHERE " _
                & "ABS(ISNULL((SELECT SUM(t.Amount) FROM CustomerTransactions t WHERE t.AccountNumber = c.AccountNumber AND t.TransactionDate < ?), 0)) > 0.004 " _
                & "OR EXISTS (SELECT 1 FROM CustomerTransactions t WHERE t.AccountNumber = c.AccountNumber AND t.TransactionDate >= ? AND t.TransactionDate < ?) " _
                & "ORDER BY c.AccountName", endText, fromText, endText)
            Dim target As String = Path.Combine(folder, "Statements")
            ClearFolder(target, "*.pdf")
            Dim count As Integer = 0
            For Each row As DataRow In table.Rows
                Dim account As String = Trim(Convert.ToString(row(0)))
                If progress IsNot Nothing Then progress("Statement " & account & "  (" & (count + 1) & " of " & table.Rows.Count & ")")
                Dim job As GtiPrintJob = GtiStatementJob(account, first, last, False)
                If job Is Nothing Then Continue For
                job.SavePdf(Path.Combine(target, GtiSafeFileName("Statement " & account & " " & job.CustomerName) & ".pdf"))
                count += 1
            Next
            total += count
            notes.Add(count & " statements")
        End If

        If parts.Contains("JobSheets") AndAlso GtiTableExists("GtiJobSheets") Then
            Dim table As DataTable = GtiTable("SELECT JobNumber, CustomerName FROM GtiJobSheets WHERE CompletedOn >= ? AND CompletedOn < ? AND Status <> 'Deleted' ORDER BY JobNumber",
                fromText, endText)
            Dim target As String = Path.Combine(folder, "Job sheets")
            ClearFolder(target, "*.pdf")
            Dim count As Integer = 0
            For Each row As DataRow In table.Rows
                Dim number As Integer = CInt(GtiNumber(row("JobNumber")))
                If progress IsNot Nothing Then progress("Job sheet " & number & "  (" & (count + 1) & " of " & table.Rows.Count & ")")
                GtiJobSheetPrinter.SavePdf(number, Path.Combine(target, GtiSafeFileName("Job sheet " & number & " " & Trim(Convert.ToString(row("CustomerName")))) & ".pdf"))
                count += 1
            Next
            total += count
            notes.Add(count & " job sheets")
        End If

        If parts.Contains("Attachments") Then
            Dim table As DataTable = GtiTable("SELECT AttachmentId, RecordType, RecordKey, FileName FROM GtiAttachments WHERE AddedOn >= ? AND AddedOn < ? ORDER BY AttachmentId",
                fromText, endText)
            Dim target As String = Path.Combine(folder, "Attachments")
            ClearFolder(target, "*")
            Dim count As Integer = 0
            For Each row As DataRow In table.Rows
                If progress IsNot Nothing Then progress("Attachment " & (count + 1) & " of " & table.Rows.Count)
                Dim name As String = Trim(Convert.ToString(row("RecordType"))) & " " & Trim(Convert.ToString(row("RecordKey"))) & " - " & Convert.ToString(row("FileName"))
                GtiExportAttachment(CInt(row("AttachmentId")), target, name)
                count += 1
            Next
            total += count
            notes.Add(count & " attachments")
        End If

        If parts.Contains("Lists") Then
            If progress IsNot Nothing Then progress("Lists for Excel")
            Dim target As String = Path.Combine(folder, "Lists")
            ClearFolder(target, "*.csv")
            Dim lists As New List(Of KeyValuePair(Of String, DataTable))
            Dim addList As Action(Of String, String, Object()) =
                Sub(name As String, sql As String, args As Object())
                    Try
                        lists.Add(New KeyValuePair(Of String, DataTable)(name, GtiTable(sql, args)))
                    Catch ex As Exception
                        ' A list whose table this company does not have is left out.
                    End Try
                End Sub
            Dim period As Object() = {fromText, endText}
            addList("Sales invoices", "SELECT m.InvoiceNumber AS [Invoice], m.TransDate AS [Date], m.CustomerId AS [Account], c.AccountName AS [Customer], " _
                & "m.ProjectNumber AS [Project], m.Amount - m.Taxes AS [Excl VAT], m.Taxes AS [VAT], m.Amount AS [Total] " _
                & "FROM CustomerSalesMain m LEFT JOIN Customers c ON c.AccountNumber = m.CustomerId WHERE m.TransDate >= ? AND m.TransDate < ? ORDER BY m.InvoiceNumber", period)
            addList("Credit notes", "SELECT m.NoteNumber AS [Credit note], m.TransDate AS [Date], m.AccountId AS [Account], c.AccountName AS [Customer], " _
                & "m.OriginalDocumentNo AS [For invoice], m.TransTotal - m.Taxes AS [Excl VAT], m.Taxes AS [VAT], m.TransTotal AS [Total] " _
                & "FROM CreditNotesMain m LEFT JOIN Customers c ON c.AccountNumber = m.AccountId WHERE m.TransDate >= ? AND m.TransDate < ? ORDER BY m.NoteNumber", period)
            addList("Customer payments", "SELECT t.TransactionDate AS [Date], t.AccountNumber AS [Account], c.AccountName AS [Customer], t.ReferenceNumber AS [For invoice], " _
                & "t.Description, -t.Amount AS [Amount] FROM CustomerTransactions t LEFT JOIN Customers c ON c.AccountNumber = t.AccountNumber " _
                & "WHERE t.TransactionType = 'PAYMENT' AND t.TransactionDate >= ? AND t.TransactionDate < ? ORDER BY t.TransactionDate, t.TransactionId", period)
            addList("Supplier transactions", "SELECT t.TransactionDate AS [Date], t.AccountNumber AS [Account], s.AccountName AS [Supplier], t.TransactionType AS [Type], " _
                & "t.ReferenceNumber AS [Reference], t.Description, t.Taxes AS [VAT], t.Amount AS [Amount] FROM SupplierTransactions t " _
                & "LEFT JOIN Suppliers s ON s.AccountNumber = t.AccountNumber WHERE t.TransactionDate >= ? AND t.TransactionDate < ? ORDER BY t.TransactionDate, t.TransactionId", period)
            addList("Supplier invoices", "SELECT m.DocumentNumber AS [Number], m.TransDate AS [Date], m.AccountNumber AS [Account], s.AccountName AS [Supplier], " _
                & "m.SupplierReference AS [Supplier invoice], m.OrderNumber AS [Order], m.Value - m.Taxes AS [Excl VAT], m.Taxes AS [VAT], m.Value AS [Total], m.Status " _
                & "FROM SupplierInvoicesMain m LEFT JOIN Suppliers s ON s.AccountNumber = m.AccountNumber WHERE m.TransDate >= ? AND m.TransDate < ? ORDER BY m.DocumentNumber", period)
            addList("Purchase orders", "SELECT OrderNumber AS [Order], TransDate AS [Date], AccountNumber AS [Account], AccountHolder AS [Supplier], ProjectNumber AS [Project], " _
                & "Value AS [Total], Status FROM PurchasesOrderMain WHERE TransDate >= ? AND TransDate < ? ORDER BY OrderNumber", period)
            addList("Cash book", "SELECT TransactionDate AS [Date], AccountNumber AS [Cash book], Reference, TransactionType AS [Type], Description, ContraAccount AS [Contra account], " _
                & "PaymentMethod AS [Method], VatAmount AS [VAT], CASE WHEN TransactionType = 'DEBIT' THEN Amount ELSE 0 END AS [Received], " _
                & "CASE WHEN TransactionType = 'CREDIT' THEN Amount ELSE 0 END AS [Paid] FROM CashbookTransactions " _
                & "WHERE TransactionDate >= ? AND TransactionDate < ? ORDER BY TransactionDate, TransactionId", period)
            addList("VAT summary", "SELECT 'Output VAT on invoices' AS [Item], ISNULL(SUM(Amount - Taxes), 0) AS [Excl VAT], ISNULL(SUM(Taxes), 0) AS [VAT] " _
                & "FROM CustomerSalesMain WHERE TransDate >= ? AND TransDate < ? " _
                & "UNION ALL SELECT 'Less VAT on credit notes', -ISNULL(SUM(TransTotal - Taxes), 0), -ISNULL(SUM(Taxes), 0) FROM CreditNotesMain WHERE TransDate >= ? AND TransDate < ? " _
                & "UNION ALL SELECT 'Input VAT on supplier transactions', ISNULL(SUM(Amount - Taxes), 0), ISNULL(SUM(Taxes), 0) FROM SupplierTransactions " _
                & "WHERE TransactionType <> 'PAYMENT' AND TransactionDate >= ? AND TransactionDate < ? " _
                & "UNION ALL SELECT 'VAT in the cash book', 0, ISNULL(SUM(VatAmount), 0) FROM CashbookTransactions WHERE TransactionDate >= ? AND TransactionDate < ?",
                New Object() {fromText, endText, fromText, endText, fromText, endText, fromText, endText})
            addList("Job sheets", "SELECT JobNumber AS [Job], JobDate AS [Date], CustomerName AS [Customer], ProjectNumber AS [Project], JobType AS [Type], Technician, Status, " _
                & "CompletedOn AS [Completed] FROM GtiJobSheets WHERE JobDate >= ? AND JobDate < ? AND Status <> 'Deleted' ORDER BY JobNumber", period)
            lists.Add(New KeyValuePair(Of String, DataTable)("Customer balances at month end", BalancesTable(last)))
            For Each pair As KeyValuePair(Of String, DataTable) In lists
                GtiWriteCsv(pair.Value, Path.Combine(target, pair.Key & " " & first.ToString("yyyy-MM") & ".csv"))
                total += 1
            Next
            notes.Add(lists.Count & " lists")
        End If

        summary = String.Join(", ", notes.ToArray())
        Return total
    End Function

    ' The age analysis of all customers with a balance, on a date.
    Private Shared Function BalancesTable(ByVal onDate As Date) As DataTable
        Dim result As New DataTable()
        result.Columns.Add("Account", GetType(String))
        result.Columns.Add("Customer", GetType(String))
        result.Columns.Add("Current", GetType(Double))
        result.Columns.Add("31-60 days", GetType(Double))
        result.Columns.Add("61-90 days", GetType(Double))
        result.Columns.Add("Over 90 days", GetType(Double))
        result.Columns.Add("Balance", GetType(Double))
        Dim customers As DataTable = GtiTable("SELECT c.AccountNumber, c.AccountName FROM Customers c WHERE " _
            & "ABS(ISNULL((SELECT SUM(t.Amount) FROM CustomerTransactions t WHERE t.AccountNumber = c.AccountNumber AND t.TransactionDate < ?), 0)) > 0.004 ORDER BY c.AccountName",
            onDate.AddDays(1).ToString("yyyy-MM-dd"))
        For Each row As DataRow In customers.Rows
            Dim data As GtiStatementData = GtiLoadStatement(Trim(Convert.ToString(row(0))), onDate, onDate)
            result.Rows.Add(data.Account, Trim(Convert.ToString(row(1))), Math.Round(data.Ageing(0), 2), Math.Round(data.Ageing(1), 2),
                Math.Round(data.Ageing(2), 2), Math.Round(data.Ageing(3), 2), Math.Round(data.Closing, 2))
        Next
        Return result
    End Function

    ' Removes the files of an earlier filing of the same month from a sub folder of the filing folder.
    Private Shared Sub ClearFolder(ByVal folder As String, ByVal pattern As String)
        If Not Directory.Exists(folder) Then
            Directory.CreateDirectory(folder)
            Exit Sub
        End If
        For Each file As String In Directory.GetFiles(folder, pattern)
            IO.File.Delete(file)
        Next
    End Sub

    ''' <summary>Writes a table as a file that opens in Excel.</summary>
    Public Shared Sub GtiWriteCsv(ByVal table As DataTable, ByVal fileName As String)
        Dim text As New StringBuilder()
        Dim cells As New List(Of String)
        For Each column As DataColumn In table.Columns
            cells.Add(Quote(column.ColumnName))
        Next
        text.AppendLine(String.Join(",", cells.ToArray()))
        For Each row As DataRow In table.Rows
            cells.Clear()
            For Each column As DataColumn In table.Columns
                Dim value As Object = row(column)
                If IsDBNull(value) Then
                    cells.Add("")
                ElseIf TypeOf value Is Double OrElse TypeOf value Is Decimal OrElse TypeOf value Is Single Then
                    cells.Add(Convert.ToDouble(value).ToString("0.00", Globalization.CultureInfo.InvariantCulture))
                ElseIf TypeOf value Is Date Then
                    cells.Add(CDate(value).ToString(If(CDate(value).TimeOfDay.Ticks = 0, "yyyy-MM-dd", "yyyy-MM-dd HH:mm")))
                Else
                    cells.Add(Quote(Convert.ToString(value)))
                End If
            Next
            text.AppendLine(String.Join(",", cells.ToArray()))
        Next
        File.WriteAllText(fileName, text.ToString(), New UTF8Encoding(True))
    End Sub

    Private Shared Function Quote(ByVal value As String) As String
        ' A leading = + - @ would be read by Excel as a formula.
        If value.Length > 0 AndAlso "=+-@".IndexOf(value(0)) >= 0 Then value = "'" & value
        Return """" & value.Replace("""", """""") & """"
    End Function

End Class
