Imports System.Data
Imports CommonLibrary.Commons

' The figures of the Dashboard page of the main window. The page existed before, but its amounts were
' fixed texts; here they are read from the books.
'
'   Sales            invoices of the period without VAT, less credit notes (take-on balances are left out)
'   Expenses         postings to the ledger accounts of type "Expense" (debits less credits)
'   Debtors balance  what all customers owe: the same sum the customer statements use
'   Creditors balance what is owed to all suppliers: the same sum the supplier account shows
'
' "This year" is the financial year of Organization Settings (for GTI Air it starts in March).

Public Class GtiDashboardFigures
    Public SalesToday As Double
    Public SalesMonth As Double
    Public SalesYear As Double
    Public ExpensesToday As Double
    Public ExpensesMonth As Double
    Public ExpensesYear As Double
    Public Debtors As Double
    Public Creditors As Double
    Public YearStart As Date
End Class

Module GtiDashboard

    ''' <summary>First day of the financial year that contains a date.</summary>
    Public Function GtiFinancialYearStart(ByVal day As Date) As Date
        Dim month As Integer = 1
        Try
            Dim name As String = UCase(Trim(Convert.ToString(GtiScalar("SELECT TOP 1 StartMonth FROM FinancialYear"))))
            Dim names As String() = {"JANUARY", "FEBRUARY", "MARCH", "APRIL", "MAY", "JUNE", "JULY", "AUGUST", "SEPTEMBER", "OCTOBER", "NOVEMBER", "DECEMBER"}
            For i As Integer = 0 To names.Length - 1
                If name <> "" AndAlso (names(i) = name OrElse names(i).StartsWith(name)) Then
                    month = i + 1
                    Exit For
                End If
            Next
        Catch ex As Exception
            month = 1
        End Try
        Dim start As New Date(day.Year, month, 1)
        If start > day.Date Then start = start.AddYears(-1)
        Return start
    End Function

    Private Function Total(ByVal sql As String, ByVal ParamArray args As Object()) As Double
        Dim value As Object = GtiScalar(sql, args)
        If value Is Nothing OrElse IsDBNull(value) Then Return 0
        Return GtiNumber(value)
    End Function

    ''' <summary>Sales without VAT from a day up to (not including) another day, less credit notes.</summary>
    Public Function GtiSalesBetween(ByVal fromDay As Date, ByVal beforeDay As Date) As Double
        Dim invoices As Double = Total("SELECT SUM(Amount - Taxes) FROM CustomerSalesMain WHERE TransDate >= ? AND TransDate < ? " _
            & "AND InvoiceNumber NOT IN (SELECT InvoiceNumber FROM CustomerSales WHERE Description = 'TAKE-ON BALANCE')", fromDay, beforeDay)
        Dim credits As Double = Total("SELECT SUM(TransTotal - Taxes) FROM CreditNotesMain WHERE TransDate >= ? AND TransDate < ?", fromDay, beforeDay)
        Return invoices - credits
    End Function

    ''' <summary>Expenses from a day up to (not including) another day: the postings to the expense accounts.</summary>
    Public Function GtiExpensesBetween(ByVal fromDay As Date, ByVal beforeDay As Date) As Double
        Return Total("SELECT SUM(CASE WHEN UPPER(TransactionType) = 'CREDIT' THEN -Amount ELSE Amount END) FROM LedgerTransactions " _
            & "WHERE TransactionDate >= ? AND TransactionDate < ? " _
            & "AND AccountNumber IN (SELECT AccountNumber FROM LedgerAccounts WHERE AccountType = 'Expense')", fromDay, beforeDay)
    End Function

    ''' <summary>Reads all figures of the Dashboard for a day (normally today).</summary>
    Public Function GtiLoadDashboard(ByVal day As Date) As GtiDashboardFigures
        Dim figures As New GtiDashboardFigures()
        Dim today As Date = day.Date
        Dim tomorrow As Date = today.AddDays(1)
        Dim monthStart As New Date(today.Year, today.Month, 1)
        figures.YearStart = GtiFinancialYearStart(today)

        figures.SalesToday = GtiSalesBetween(today, tomorrow)
        figures.SalesMonth = GtiSalesBetween(monthStart, tomorrow)
        figures.SalesYear = GtiSalesBetween(figures.YearStart, tomorrow)
        figures.ExpensesToday = GtiExpensesBetween(today, tomorrow)
        figures.ExpensesMonth = GtiExpensesBetween(monthStart, tomorrow)
        figures.ExpensesYear = GtiExpensesBetween(figures.YearStart, tomorrow)
        figures.Debtors = Total("SELECT SUM(Amount) FROM CustomerTransactions")
        figures.Creditors = Total("SELECT SUM(Amount) FROM SupplierTransactions")
        Return figures
    End Function

End Module

Partial Public Class frmLight8

    Private gtiDashboardRead As Date = Date.MinValue
    Private gtiDashboardBusy As Boolean
    Private gtiDashboardTip As ToolTip

    ''' <summary>Fills the amounts of the Dashboard page. Without "force" at most once a minute.</summary>
    Public Sub GtiShowDashboard(Optional ByVal force As Boolean = False)
        If gtiDashboardBusy Then Exit Sub
        If cnn Is Nothing OrElse cnn.State <> ConnectionState.Open Then Exit Sub
        If Not force AndAlso (Date.Now - gtiDashboardRead).TotalSeconds < 60 Then Exit Sub
        gtiDashboardBusy = True
        Try
            Dim figures As GtiDashboardFigures = GtiLoadDashboard(Date.Today)
            gtiDashboardRead = Date.Now
            ' Office users work with invoices, customers and suppliers; the expenses of the company
            ' are for the Office Manager and the Owner.
            Dim showExpenses As Boolean = GtiCurrentAccessLevel <> GtiLevelOffice
            GtiDashboardValue(KryptonLabel16, figures.SalesToday, True)
            GtiDashboardValue(KryptonLabel15, figures.SalesMonth, True)
            GtiDashboardValue(KryptonLabel14, figures.SalesYear, True)
            GtiDashboardValue(KryptonLabel13, figures.ExpensesToday, showExpenses)
            GtiDashboardValue(KryptonLabel12, figures.ExpensesMonth, showExpenses)
            GtiDashboardValue(KryptonLabel11, figures.ExpensesYear, showExpenses)
            GtiDashboardValue(KryptonLabel10, figures.Debtors, True)
            GtiDashboardValue(KryptonLabel1, figures.Creditors, True)

            If gtiDashboardTip Is Nothing Then gtiDashboardTip = New ToolTip()
            Dim since As String = "Financial year from " & figures.YearStart.ToString("d MMMM yyyy")
            For Each label As Control In New Control() {KryptonLabel4, KryptonLabel14, KryptonLabel7, KryptonLabel11}
                gtiDashboardTip.SetToolTip(label, since)
            Next
            gtiDashboardTip.SetToolTip(KryptonLabel2, "Invoices without VAT, less credit notes")
            gtiDashboardTip.SetToolTip(KryptonLabel3, "Invoices without VAT, less credit notes")
        Catch ex As Exception
            ' The Dashboard is information only: a problem here must never stop the program.
            gtiDashboardRead = Date.Now
        Finally
            gtiDashboardBusy = False
        End Try
    End Sub

    Private Sub GtiDashboardValue(ByVal label As ComponentFactory.Krypton.Toolkit.KryptonLabel, ByVal amount As Double, ByVal show As Boolean)
        label.Values.Text = If(show, amount.ToString("#,##0.00"), "-")
    End Sub

    Private Sub frmLight8_GtiDashboardShown(ByVal sender As Object, ByVal e As EventArgs) Handles MyBase.Shown
        GtiShowDashboard(True)
    End Sub

    Private Sub SideNavItem8_GtiDashboardClick(ByVal sender As Object, ByVal e As EventArgs) Handles SideNavItem8.Click
        GtiShowDashboard(True)
    End Sub

    ' Back from another window (an invoice was made, a payment was captured): show the new amounts.
    Private Sub frmLight8_GtiDashboardActivated(ByVal sender As Object, ByVal e As EventArgs) Handles MyBase.Activated
        GtiShowDashboard()
    End Sub

End Class
