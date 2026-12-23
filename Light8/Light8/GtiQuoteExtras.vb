Imports CommonLibrary.Commons

''' <summary>
''' Additions to quotations: labour (quantity and rate) next to the material price on every line, and a
''' P&amp;G line (preliminaries and general) that is a percentage of the subtotal. They are kept in their own
''' tables, because the quotation screen deletes and re-inserts the lines of a quote when it is saved.
''' </summary>
Module GtiQuoteExtras

    ''' <summary>The sums of a quotation with labour and P&amp;G.</summary>
    Public Class GtiQuoteTotals
        Public Materials As Double        ' before discount, without VAT
        Public Discount As Double
        Public Labour As Double
        Public Subtotal As Double         ' materials - discount + labour
        Public PgPercent As Double
        Public Pg As Double
        Public Vat As Double              ' on everything
        Public Total As Double
        ''' <summary>VAT on labour and P&amp;G only.</summary>
        Public ExtraVat As Double
        Public ReadOnly Property HasExtras As Boolean
            Get
                Return Math.Abs(Labour) > 0.004 OrElse Math.Abs(Pg) > 0.004
            End Get
        End Property
    End Class

    Public Sub GtiEnsureQuoteExtraSchema()
        If Not GtiTableExists("GtiQuoteLabour") Then
            GtiExecute("CREATE TABLE GtiQuoteLabour (" _
                & "QuoteNumber INT NOT NULL, " _
                & "LineIndex INT NOT NULL, " _
                & "LabourQty FLOAT NOT NULL DEFAULT 0, " _
                & "LabourRate FLOAT NOT NULL DEFAULT 0, " _
                & "CONSTRAINT PK_GtiQuoteLabour PRIMARY KEY (QuoteNumber, LineIndex))")
        End If
        If Not GtiTableExists("GtiQuoteExtras") Then
            GtiExecute("CREATE TABLE GtiQuoteExtras (" _
                & "QuoteNumber INT NOT NULL PRIMARY KEY, " _
                & "PgPercent FLOAT NOT NULL DEFAULT 0, " _
                & "ChangedOn DATETIME NOT NULL DEFAULT GETDATE(), " _
                & "ChangedBy NVARCHAR(100) NOT NULL DEFAULT '')")
        End If
    End Sub

    ''' <summary>
    ''' The sums of a quote. Labour and P&amp;G carry VAT at the same rate as the items of the quote: a quote without VAT
    ''' on its items has no VAT on labour either. A quote with labour only uses the VAT rate of the quote.
    ''' </summary>
    Public Function GtiQuoteSums(ByVal materials As Double, ByVal discount As Double, ByVal materialsVat As Double, ByVal labour As Double,
                                 ByVal pgPercent As Double, ByVal vatRatePercent As Double) As GtiQuoteTotals
        Dim t As New GtiQuoteTotals()
        t.Materials = materials
        t.Discount = discount
        t.Labour = Math.Round(labour, 2)
        t.Subtotal = Math.Round(materials - discount + t.Labour, 2)
        t.PgPercent = Math.Max(0, pgPercent)
        t.Pg = Cents(t.Subtotal * t.PgPercent / 100)
        Dim net As Double = materials - discount
        Dim rate As Double = If(Math.Abs(net) > 0.004, materialsVat / net, vatRatePercent / 100)
        t.ExtraVat = Cents((t.Labour + t.Pg) * rate)
        t.Vat = Math.Round(materialsVat + t.ExtraVat, 2)
        t.Total = Math.Round(t.Subtotal + t.Pg + t.Vat, 2)
        Return t
    End Function

    ' Half a cent is rounded up, also when the sum is a hair under it in binary (1881.825 is 1881.83).
    Private Function Cents(ByVal value As Double) As Double
        Return Math.Round(value + Math.Sign(value) * 0.0000001, 2, MidpointRounding.AwayFromZero)
    End Function

    ''' <summary>Labour of the lines of a quote: line position (0 = first saved line) with quantity and rate.</summary>
    Public Function GtiQuoteLabourLines(ByVal quoteNumber As Long) As Dictionary(Of Integer, Double())
        Dim result As New Dictionary(Of Integer, Double())
        Try
            For Each row As DataRow In GtiTable("SELECT LineIndex, LabourQty, LabourRate FROM GtiQuoteLabour WHERE QuoteNumber = ?", CInt(quoteNumber)).Rows
                result(CInt(row("LineIndex"))) = New Double() {GtiNumber(row("LabourQty")), GtiNumber(row("LabourRate"))}
            Next
        Catch ex As Exception
        End Try
        Return result
    End Function

    Public Function GtiQuotePgPercent(ByVal quoteNumber As Long) As Double
        Try
            Return GtiNumber(GtiScalar("SELECT PgPercent FROM GtiQuoteExtras WHERE QuoteNumber = ?", CInt(quoteNumber)))
        Catch ex As Exception
            Return 0
        End Try
    End Function

    ''' <summary>Replaces the labour and the P&amp;G percentage stored for a quote.</summary>
    Public Sub GtiSaveQuoteExtraData(ByVal quoteNumber As Long, ByVal labour As Dictionary(Of Integer, Double()), ByVal pgPercent As Double)
        GtiExecute("DELETE FROM GtiQuoteLabour WHERE QuoteNumber = ?", CInt(quoteNumber))
        GtiExecute("DELETE FROM GtiQuoteExtras WHERE QuoteNumber = ?", CInt(quoteNumber))
        For Each pair As KeyValuePair(Of Integer, Double()) In labour
            If Math.Abs(pair.Value(0) * pair.Value(1)) < 0.000001 Then Continue For
            GtiExecute("INSERT INTO GtiQuoteLabour (QuoteNumber, LineIndex, LabourQty, LabourRate) VALUES (?, ?, ?, ?)",
                CInt(quoteNumber), pair.Key, pair.Value(0), pair.Value(1))
        Next
        If pgPercent > 0 Then
            GtiExecute("INSERT INTO GtiQuoteExtras (QuoteNumber, PgPercent, ChangedBy) VALUES (?, ?, ?)", CInt(quoteNumber), pgPercent, strUserName & "")
        End If
    End Sub

    ''' <summary>The sums of a saved quote, read from the database.</summary>
    Public Function GtiSavedQuoteSums(ByVal quoteNumber As Long) As GtiQuoteTotals
        Dim lines As DataTable = GtiTable("SELECT ISNULL(SUM(SubTotal), 0) AS Materials, ISNULL(SUM(Discount), 0) AS Discount, ISNULL(SUM(Tax), 0) AS Tax " _
            & "FROM QuoteDetails WHERE ReferenceNumber = ?", CInt(quoteNumber))
        Dim labour As Double = 0
        For Each pair As KeyValuePair(Of Integer, Double()) In GtiQuoteLabourLines(quoteNumber)
            labour += Math.Round(pair.Value(0) * pair.Value(1), 2)
        Next
        Dim vatRate As Double = GtiNumber(GtiScalar("SELECT VatRate FROM QuoteMain WHERE ReferenceNumber = ?", CInt(quoteNumber)))
        If vatRate <= 0 Then vatRate = dblSalesTaxRate
        Return GtiQuoteSums(GtiNumber(lines.Rows(0)("Materials")), GtiNumber(lines.Rows(0)("Discount")), GtiNumber(lines.Rows(0)("Tax")), labour,
            GtiQuotePgPercent(quoteNumber), vatRate)
    End Function

End Module
