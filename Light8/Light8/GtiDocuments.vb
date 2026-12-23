Imports System.IO
Imports CommonLibrary.Commons

''' <summary>A document that can be previewed, printed, saved as PDF or e-mailed.</summary>
Public Class GtiPrintJob
    ''' <summary>For the window title and the file name, for example "Invoice 2025030".</summary>
    Public Name As String = "Document"
    ''' <summary>Makes a fresh printer with the current data. The caller disposes it.</summary>
    Public CreatePrinter As Func(Of GtiPagePrinter)
    Public EmailTo As String = ""
    Public CustomerName As String = ""
    ''' <summary>Document type when the currency of this document can be chosen (INVOICE, QUOTATION, ...), otherwise empty.</summary>
    Public CurrencyType As String = ""
    Public DocumentNumber As Long
    ''' <summary>Record the attachments of this document belong to, or empty.</summary>
    Public AttachType As String = ""
    Public AttachKey As String = ""
    ''' <summary>Document type when pictures can be added to the story of this document, otherwise empty.</summary>
    Public PictureType As String = ""

    ''' <summary>Saves the document as a PDF file.</summary>
    Public Sub SavePdf(ByVal fileName As String)
        Using printer As GtiPagePrinter = CreatePrinter()
            printer.SavePdf(fileName)
        End Using
    End Sub
End Class

''' <summary>
''' Milestone 4: the customer documents (tax invoice, quotation, pro forma invoice, credit note) and the customer
''' statement in the GTI Air layout, with letterhead, watermark, bank details, payment QR code and currency.
''' </summary>
Module GtiDocuments

    Public Const GtiDocInvoice As String = "INVOICE"
    Public Const GtiDocQuotation As String = "QUOTATION"
    Public Const GtiDocProforma As String = "PROFORMA"
    Public Const GtiDocCreditNote As String = "CREDIT NOTE"

    ''' <summary>True when documents are printed in the new layout (Documents and Branding).</summary>
    Public Function GtiUseNewLayout() As Boolean
        Return GtiSettingOn("NewDocumentLayout", True)
    End Function

    ''' <summary>
    ''' Opens a customer document in the new preview window. Returns False when the document type is not one of
    ''' the new layouts (or the new layout is switched off), so the caller prints it the old way.
    ''' </summary>
    Public Function GtiPrintDocument(ByVal documentNumber As Long, ByVal documentType As String, Optional ByVal owner As Form = Nothing) As Boolean
        Try
            If Not GtiUseNewLayout() Then Return False
            ' The older screens print a document once per copy. The preview is shown once; the copies are chosen in the print window.
            Dim key As String = UCase(documentType) & "|" & documentNumber
            If key = lastShownKey AndAlso (Date.Now - lastShownClosed).TotalSeconds < 3 Then Return True
            Dim job As GtiPrintJob = GtiDocumentJob(documentNumber, documentType)
            If job Is Nothing Then Return False
            If owner Is Nothing Then owner = Form.ActiveForm
            If owner IsNot Nothing AndAlso TypeOf owner.TopLevelControl Is Form Then owner = DirectCast(owner.TopLevelControl, Form)
            frmGtiDocumentViewer.ShowJob(owner, job)
            lastShownKey = key
            lastShownClosed = Date.Now
            Return True
        Catch ex As Exception
            MessageBox.Show("The document could not be shown in the new layout, so the standard layout is used." & vbCrLf & vbCrLf & ex.Message,
                "Print", MessageBoxButtons.OK, MessageBoxIcon.Warning)
            Return False
        End Try
    End Function

    Private lastShownKey As String = ""
    Private lastShownClosed As Date

#Region "History of document changes"

    ''' <summary>Total of a saved document, or Nothing when the document does not exist (yet).</summary>
    Public Function GtiDocumentTotal(ByVal documentType As String, ByVal documentNumber As Long) As Double?
        Try
            Dim sql As String
            Select Case UCase(documentType)
                Case GtiDocInvoice : sql = "SELECT Amount FROM CustomerSalesMain WHERE InvoiceNumber = ?"
                Case GtiDocQuotation : sql = "SELECT QuoteValue FROM QuoteMain WHERE ReferenceNumber = ?"
                Case GtiDocProforma : sql = "SELECT QuoteValue FROM ProformaMain WHERE ReferenceNumber = ?"
                Case GtiDocCreditNote : sql = "SELECT TransTotal FROM CreditNotesMain WHERE NoteNumber = ?"
                Case Else : Return Nothing
            End Select
            Dim value As Object = GtiScalar(sql, CInt(documentNumber))
            If value Is Nothing OrElse IsDBNull(value) Then Return Nothing
            Return GtiNumber(value)
        Catch ex As Exception
            Return Nothing
        End Try
    End Function

    Private Function DocumentTable(ByVal documentType As String) As String
        Select Case UCase(documentType)
            Case GtiDocInvoice : Return "CustomerSalesMain"
            Case GtiDocQuotation : Return "QuoteMain"
            Case GtiDocProforma : Return "ProformaMain"
            Case GtiDocCreditNote : Return "CreditNotesMain"
        End Select
        Return "Documents"
    End Function

    ''' <summary>Writes a line to the activity log when a document was created or changed ('before' is its total before the change).</summary>
    Public Sub GtiLogDocumentSaved(ByVal documentType As String, ByVal documentNumber As Long, ByVal before As Double?,
                                   Optional ByVal createdOrChanged As Boolean = False)
        Try
            Dim after As Double? = GtiDocumentTotal(documentType, documentNumber)
            If Not after.HasValue Then Exit Sub
            Dim word As String = DocumentWord(documentType) & " " & documentNumber
            If createdOrChanged Then
                ' The screen does not tell whether the document is new or was edited.
                GtiLogActivity(DocumentTable(documentType), word & " saved, total " & GtiMoney(after.Value))
            ElseIf before.HasValue Then
                GtiLogActivity(DocumentTable(documentType), word & " changed: total " & GtiMoney(before.Value) & " -> " & GtiMoney(after.Value))
            Else
                GtiLogActivity(DocumentTable(documentType), word & " created, total " & GtiMoney(after.Value))
            End If
        Catch ex As Exception
        End Try
    End Sub

    Public Sub GtiLogDocumentDeleted(ByVal documentType As String, ByVal documentNumber As Long, ByVal before As Double?)
        Try
            If GtiDocumentTotal(documentType, documentNumber).HasValue Then Exit Sub    ' still there: nothing was deleted
            GtiLogActivity(DocumentTable(documentType), DocumentWord(documentType) & " " & documentNumber & " deleted" _
                & If(before.HasValue, " (total was " & GtiMoney(before.Value) & ")", ""))
        Catch ex As Exception
        End Try
    End Sub

#End Region

#Region "Customer documents"

    Private Class DocumentLine
        Public Description As String
        Public Quantity As Double
        Public UnitPrice As Double
        Public Discount As Double
        Public Tax As Double
        Public Total As Double
        ''' <summary>Quotations: labour for this line, next to the material price.</summary>
        Public LabourQty As Double
        Public LabourRate As Double
        ''' <summary>A line without price and total: a heading or comment between the items.</summary>
        Public TextOnly As Boolean
    End Class

    Private Class DocumentData
        Public Type As String
        Public Number As Long
        Public Title As String
        Public Party As New List(Of String)
        Public Details As New List(Of String())
        Public Lines As New List(Of DocumentLine)
        Public Notes As String = ""
        ''' <summary>Quotations: P&amp;G (preliminaries and general) as a percentage of the subtotal.</summary>
        Public PgPercent As Double
        ''' <summary>Pictures that belong to the story of the document, printed under the notes.</summary>
        Public Pictures As New List(Of GtiDocumentPictures.GtiDocumentPicture)
        Public VatRate As Double
        Public Currency As String
        Public Rate As Double = 1
        Public EmailTo As String = ""
        Public CustomerName As String = ""
        Public Found As Boolean
    End Class

    Private Function DocumentTitle(ByVal documentType As String) As String
        Select Case UCase(documentType)
            Case GtiDocInvoice : Return "TAX INVOICE"
            Case GtiDocQuotation : Return "QUOTATION"
            Case GtiDocProforma : Return "PRO FORMA INVOICE"
            Case GtiDocCreditNote : Return "CREDIT NOTE"
        End Select
        Return Nothing
    End Function

    Private Function DocumentWord(ByVal documentType As String) As String
        Select Case UCase(documentType)
            Case GtiDocInvoice : Return "Invoice"
            Case GtiDocQuotation : Return "Quotation"
            Case GtiDocProforma : Return "Pro forma"
            Case GtiDocCreditNote : Return "Credit note"
        End Select
        Return "Document"
    End Function

    ''' <summary>The print job of a customer document, or Nothing when the type has no new layout or the document does not exist.</summary>
    Public Function GtiDocumentJob(ByVal documentNumber As Long, ByVal documentType As String) As GtiPrintJob
        Dim type As String = UCase(Trim(documentType & ""))
        If DocumentTitle(type) Is Nothing Then Return Nothing
        Dim first As DocumentData = LoadDocument(documentNumber, type)
        If Not first.Found Then Return Nothing

        Dim job As New GtiPrintJob()
        job.Name = DocumentWord(type) & " " & documentNumber
        job.EmailTo = first.EmailTo
        job.CustomerName = first.CustomerName
        job.CurrencyType = type
        job.DocumentNumber = documentNumber
        job.AttachType = type
        job.AttachKey = documentNumber.ToString()
        If GtiDocumentHasPictures(type) Then job.PictureType = type
        job.CreatePrinter = Function() As GtiPagePrinter
                                Dim data As DocumentData = LoadDocument(documentNumber, type)
                                Dim printer As New GtiPagePrinter()
                                printer.Title = data.Title
                                printer.Number = "No. " & documentNumber
                                printer.DocumentName = job.Name
                                printer.Build = Sub(p As GtiPagePrinter, g As Graphics) BuildDocument(p, g, data)
                                Return printer
                            End Function
        Return job
    End Function

    Private Sub AddIf(ByVal list As List(Of String), ByVal value As String, Optional ByVal prefix As String = "")
        If Trim(value & "") <> "" Then list.Add(prefix & Trim(value))
    End Sub

    Private Function LoadDocument(ByVal number As Long, ByVal type As String) As DocumentData
        Dim data As New DocumentData() With {.Type = type, .Number = number, .Title = DocumentTitle(type)}
        Dim inclusive As Boolean = UCase(Trim(strTaxComputationType & "")) = "INCLUSIVE"
        Dim lines As DataTable = Nothing
        data.VatRate = dblSalesTaxRate

        Select Case type
            Case GtiDocInvoice
                Dim main As DataTable = GtiTable("SELECT m.*, c.AccountName, c.Address1, c.Address2, c.Address3, c.Address4, c.PhoneNumber, c.Cellphone, " _
                    & "c.VatNumber, c.BPNumber, c.EmailAddress, c.PaymentDueIn FROM CustomerSalesMain m LEFT JOIN Customers c ON c.AccountNumber = m.CustomerId " _
                    & "WHERE m.InvoiceNumber = ?", CInt(number))
                If main.Rows.Count = 0 Then Return data
                Dim row As DataRow = main.Rows(0)
                FillParty(data, row, "AccountName", "PhoneNumber", "VatNumber")
                data.Details.Add(New String() {"Date", GtiDateText(row("TransDate"))})
                data.Details.Add(New String() {"Account", GtiText(row, "CustomerId")})
                If GtiText(row, "OrderNumber") <> "" Then data.Details.Add(New String() {"Your order no.", GtiText(row, "OrderNumber")})
                If GtiText(row, "SalesRep") <> "" Then data.Details.Add(New String() {"Sales person", GtiText(row, "SalesRep")})
                Dim project As Integer = CInt(GtiNumber(row("ProjectNumber")))
                If project > 0 Then data.Details.Add(New String() {"Project", GtiProjectCaption(project)})
                Dim dueDays As Integer = CInt(GtiNumber(row("PaymentDueIn")))
                Dim invoiceDate As Date? = GtiToDate(row("TransDate"))
                If dueDays > 0 AndAlso invoiceDate.HasValue Then data.Details.Add(New String() {"Payment due", invoiceDate.Value.AddDays(dueDays).ToString("dd-MM-yyyy")})
                data.Notes = GtiText(row, "Notes")
                If GtiNumber(row("VatRate")) > 0 Then data.VatRate = GtiNumber(row("VatRate"))
                lines = GtiTable("SELECT Description, Quantity, SalesPrice AS Price, DiscountAllowed AS Discount, Taxes AS Tax FROM CustomerSales " _
                    & "WHERE InvoiceNumber = ? ORDER BY TransactionId", CInt(number))

            Case GtiDocQuotation, GtiDocProforma
                Dim mainTable As String = If(type = GtiDocQuotation, "QuoteMain", "ProformaMain")
                Dim detailTable As String = If(type = GtiDocQuotation, "QuoteDetails", "ProformaDetails")
                Dim main As DataTable = GtiTable("SELECT * FROM " & mainTable & " WHERE ReferenceNumber = ?", CInt(number))
                If main.Rows.Count = 0 Then Return data
                Dim row As DataRow = main.Rows(0)
                FillParty(data, row, "CustomerName", "ContactNumber", "TaxNumber")
                ' Quotations keep their own copy of the customer; the company registration number comes from the account.
                If GtiText(row, "CustomerAccountNumber") <> "" Then
                    AddIf(data.Party, Convert.ToString(GtiScalar("SELECT BPNumber FROM Customers WHERE AccountNumber = ?", GtiText(row, "CustomerAccountNumber"))), "CK No: ")
                End If
                data.Details.Add(New String() {"Date", GtiDateText(row("TransDate"))})
                If GtiText(row, "CustomerAccountNumber") <> "" Then data.Details.Add(New String() {"Account", GtiText(row, "CustomerAccountNumber")})
                If GtiText(row, "SalesAgent") <> "" Then data.Details.Add(New String() {"Sales person", GtiText(row, "SalesAgent")})
                data.Notes = GtiText(row, "Terms")
                If GtiNumber(row("VatRate")) > 0 Then data.VatRate = GtiNumber(row("VatRate"))
                lines = GtiTable("SELECT Description, Quantity, UnitPrice AS Price, Discount, Tax FROM " & detailTable _
                    & " WHERE ReferenceNumber = ? ORDER BY TransactionId", CInt(number))

            Case GtiDocCreditNote
                Dim main As DataTable = GtiTable("SELECT m.*, c.AccountName, c.Address1, c.Address2, c.Address3, c.Address4, c.PhoneNumber, c.Cellphone, " _
                    & "c.VatNumber, c.BPNumber, c.EmailAddress FROM CreditNotesMain m LEFT JOIN Customers c ON c.AccountNumber = m.AccountId " _
                    & "WHERE m.NoteNumber = ?", CInt(number))
                If main.Rows.Count = 0 Then Return data
                Dim row As DataRow = main.Rows(0)
                FillParty(data, row, "AccountName", "PhoneNumber", "VatNumber")
                data.Details.Add(New String() {"Date", GtiDateText(row("TransDate"))})
                data.Details.Add(New String() {"Account", GtiText(row, "AccountId")})
                If GtiNumber(row("OriginalDocumentNo")) > 0 Then data.Details.Add(New String() {"For invoice", CLng(GtiNumber(row("OriginalDocumentNo"))).ToString()})
                data.Notes = GtiText(row, "Notes")
                If GtiNumber(row("VatRate")) > 0 Then data.VatRate = GtiNumber(row("VatRate"))
                lines = GtiTable("SELECT Description, Quantity, UnitPrice AS Price, 0 AS Discount, Taxes AS Tax FROM CreditNoteEntries " _
                    & "WHERE NoteNumber = ? ORDER BY TransactionId", CInt(number))
        End Select

        data.Found = True
        If GtiDocumentHasPictures(type) Then
            Try
                data.Pictures = GtiLoadDocumentPictures(type, number)
            Catch ex As Exception
                ' A document is never held back by its pictures.
            End Try
        End If
        GtiGetDocumentCurrency(type, number, data.Currency, data.Rate)
        If data.Currency <> GtiBaseCurrency() Then data.Details.Add(New String() {"Currency", data.Currency})

        Dim labour As New Dictionary(Of Integer, Double())
        If type = GtiDocQuotation Then
            labour = GtiQuoteLabourLines(number)
            data.PgPercent = GtiQuotePgPercent(number)
        End If
        Dim position As Integer = -1
        For Each row As DataRow In lines.Rows
            position += 1
            Dim line As New DocumentLine()
            If labour.ContainsKey(position) Then
                line.LabourQty = labour(position)(0)
                line.LabourRate = labour(position)(1)
            End If
            line.Description = Trim(Convert.ToString(row("Description")))
            line.Quantity = GtiNumber(row("Quantity"))
            Dim price As Double = GtiNumber(row("Price"))
            line.Discount = GtiNumber(row("Discount"))
            line.Tax = GtiNumber(row("Tax"))
            ' Same sums as the standard layout: with tax-inclusive prices the tax is taken out of the unit price.
            If inclusive AndAlso line.Quantity <> 0 Then price -= line.Tax / line.Quantity
            line.UnitPrice = price
            line.Total = price * line.Quantity - line.Discount + line.Tax
            line.TextOnly = Math.Abs(price) < 0.000001 AndAlso Math.Abs(line.Tax) < 0.000001 AndAlso Math.Abs(line.Discount) < 0.000001 _
                AndAlso Math.Abs(line.LabourQty * line.LabourRate) < 0.000001
            If line.Description = "" AndAlso line.TextOnly Then Continue For
            data.Lines.Add(line)
        Next
        Return data
    End Function

    Private Sub FillParty(ByVal data As DocumentData, ByVal row As DataRow, ByVal nameColumn As String, ByVal phoneColumn As String, ByVal vatColumn As String)
        data.CustomerName = GtiText(row, nameColumn)
        data.EmailTo = GtiText(row, "EmailAddress")
        data.Party.Add(data.CustomerName)
        For Each column As String In New String() {"Address1", "Address2", "Address3", "Address4"}
            AddIf(data.Party, GtiText(row, column))
        Next
        Dim phone As String = Trim(GtiText(row, phoneColumn) & " " & GtiText(row, "Cellphone"))
        AddIf(data.Party, phone, "Tel: ")
        AddIf(data.Party, GtiText(row, vatColumn), "VAT No: ")
        ' The customer's company registration (CK) number: "Company Reg. No." on the customer's record.
        If row.Table.Columns.Contains("BPNumber") Then AddIf(data.Party, GtiText(row, "BPNumber"), "CK No: ")
    End Sub

    Private Sub BuildDocument(ByVal p As GtiPagePrinter, ByVal g As Graphics, ByVal data As DocumentData)
        Dim rate As Double = If(data.Rate > 0, data.Rate, 1)
        Dim foreign As Boolean = data.Currency <> GtiBaseCurrency()
        Dim caption As String = If(data.Type = GtiDocQuotation, "QUOTATION FOR", If(data.Type = GtiDocCreditNote, "CREDIT TO", "INVOICE TO"))
        p.AddPartyAndDetails(g, caption, data.Party, data.Details)

        Dim hasDiscount As Boolean = False
        For Each line As DocumentLine In data.Lines
            If Math.Abs(line.Discount) > 0.004 Then hasDiscount = True
        Next
        Dim hasLabour As Boolean = False
        For Each line As DocumentLine In data.Lines
            If Math.Abs(line.LabourQty * line.LabourRate) > 0.004 Then hasLabour = True
        Next
        Dim headers As String()
        Dim widths As Single()
        Dim right As Boolean()
        If hasLabour AndAlso hasDiscount Then
            headers = New String() {"Description", "Qty", "Unit price", "Discount", "Material", "Lab. qty", "Lab. rate", "Labour"}
            widths = New Single() {0.22F, 0.07F, 0.12F, 0.1F, 0.13F, 0.1F, 0.12F, 0.14F}
            right = New Boolean() {False, True, True, True, True, True, True, True}
        ElseIf hasLabour Then
            headers = New String() {"Description", "Qty", "Unit price", "Material", "Lab. qty", "Lab. rate", "Labour"}
            widths = New Single() {0.3F, 0.07F, 0.13F, 0.14F, 0.1F, 0.12F, 0.14F}
            right = New Boolean() {False, True, True, True, True, True, True}
        ElseIf hasDiscount Then
            headers = New String() {"Description", "Qty", "Unit price", "Discount", "VAT", "Total"}
            widths = New Single() {0.4F, 0.08F, 0.14F, 0.11F, 0.12F, 0.15F}
            right = New Boolean() {False, True, True, True, True, True}
        Else
            headers = New String() {"Description", "Qty", "Unit price", "VAT", "Total"}
            widths = New Single() {0.47F, 0.08F, 0.15F, 0.13F, 0.17F}
            right = New Boolean() {False, True, True, True, True}
        End If
        Dim table As GtiPagePrinter.Table = p.BeginTable(g, headers, widths, right)

        Dim gross As Double = 0
        Dim discount As Double = 0
        Dim tax As Double = 0
        Dim total As Double = 0
        Dim labourTotal As Double = 0
        For Each line As DocumentLine In data.Lines
            Dim cells As New List(Of String)
            cells.Add(line.Description)
            If line.TextOnly Then
                For i As Integer = 2 To headers.Length
                    cells.Add("")
                Next
            ElseIf hasLabour Then
                ' Material and labour side by side on the line.
                Dim material As Double = line.UnitPrice * line.Quantity
                Dim lineLabour As Double = Math.Round(line.LabourQty * line.LabourRate, 2)
                Dim hasMaterial As Boolean = Math.Abs(material) > 0.004 OrElse Math.Abs(line.Discount) > 0.004
                cells.Add(If(hasMaterial, line.Quantity.ToString("#,##0.##"), ""))
                cells.Add(If(hasMaterial, GtiMoney(line.UnitPrice / rate), ""))
                If hasDiscount Then cells.Add(If(Math.Abs(line.Discount) > 0.004, GtiMoney(line.Discount / rate), ""))
                cells.Add(If(hasMaterial, GtiMoney(material / rate), ""))
                If Math.Abs(lineLabour) > 0.004 Then
                    cells.Add(line.LabourQty.ToString("#,##0.##"))
                    cells.Add(GtiMoney(line.LabourRate / rate))
                    cells.Add(GtiMoney(lineLabour / rate))
                Else
                    cells.AddRange(New String() {"", "", ""})
                End If
                labourTotal += Math.Round(lineLabour / rate, 2)
                gross += Math.Round(material / rate, 2)
                discount += Math.Round(line.Discount / rate, 2)
                tax += Math.Round(line.Tax / rate, 2)
                total += Math.Round(line.Total / rate, 2)
            Else
                cells.Add(line.Quantity.ToString("#,##0.##"))
                cells.Add(GtiMoney(line.UnitPrice / rate))
                If hasDiscount Then cells.Add(GtiMoney(line.Discount / rate))
                cells.Add(GtiMoney(line.Tax / rate))
                cells.Add(GtiMoney(line.Total / rate))
                gross += Math.Round(line.UnitPrice * line.Quantity / rate, 2)
                discount += Math.Round(line.Discount / rate, 2)
                tax += Math.Round(line.Tax / rate, 2)
                total += Math.Round(line.Total / rate, 2)
            End If
            p.AddRow(g, table, cells.ToArray())
        Next
        p.AddSpace(6)

        Dim totals As New List(Of String())
        If hasLabour OrElse data.PgPercent > 0 Then
            ' Quotation with labour or P&G: materials, labour, the subtotal of both, P&G on that subtotal, then VAT on everything.
            Dim sums As GtiQuoteExtras.GtiQuoteTotals = GtiQuoteSums(gross, discount, tax, labourTotal, data.PgPercent, data.VatRate)
            If hasLabour Then
                totals.Add(New String() {"Materials", GtiMoney(gross)})
                totals.Add(New String() {"Labour", GtiMoney(sums.Labour)})
            End If
            If hasDiscount Then totals.Add(New String() {"Less discount", GtiMoney(discount)})
            totals.Add(New String() {"Subtotal", GtiMoney(sums.Subtotal)})
            If sums.PgPercent > 0 Then totals.Add(New String() {"P&G (" & sums.PgPercent.ToString("0.##") & "%)", GtiMoney(sums.Pg)})
            tax = sums.Vat
            total = sums.Total
        Else
            totals.Add(New String() {"Subtotal", GtiMoney(gross)})
            If hasDiscount Then totals.Add(New String() {"Less discount", GtiMoney(discount)})
        End If
        totals.Add(New String() {If(Math.Abs(tax) < 0.005 OrElse data.VatRate <= 0, "VAT", "VAT (" & data.VatRate.ToString("0.##") & "%)"), GtiMoney(tax)})
        totals.Add(New String() {If(data.Type = GtiDocCreditNote, "TOTAL CREDIT", "TOTAL") & " (" & data.Currency & ")", GtiMoney(total, data.Currency)})
        Dim leftText As String = ""
        If foreign Then
            leftText = "All amounts are in " & data.Currency & "." & vbCrLf & "Exchange rate: 1 " & data.Currency & " = " & GtiMoney(rate, GtiBaseCurrency()) & "."
        End If
        Dim paymentFollows As Boolean = data.Type = GtiDocInvoice OrElse data.Type = GtiDocProforma
        p.AddTotals(g, totals, leftText, paymentFollows)

        If paymentFollows Then
            Dim reference As String = If(data.Type = GtiDocInvoice, "INV ", "PF ") & data.Number
            AddPaymentBlock(p, g, reference, total, data.Currency)
        End If

        p.AddText(g, If(data.Type = GtiDocQuotation OrElse data.Type = GtiDocProforma, "TERMS AND NOTES", "NOTES"), data.Notes)
        If data.Pictures.Count > 0 Then
            Dim images As New List(Of Image)
            Dim captions As New List(Of String)
            For Each item As GtiDocumentPictures.GtiDocumentPicture In data.Pictures
                Dim picture As Image = p.Keep(GtiImageFromBytes(item.Bytes))
                If picture Is Nothing Then Continue For
                images.Add(picture)
                captions.Add(item.Caption)
            Next
            p.AddPictures(g, If(Trim(data.Notes & "") = "", "PICTURES", ""), images, captions)
        End If
        Dim standard As String = GtiSetting("Note" & data.Type.Replace(" ", ""), "")
        If Trim(standard) <> "" Then p.AddText(g, "", standard)
    End Sub

    ''' <summary>The bank details and the payment QR code, as set under Documents and Branding.</summary>
    Private Sub AddPaymentBlock(ByVal p As GtiPagePrinter, ByVal g As Graphics, ByVal reference As String, ByVal amount As Double, ByVal currency As String)
        Dim bank As GtiBankDetails = GtiBank()
        Dim lines As New List(Of String())
        If Not bank.IsEmpty AndAlso GtiSettingOn("PrintBank", True) Then
            If bank.BankName <> "" Then lines.Add(New String() {"Bank", bank.BankName})
            If bank.AccountName <> "" Then lines.Add(New String() {"Account name", bank.AccountName})
            If bank.AccountNumber <> "" Then lines.Add(New String() {"Account number", bank.AccountNumber})
            If bank.BranchCode <> "" Then lines.Add(New String() {"Branch code", bank.BranchCode})
            If bank.AccountType <> "" Then lines.Add(New String() {"Account type", bank.AccountType})
            If bank.SwiftCode <> "" Then lines.Add(New String() {"SWIFT code", bank.SwiftCode})
            lines.Add(New String() {"Reference", reference})
        End If
        Dim qr As Image = Nothing
        If GtiSettingOn("PrintQr", True) AndAlso amount > 0.004 AndAlso Not bank.IsEmpty Then qr = GtiQrImage(GtiQrText(reference, amount, currency))
        p.AddPayment(g, lines, qr, "Scan for payment details")
    End Sub

#End Region

#Region "Customer statement"

    ''' <summary>One open item (invoice) of a customer on the statement date.</summary>
    Public Class GtiOpenItem
        Public InvoiceDate As Date
        Public Reference As String
        Public Amount As Double
        Public Settled As Double
        Public ReadOnly Property Outstanding As Double
            Get
                Return Amount - Settled
            End Get
        End Property
    End Class

    ''' <summary>The figures of a customer account for a statement.</summary>
    Public Class GtiStatementData
        Public Account As String
        Public Customer As DataRow
        Public FromDate As Date
        Public ToDate As Date
        Public Opening As Double
        Public Closing As Double
        Public Transactions As DataTable
        Public OpenItems As New List(Of GtiOpenItem)
        ''' <summary>Payments and credits that are not matched to an invoice.</summary>
        Public Unallocated As Double
        ''' <summary>Current (0-30 days), 31-60, 61-90 and over 90 days.</summary>
        Public Ageing As Double() = {0, 0, 0, 0}
    End Class

    ''' <summary>Balance of a customer account on a date (all transactions up to and including that day).</summary>
    Public Function GtiCustomerBalance(ByVal account As String, ByVal onDate As Date) As Double
        Return GtiNumber(GtiScalar("SELECT SUM(Amount) FROM CustomerTransactions WHERE AccountNumber = ? AND TransactionDate < ?",
            account, onDate.Date.AddDays(1).ToString("yyyy-MM-dd")))
    End Function

    Public Function GtiLoadStatement(ByVal account As String, ByVal fromDate As Date, ByVal toDate As Date) As GtiStatementData
        Dim data As New GtiStatementData() With {.Account = account, .FromDate = fromDate.Date, .ToDate = toDate.Date}
        Dim customers As DataTable = GtiTable("SELECT * FROM Customers WHERE AccountNumber = ?", account)
        If customers.Rows.Count > 0 Then data.Customer = customers.Rows(0)
        Dim fromText As String = data.FromDate.ToString("yyyy-MM-dd")
        Dim endText As String = data.ToDate.AddDays(1).ToString("yyyy-MM-dd")
        data.Opening = GtiNumber(GtiScalar("SELECT SUM(Amount) FROM CustomerTransactions WHERE AccountNumber = ? AND TransactionDate < ?", account, fromText))
        data.Transactions = GtiTable("SELECT TransactionDate, TransactionType, Description, ReferenceNumber, DocumentNumber, Amount FROM CustomerTransactions " _
            & "WHERE AccountNumber = ? AND TransactionDate >= ? AND TransactionDate < ? ORDER BY TransactionDate, TransactionId", account, fromText, endText)
        data.Closing = data.Opening
        For Each row As DataRow In data.Transactions.Rows
            data.Closing += GtiNumber(row("Amount"))
        Next

        ' Open items on the statement date: every invoice less the payments and credit notes that carry its number.
        Dim all As DataTable = GtiTable("SELECT TransactionDate, TransactionType, ReferenceNumber, Amount FROM CustomerTransactions " _
            & "WHERE AccountNumber = ? AND TransactionDate < ? ORDER BY TransactionDate, TransactionId", account, endText)
        Dim byReference As New Dictionary(Of String, GtiOpenItem)(StringComparer.OrdinalIgnoreCase)
        For Each row As DataRow In all.Rows
            If UCase(Trim(Convert.ToString(row("TransactionType")))) <> "INVOICE" Then Continue For
            Dim reference As String = Trim(Convert.ToString(row("ReferenceNumber")))
            Dim item As GtiOpenItem = Nothing
            If Not byReference.TryGetValue(reference, item) Then
                item = New GtiOpenItem() With {.Reference = reference, .InvoiceDate = CDate(row("TransactionDate"))}
                byReference(reference) = item
                data.OpenItems.Add(item)
            End If
            item.Amount += GtiNumber(row("Amount"))
        Next
        For Each row As DataRow In all.Rows
            If UCase(Trim(Convert.ToString(row("TransactionType")))) = "INVOICE" Then Continue For
            Dim reference As String = Trim(Convert.ToString(row("ReferenceNumber")))
            Dim item As GtiOpenItem = Nothing
            If reference <> "" AndAlso byReference.TryGetValue(reference, item) Then
                item.Settled -= GtiNumber(row("Amount"))
            Else
                data.Unallocated -= GtiNumber(row("Amount"))
            End If
        Next
        ' An invoice that was credited or paid for more than its amount counts as unallocated credit.
        For i As Integer = data.OpenItems.Count - 1 To 0 Step -1
            Dim item As GtiOpenItem = data.OpenItems(i)
            If Math.Abs(item.Outstanding) < 0.005 Then
                data.OpenItems.RemoveAt(i)
            ElseIf item.Outstanding < 0 Then
                data.Unallocated -= item.Outstanding
                data.OpenItems.RemoveAt(i)
            End If
        Next

        ' Ageing: unallocated credit is taken off the oldest invoices first.
        Dim credit As Double = data.Unallocated
        For Each item As GtiOpenItem In data.OpenItems
            Dim open As Double = item.Outstanding
            If credit > 0 Then
                Dim used As Double = Math.Min(credit, open)
                open -= used
                credit -= used
            End If
            Dim days As Integer = CInt((data.ToDate - item.InvoiceDate.Date).TotalDays)
            Dim bucket As Integer = If(days <= 30, 0, If(days <= 60, 1, If(days <= 90, 2, 3)))
            data.Ageing(bucket) += open
        Next
        data.Ageing(0) -= credit    ' credit that is left over (the customer has paid in advance)
        Return data
    End Function

    ''' <summary>The print job of a customer statement: all transactions of the period, or only the unpaid invoices.</summary>
    Public Function GtiStatementJob(ByVal account As String, ByVal fromDate As Date, ByVal toDate As Date, ByVal unpaidOnly As Boolean) As GtiPrintJob
        Dim first As GtiStatementData = GtiLoadStatement(account, fromDate, toDate)
        If first.Customer Is Nothing Then Return Nothing
        Dim job As New GtiPrintJob()
        job.CustomerName = GtiText(first.Customer, "AccountName")
        job.Name = "Statement " & account & " " & toDate.ToString("yyyy-MM-dd")
        job.EmailTo = GtiText(first.Customer, "EmailAddress")
        job.AttachType = "CUSTOMER"
        job.AttachKey = account
        job.CreatePrinter = Function() As GtiPagePrinter
                                Dim data As GtiStatementData = GtiLoadStatement(account, fromDate, toDate)
                                Dim printer As New GtiPagePrinter()
                                printer.Title = If(unpaidOnly, "STATEMENT OF UNPAID INVOICES", "STATEMENT")
                                printer.Number = "Account " & account
                                printer.DocumentName = job.Name
                                printer.Build = Sub(p As GtiPagePrinter, g As Graphics) BuildStatement(p, g, data, unpaidOnly)
                                Return printer
                            End Function
        Return job
    End Function

    Private Function TransactionWord(ByVal row As DataRow) As String
        Select Case UCase(Trim(Convert.ToString(row("TransactionType"))))
            Case "INVOICE" : Return "Invoice"
            Case "PAYMENT" : Return "Payment received"
            Case "CREDIT NOTE" : Return "Credit note"
        End Select
        Dim text As String = Trim(Convert.ToString(row("Description")))
        If text = "" Then text = Trim(Convert.ToString(row("TransactionType")))
        Return text
    End Function

    Private Function TransactionReference(ByVal row As DataRow) As String
        Dim reference As String = Trim(Convert.ToString(row("ReferenceNumber")))
        Select Case UCase(Trim(Convert.ToString(row("TransactionType"))))
            Case "INVOICE" : Return reference
            Case "CREDIT NOTE"
                Dim note As Long = CLng(GtiNumber(row("DocumentNumber")))
                Return If(note > 0, "CN " & note, "") & If(reference <> "", If(note > 0, " / ", "") & "inv " & reference, "")
            Case Else
                Return If(reference <> "", "inv " & reference, "")
        End Select
    End Function

    Private Sub BuildStatement(ByVal p As GtiPagePrinter, ByVal g As Graphics, ByVal data As GtiStatementData, ByVal unpaidOnly As Boolean)
        Dim currency As String = GtiBaseCurrency()
        Dim party As New List(Of String)
        party.Add(GtiText(data.Customer, "AccountName"))
        For Each column As String In New String() {"Address1", "Address2", "Address3", "Address4"}
            AddIf(party, GtiText(data.Customer, column))
        Next
        AddIf(party, GtiText(data.Customer, "VatNumber"), "VAT No: ")
        AddIf(party, GtiText(data.Customer, "BPNumber"), "CK No: ")
        Dim details As New List(Of String())
        details.Add(New String() {"Statement date", data.ToDate.ToString("dd-MM-yyyy")})
        If Not unpaidOnly Then details.Add(New String() {"Period", data.FromDate.ToString("dd-MM-yyyy") & " to " & data.ToDate.ToString("dd-MM-yyyy")})
        details.Add(New String() {"Account", data.Account})
        Dim dueDays As Integer = CInt(GtiNumber(data.Customer("PaymentDueIn")))
        If dueDays > 0 Then details.Add(New String() {"Payment terms", dueDays & " days"})
        p.AddPartyAndDetails(g, "STATEMENT FOR", party, details)

        If unpaidOnly Then
            Dim table As GtiPagePrinter.Table = p.BeginTable(g, New String() {"Date", "Invoice", "Days", "Invoice amount", "Paid / credited", "Outstanding"},
                New Single() {0.14F, 0.2F, 0.1F, 0.19F, 0.18F, 0.19F}, New Boolean() {False, False, True, True, True, True})
            For Each item As GtiOpenItem In data.OpenItems
                p.AddRow(g, table, New String() {item.InvoiceDate.ToString("dd-MM-yyyy"), item.Reference,
                    CInt((data.ToDate - item.InvoiceDate.Date).TotalDays).ToString(), GtiMoney(item.Amount), GtiMoney(item.Settled), GtiMoney(item.Outstanding)})
            Next
            If data.OpenItems.Count = 0 Then p.AddRow(g, table, New String() {"", "No unpaid invoices", "", "", "", ""})
            If Math.Abs(data.Unallocated) > 0.004 Then
                p.AddRow(g, table, New String() {"", "Payments and credits not matched to an invoice", "", "", "", GtiMoney(-data.Unallocated)})
            End If
            p.AddRow(g, table, New String() {"", "Total outstanding", "", "", "", GtiMoney(data.Closing)}, True)
        Else
            Dim table As GtiPagePrinter.Table = p.BeginTable(g, New String() {"Date", "Description", "Reference", "Debit", "Credit", "Balance"},
                New Single() {0.13F, 0.25F, 0.2F, 0.14F, 0.14F, 0.14F}, New Boolean() {False, False, False, True, True, True})
            Dim balance As Double = data.Opening
            p.AddRow(g, table, New String() {data.FromDate.ToString("dd-MM-yyyy"), "Opening balance", "", "", "", GtiMoney(balance)}, True)
            Dim debits As Double = 0
            Dim credits As Double = 0
            For Each row As DataRow In data.Transactions.Rows
                Dim amount As Double = GtiNumber(row("Amount"))
                If Math.Abs(amount) < 0.005 Then Continue For
                balance += amount
                If amount > 0 Then debits += amount Else credits -= amount
                p.AddRow(g, table, New String() {GtiDateText(row("TransactionDate")), TransactionWord(row), TransactionReference(row),
                    If(amount > 0, GtiMoney(amount), ""), If(amount < 0, GtiMoney(-amount), ""), GtiMoney(balance)})
            Next
            p.AddRow(g, table, New String() {data.ToDate.ToString("dd-MM-yyyy"), "Closing balance", "", GtiMoney(debits), GtiMoney(credits), GtiMoney(data.Closing)}, True)
        End If
        p.AddSpace(10)

        p.AddBoxes(New String() {"CURRENT (0-30 DAYS)", "31-60 DAYS", "61-90 DAYS", "OVER 90 DAYS", "TOTAL DUE (" & currency & ")"},
            New String() {GtiMoney(data.Ageing(0)), GtiMoney(data.Ageing(1)), GtiMoney(data.Ageing(2)), GtiMoney(data.Ageing(3)), GtiMoney(data.Closing, currency)}, True)
        AddPaymentBlock(p, g, data.Account, data.Closing, currency)
        Dim standard As String = GtiSetting("NoteSTATEMENT", "")
        If Trim(standard) <> "" Then p.AddText(g, "", standard)
    End Sub

#End Region

End Module
