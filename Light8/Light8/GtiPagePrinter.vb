Imports System.Drawing.Drawing2D
Imports System.Drawing.Imaging
Imports System.Drawing.Printing
Imports System.IO
Imports CommonLibrary.Commons

''' <summary>
''' Lays a document out on A4 pages and sends it to the preview, a printer or a PDF file.
''' Every page carries the company letterhead, the faded watermark, the dealer logos at the bottom and
''' "page x of y". A long document simply continues on the next page, with the column headings repeated.
''' </summary>
Public Class GtiPagePrinter
    Implements IDisposable

    ''' <summary>One piece of a document: it knows its height and how to draw itself.</summary>
    Public Class Block
        Public Height As Single
        Public Draw As Action(Of Graphics, Single, Single)   ' graphics, left, top
        Public KeepWithNext As Boolean
        ''' <summary>The column headings to repeat when this line is the first of a new page.</summary>
        Public TableHeader As Block
    End Class

    Public Class Table
        Public Widths As Single()
        Public RightAligned As Boolean()
        Public Header As Block
    End Class

    ''' <summary>Large title at the top right of the first page, for example TAX INVOICE.</summary>
    Public Title As String = ""
    ''' <summary>Line under the title, for example "No. 2025030".</summary>
    Public Number As String = ""
    ''' <summary>Name for the print queue, the file and the page footer, for example "Invoice 2025030".</summary>
    Public DocumentName As String = "Document"
    ''' <summary>Fills the document with its blocks. Called once per output, with the graphics of that output for measuring.</summary>
    Public Build As Action(Of GtiPagePrinter, Graphics)
    Public Landscape As Boolean = False

    Public ReadOnly Blocks As New List(Of Block)
    Public ContentWidth As Single

    Public ReadOnly FontTitle As New Font("Arial", 16.0F, FontStyle.Bold)
    Public ReadOnly FontHeading As New Font("Arial", 10.0F, FontStyle.Bold)
    Public ReadOnly FontBold As New Font("Arial", 9.0F, FontStyle.Bold)
    Public ReadOnly FontText As New Font("Arial", 9.0F)
    Public ReadOnly FontSmall As New Font("Arial", 7.5F)
    Public ReadOnly FontSmallBold As New Font("Arial", 7.5F, FontStyle.Bold)

    Private ReadOnly pictures As New List(Of Image)
    Private logo As Image
    Private watermark As Image
    Private watermarkStrength As Integer
    Private footerLogos As List(Of Image)
    Private footerText As String = ""
    Private companyName As String = ""
    Private companyLines As String = ""
    Private brandingLoaded As Boolean

    Private pages As New List(Of List(Of Block))
    Private prepared As Boolean
    Private area As RectangleF
    Private firstHeaderHeight As Single
    Private nextHeaderHeight As Single
    Private footerHeight As Single
    Private printIndex As Integer

    ' Header measurements of the first page
    Private logoWidth As Single
    Private logoHeight As Single
    Private logoIsBanner As Boolean
    Private companyHeight As Single
    Private addressHeight As Single
    Private titleBelowLogo As Boolean
    Private logoOnRight As Boolean

#Region "Pictures"

    ''' <summary>Registers a picture that lives as long as the printer, so it is released with it.</summary>
    Public Function Keep(ByVal picture As Image) As Image
        If picture IsNot Nothing Then pictures.Add(picture)
        Return picture
    End Function

    Private Sub LoadBranding()
        If brandingLoaded Then Exit Sub
        brandingLoaded = True
        logo = Keep(GtiLogoImage())
        watermark = Keep(GtiWatermarkImage())
        watermarkStrength = GtiWatermarkStrength()
        footerLogos = GtiFooterLogos()
        For Each picture As Image In footerLogos
            Keep(picture)
        Next
        footerText = Trim(GtiSetting("FooterText", ""))

        Dim company As DataRow = GtiCompanyRow()
        companyName = GtiText(company, "CompanyName")
        If companyName = "" Then companyName = Trim(strCompanyName & "")
        Dim lines As New List(Of String)
        For Each column As String In New String() {"Address1", "Address2", "Address3", "Address4"}
            If GtiText(company, column) <> "" Then lines.Add(GtiText(company, column))
        Next
        Dim contact As New List(Of String)
        If GtiText(company, "Telephone") <> "" Then contact.Add("Tel: " & GtiText(company, "Telephone"))
        If GtiText(company, "EmailAddress") <> "" Then contact.Add("Email: " & GtiText(company, "EmailAddress"))
        If contact.Count > 0 Then lines.Add(String.Join("   ", contact.ToArray()))
        Dim legal As New List(Of String)
        If GtiText(company, "RegistrationNumber") <> "" Then legal.Add("Reg. No: " & GtiText(company, "RegistrationNumber"))
        If GtiText(company, "VatNumber") <> "" Then legal.Add("VAT No: " & GtiText(company, "VatNumber"))
        If legal.Count > 0 Then lines.Add(String.Join("   ", legal.ToArray()))
        companyLines = String.Join(vbCrLf, lines.ToArray())
    End Sub

    Public Sub Dispose() Implements IDisposable.Dispose
        For Each picture As Image In pictures
            Try
                picture.Dispose()
            Catch ex As Exception
            End Try
        Next
        pictures.Clear()
    End Sub

#End Region

#Region "Layout"

    Private Sub Prepare(ByVal g As Graphics, ByVal marginBounds As RectangleF)
        LoadBranding()
        area = marginBounds
        ContentWidth = area.Width
        Blocks.Clear()
        MeasureHeader(g)
        nextHeaderHeight = 30
        footerHeight = 20
        If footerText <> "" Then footerHeight += g.MeasureString(footerText, FontSmall, CInt(ContentWidth)).Height + 2
        If footerLogos.Count > 0 Then footerHeight += 44
        If Build IsNot Nothing Then Build(Me, g)

        pages = New List(Of List(Of Block))
        Dim page As New List(Of Block)
        pages.Add(page)
        Dim y As Single = area.Top + firstHeaderHeight
        Dim bottom As Single = area.Bottom - footerHeight
        For i As Integer = 0 To Blocks.Count - 1
            Dim block As Block = Blocks(i)
            If page.Count > 0 AndAlso y + ChainHeight(i) > bottom Then
                page = New List(Of Block)
                pages.Add(page)
                y = area.Top + nextHeaderHeight
                If block.TableHeader IsNot Nothing AndAlso block.TableHeader IsNot block Then
                    page.Add(block.TableHeader)
                    y += block.TableHeader.Height
                End If
            End If
            page.Add(block)
            y += block.Height
        Next
        prepared = True
    End Sub

    ' Height of a block together with the blocks it must stay with.
    Private Function ChainHeight(ByVal index As Integer) As Single
        Dim total As Single = 0
        Dim i As Integer = index
        Do
            total += Blocks(i).Height
            If Not Blocks(i).KeepWithNext Then Exit Do
            i += 1
        Loop While i < Blocks.Count
        Return total
    End Function

    Private Sub MeasureHeader(ByVal g As Graphics)
        logoWidth = 0 : logoHeight = 0 : logoIsBanner = False : logoOnRight = False
        If logo IsNot Nothing Then
            ' Normally the logo is printed on the right, under the document number (Documents and Branding).
            logoOnRight = GtiLogoOnRight()
            ' On the left: a wide logo (a letterhead banner) is printed large; a small or square logo stays compact.
            logoIsBanner = Not logoOnRight AndAlso logo.Width >= logo.Height * 1.5F AndAlso logo.Width >= 300
            Dim scale As Single
            If logoOnRight Then
                scale = Math.Min(230.0F / logo.Width, 80.0F / logo.Height)
            ElseIf logoIsBanner Then
                scale = Math.Min(ContentWidth / logo.Width, 125.0F / logo.Height)
            Else
                scale = Math.Min(220.0F / logo.Width, 95.0F / logo.Height)
            End If
            logoWidth = logo.Width * scale
            logoHeight = logo.Height * scale
        End If
        Dim leftWidth As Single = ContentWidth * 0.6F
        ' A banner normally shows the company name already.
        companyHeight = If(companyName = "" OrElse logoIsBanner, 0, g.MeasureString(companyName, FontHeading, CInt(leftWidth)).Height)
        addressHeight = If(companyLines = "", 0, g.MeasureString(companyLines, FontSmall, CInt(leftWidth)).Height)
        titleBelowLogo = logoIsBanner AndAlso ContentWidth - logoWidth < 200
        Dim leftHeight As Single = If(logoOnRight, 0, logoHeight + If(logoHeight > 0, 6, 0)) + companyHeight + addressHeight
        Dim rightHeight As Single = If(titleBelowLogo, logoHeight + 6, 0) + 52
        If logoOnRight Then rightHeight += logoHeight + 4
        firstHeaderHeight = Math.Max(leftHeight, rightHeight) + 14
    End Sub

    Private Sub DrawFirstHeader(ByVal g As Graphics)
        Dim x As Single = area.Left
        Dim top As Single = area.Top
        If logo IsNot Nothing Then
            Dim oldMode As InterpolationMode = g.InterpolationMode
            g.InterpolationMode = InterpolationMode.HighQualityBicubic
            If logoOnRight Then
                g.DrawImage(logo, x + ContentWidth - logoWidth, top + 52, logoWidth, logoHeight)
            Else
                g.DrawImage(logo, x, top, logoWidth, logoHeight)
                top += logoHeight + 6
            End If
            g.InterpolationMode = oldMode
        End If
        Dim leftWidth As Single = ContentWidth * 0.6F
        If companyHeight > 0 Then
            g.DrawString(companyName, FontHeading, Brushes.Black, New RectangleF(x, top, leftWidth, companyHeight + 2))
            top += companyHeight
        End If
        If companyLines <> "" Then g.DrawString(companyLines, FontSmall, Brushes.Black, New RectangleF(x, top, leftWidth, addressHeight + 2))
        Using far As New StringFormat() With {.Alignment = StringAlignment.Far}
            Dim titleTop As Single = area.Top + If(titleBelowLogo, logoHeight + 6, 0)
            g.DrawString(Title, FontTitle, Brushes.Black, New RectangleF(x, titleTop, ContentWidth, 28), far)
            g.DrawString(Number, FontHeading, Brushes.Black, New RectangleF(x, titleTop + 30, ContentWidth, 18), far)
        End Using
        g.DrawLine(Pens.Black, x, area.Top + firstHeaderHeight - 8, x + ContentWidth, area.Top + firstHeaderHeight - 8)
    End Sub

    Private Sub DrawNextHeader(ByVal g As Graphics)
        g.DrawString(companyName, FontBold, Brushes.Black, area.Left, area.Top)
        Using far As New StringFormat() With {.Alignment = StringAlignment.Far}
            g.DrawString(Trim(Title & "  " & Number) & "  (continued)", FontBold, Brushes.Black, New RectangleF(area.Left, area.Top, ContentWidth, 16), far)
        End Using
        g.DrawLine(Pens.Black, area.Left, area.Top + 20, area.Left + ContentWidth, area.Top + 20)
    End Sub

    Private Sub DrawFooter(ByVal g As Graphics, ByVal pageIndex As Integer)
        Dim top As Single = area.Bottom - footerHeight + 4
        g.DrawLine(Pens.Silver, area.Left, top, area.Left + ContentWidth, top)
        top += 4
        If footerLogos.Count > 0 Then
            Const rowHeight As Single = 36
            Const gap As Single = 22
            Dim widths As New List(Of Single)
            Dim total As Single = 0
            Dim maxWidth As Single = (ContentWidth - gap * (footerLogos.Count - 1)) / footerLogos.Count
            For Each picture As Image In footerLogos
                Dim scale As Single = Math.Min(rowHeight / picture.Height, maxWidth / picture.Width)
                widths.Add(picture.Width * scale)
                total += picture.Width * scale
            Next
            total += gap * (footerLogos.Count - 1)
            Dim left As Single = area.Left + (ContentWidth - total) / 2
            Dim oldMode As InterpolationMode = g.InterpolationMode
            g.InterpolationMode = InterpolationMode.HighQualityBicubic
            For i As Integer = 0 To footerLogos.Count - 1
                Dim picture As Image = footerLogos(i)
                Dim height As Single = picture.Height * (widths(i) / picture.Width)
                g.DrawImage(picture, left, top + (rowHeight - height) / 2, widths(i), height)
                left += widths(i) + gap
            Next
            g.InterpolationMode = oldMode
            top += rowHeight + 8
        End If
        Using centre As New StringFormat() With {.Alignment = StringAlignment.Center}
            If footerText <> "" Then
                Dim height As Single = g.MeasureString(footerText, FontSmall, CInt(ContentWidth)).Height
                g.DrawString(footerText, FontSmall, Brushes.DimGray, New RectangleF(area.Left, top, ContentWidth, height + 2), centre)
                top += height + 2
            End If
        End Using
        g.DrawString(DocumentName, FontSmall, Brushes.Gray, area.Left, area.Bottom - 12)
        Using far As New StringFormat() With {.Alignment = StringAlignment.Far}
            g.DrawString("Page " & (pageIndex + 1) & " of " & pages.Count, FontSmall, Brushes.Gray, New RectangleF(area.Left, area.Bottom - 12, ContentWidth, 14), far)
        End Using
    End Sub

    Private Sub DrawPage(ByVal g As Graphics, ByVal pageIndex As Integer)
        If watermark IsNot Nothing Then
            Dim side As Single = ContentWidth * 0.72F
            Dim middle As Single = area.Top + area.Height / 2
            GtiDrawFaded(g, watermark, New RectangleF(area.Left + (ContentWidth - side) / 2, middle - side / 2, side, side), watermarkStrength)
        End If
        Dim y As Single
        If pageIndex = 0 Then
            DrawFirstHeader(g)
            y = area.Top + firstHeaderHeight
        Else
            DrawNextHeader(g)
            y = area.Top + nextHeaderHeight
        End If
        For Each block As Block In pages(pageIndex)
            block.Draw(g, area.Left, y)
            y += block.Height
        Next
        DrawFooter(g, pageIndex)
    End Sub

    ''' <summary>Number of pages of the last output.</summary>
    Public ReadOnly Property PageCount As Integer
        Get
            Return pages.Count
        End Get
    End Property

#End Region

#Region "Output"

    ''' <summary>A print document for the preview or a printer.</summary>
    Public Function CreateDocument() As PrintDocument
        Dim document As New PrintDocument()
        document.DocumentName = DocumentName
        document.DefaultPageSettings.Margins = New Margins(45, 45, 40, 40)
        document.DefaultPageSettings.Landscape = Landscape
        Try
            For Each size As PaperSize In document.PrinterSettings.PaperSizes
                If size.Kind = PaperKind.A4 Then
                    document.DefaultPageSettings.PaperSize = size
                    Exit For
                End If
            Next
        Catch ex As Exception
            ' No printer installed: the preview still works with the default page.
        End Try
        AddHandler document.BeginPrint, Sub(sender As Object, e As PrintEventArgs)
                                            prepared = False
                                            printIndex = 0
                                        End Sub
        AddHandler document.PrintPage, Sub(sender As Object, e As PrintPageEventArgs)
                                           If Not prepared Then Prepare(e.Graphics, e.MarginBounds)
                                           DrawPage(e.Graphics, printIndex)
                                           printIndex += 1
                                           e.HasMorePages = printIndex < pages.Count
                                       End Sub
        Return document
    End Function

    ''' <summary>Lays the document out without printing it and returns the number of pages.</summary>
    Public Function CountPages() As Integer
        Using document As PrintDocument = CreateDocument()
            document.PrintController = New PreviewPrintController()
            document.Print()
        End Using
        Return pages.Count
    End Function

    ''' <summary>
    ''' Saves the document as a PDF file. The Windows PDF printer is used when the computer has it (sharp text that
    ''' can be searched and copied); otherwise the pages are stored as pictures.
    ''' </summary>
    Public Sub SavePdf(ByVal fileName As String)
        GtiSavePdf(AddressOf CreateDocument, fileName)
    End Sub

    ''' <summary>The first page as a picture. Used by the branding screen to show an example, and by the tests.</summary>
    Public Function RenderPage(ByVal pageIndex As Integer, Optional ByVal zoom As Single = 1.0F) As Bitmap
        Dim pageWidth As Integer = If(Landscape, 1169, 827)
        Dim pageHeight As Integer = If(Landscape, 827, 1169)
        Dim bmp As New Bitmap(CInt(pageWidth * zoom), CInt(pageHeight * zoom), PixelFormat.Format24bppRgb)
        bmp.SetResolution(100, 100)
        Using g As Graphics = Graphics.FromImage(bmp)
            g.Clear(Color.White)
            g.ScaleTransform(zoom, zoom)
            g.TextRenderingHint = Drawing.Text.TextRenderingHint.AntiAlias
            g.SmoothingMode = SmoothingMode.AntiAlias
            prepared = False
            Prepare(g, New RectangleF(45, 40, pageWidth - 90, pageHeight - 80))
            DrawPage(g, Math.Min(pageIndex, pages.Count - 1))
        End Using
        Return bmp
    End Function

#End Region

#Region "Building blocks"

    Public Sub AddSpace(ByVal height As Single)
        Blocks.Add(New Block() With {.Height = height, .Draw = Sub(gr As Graphics, x As Single, y As Single)
                                                                 End Sub})
    End Sub

    ''' <summary>A grey bar with a heading. It stays on the same page as what follows it.</summary>
    Public Sub AddHeading(ByVal text As String)
        Dim block As New Block()
        block.Height = 22
        block.KeepWithNext = True
        block.Draw = Sub(gr As Graphics, x As Single, y As Single)
                         gr.FillRectangle(Brushes.Gainsboro, x, y + 1, ContentWidth, 18)
                         gr.DrawString(text, FontBold, Brushes.Black, x + 3, y + 3)
                     End Sub
        Blocks.Add(block)
    End Sub

    ''' <summary>
    ''' Two columns side by side: a block of free lines on the left (the first line bold), and captions with
    ''' values on the right.
    ''' </summary>
    Public Sub AddPartyAndDetails(ByVal g As Graphics, ByVal leftCaption As String, ByVal leftLines As List(Of String), ByVal right As List(Of String()))
        Dim leftWidth As Single = ContentWidth * 0.56F
        Dim rightLeft As Single = ContentWidth * 0.6F
        Dim rightWidth As Single = ContentWidth - rightLeft
        Dim labelWidth As Single = 92
        For Each pair As String() In right
            labelWidth = Math.Max(labelWidth, g.MeasureString(pair(0), FontBold).Width + 6)
        Next
        labelWidth = Math.Min(labelWidth, rightWidth * 0.6F)
        Dim name As String = If(leftLines.Count > 0, leftLines(0), "")
        Dim rest As String = If(leftLines.Count > 1, String.Join(vbCrLf, leftLines.GetRange(1, leftLines.Count - 1).ToArray()), "")
        Dim nameHeight As Single = If(name = "", 0, g.MeasureString(name, FontHeading, CInt(leftWidth)).Height)
        Dim restHeight As Single = If(rest = "", 0, g.MeasureString(rest, FontText, CInt(leftWidth)).Height)
        Dim rightHeights As New List(Of Single)
        Dim rightTotal As Single = 0
        For Each pair As String() In right
            Dim h As Single = Math.Max(15, g.MeasureString(If(pair(1) = "", " ", pair(1)), FontText, CInt(rightWidth - labelWidth)).Height + 2)
            rightHeights.Add(h)
            rightTotal += h
        Next
        Dim block As New Block()
        block.Height = Math.Max(13 + nameHeight + restHeight, rightTotal) + 12
        block.Draw = Sub(gr As Graphics, x As Single, y As Single)
                         gr.DrawString(leftCaption, FontSmallBold, Brushes.DimGray, x, y)
                         gr.DrawString(name, FontHeading, Brushes.Black, New RectangleF(x, y + 13, leftWidth, nameHeight + 2))
                         gr.DrawString(rest, FontText, Brushes.Black, New RectangleF(x, y + 13 + nameHeight, leftWidth, restHeight + 2))
                         Dim top As Single = y
                         For i As Integer = 0 To right.Count - 1
                             gr.DrawString(right(i)(0), FontBold, Brushes.Black, x + rightLeft, top)
                             gr.DrawString(right(i)(1), FontText, Brushes.Black, New RectangleF(x + rightLeft + labelWidth, top, rightWidth - labelWidth, rightHeights(i)))
                             top += rightHeights(i)
                         Next
                     End Sub
        Blocks.Add(block)
    End Sub

    ''' <summary>Starts a table: adds the row of column headings, which is repeated on every following page.</summary>
    Public Function BeginTable(ByVal g As Graphics, ByVal headers As String(), ByVal widths As Single(), ByVal rightAligned As Boolean()) As Table
        Dim table As New Table() With {.Widths = widths, .RightAligned = rightAligned}
        Dim block As New Block()
        block.Height = 20
        block.KeepWithNext = True
        block.Draw = Sub(gr As Graphics, x As Single, y As Single)
                         gr.FillRectangle(Brushes.Gainsboro, x, y, ContentWidth, 18)
                         Dim left As Single = x
                         For i As Integer = 0 To headers.Length - 1
                             Dim width As Single = ContentWidth * widths(i)
                             Using format As New StringFormat() With {.FormatFlags = StringFormatFlags.NoWrap}
                                 If rightAligned(i) Then format.Alignment = StringAlignment.Far
                                 gr.DrawString(headers(i), FontBold, Brushes.Black, New RectangleF(left + 3, y + 2, width - 6, 16), format)
                             End Using
                             left += width
                         Next
                     End Sub
        table.Header = block
        Blocks.Add(block)
        Return table
    End Function

    Public Sub AddRow(ByVal g As Graphics, ByVal table As Table, ByVal cells As String(), Optional ByVal bold As Boolean = False, Optional ByVal underline As Boolean = True)
        Dim font As Font = If(bold, FontBold, FontText)
        Dim height As Single = 15
        For i As Integer = 0 To cells.Length - 1
            If cells(i) & "" = "" Then Continue For
            height = Math.Max(height, g.MeasureString(cells(i), font, CInt(ContentWidth * table.Widths(i) - 6)).Height + 3)
        Next
        Dim block As New Block()
        block.Height = height
        block.TableHeader = table.Header
        block.Draw = Sub(gr As Graphics, x As Single, y As Single)
                         Dim left As Single = x
                         For i As Integer = 0 To cells.Length - 1
                             Dim width As Single = ContentWidth * table.Widths(i)
                             Using format As New StringFormat()
                                 If table.RightAligned(i) Then format.Alignment = StringAlignment.Far
                                 gr.DrawString(cells(i), font, Brushes.Black, New RectangleF(left + 3, y + 1, width - 6, height), format)
                             End Using
                             left += width
                         Next
                         If underline Then gr.DrawLine(Pens.Gainsboro, x, y + height - 1, x + ContentWidth, y + height - 1)
                     End Sub
        Blocks.Add(block)
    End Sub

    ''' <summary>A long text, split into paragraphs so it can continue on the next page.</summary>
    Public Sub AddText(ByVal g As Graphics, ByVal heading As String, ByVal text As String)
        If Trim(text & "") = "" Then Exit Sub
        If heading <> "" Then AddHeading(heading)
        For Each paragraph As String In text.Replace(vbCrLf, vbLf).Split(ChrW(10))
            Dim line As String = paragraph
            Dim height As Single = If(Trim(line) = "", 8, g.MeasureString(line, FontText, CInt(ContentWidth - 6)).Height + 1)
            Dim block As New Block()
            block.Height = height
            block.Draw = Sub(gr As Graphics, x As Single, y As Single)
                             gr.DrawString(line, FontText, Brushes.Black, New RectangleF(x + 3, y, ContentWidth - 6, height + 2))
                         End Sub
            Blocks.Add(block)
        Next
        AddSpace(8)
    End Sub

    ''' <summary>
    ''' Small pictures, three in a row, each with an optional caption under it. A row stays together on a page.
    ''' The pictures must be registered with Keep, so they live as long as the printer.
    ''' </summary>
    Public Sub AddPictures(ByVal g As Graphics, ByVal heading As String, ByVal images As List(Of Image), ByVal captions As List(Of String))
        If images Is Nothing OrElse images.Count = 0 Then Exit Sub
        If heading <> "" Then AddHeading(heading)
        Const perRow As Integer = 3
        Const gap As Single = 12
        Const boxHeight As Single = 150
        Dim boxWidth As Single = (ContentWidth - gap * (perRow - 1)) / perRow
        Dim index As Integer = 0
        While index < images.Count
            Dim first As Integer = index
            Dim count As Integer = Math.Min(perRow, images.Count - first)
            Dim captionHeight As Single = 0
            For i As Integer = first To first + count - 1
                Dim text As String = If(i < captions.Count, Trim(captions(i) & ""), "")
                If text <> "" Then captionHeight = Math.Max(captionHeight, g.MeasureString(text, FontSmall, CInt(boxWidth)).Height + 2)
            Next
            Dim pictureHeight As Single = 0
            For i As Integer = first To first + count - 1
                Dim scale As Single = Math.Min(boxWidth / images(i).Width, boxHeight / images(i).Height)
                pictureHeight = Math.Max(pictureHeight, images(i).Height * scale)
            Next
            Dim block As New Block()
            block.Height = 4 + pictureHeight + 3 + captionHeight + 8
            block.Draw = Sub(gr As Graphics, x As Single, y As Single)
                             Dim oldMode As InterpolationMode = gr.InterpolationMode
                             gr.InterpolationMode = InterpolationMode.HighQualityBicubic
                             For i As Integer = first To first + count - 1
                                 Dim left As Single = x + (i - first) * (boxWidth + gap)
                                 Dim scale As Single = Math.Min(boxWidth / images(i).Width, boxHeight / images(i).Height)
                                 Dim width As Single = images(i).Width * scale
                                 Dim height As Single = images(i).Height * scale
                                 Dim target As New RectangleF(left + (boxWidth - width) / 2, y + 4 + (pictureHeight - height), width, height)
                                 gr.DrawImage(images(i), target)
                                 gr.DrawRectangle(Pens.Silver, target.Left, target.Top, target.Width, target.Height)
                                 Dim text As String = If(i < captions.Count, Trim(captions(i) & ""), "")
                                 If text <> "" Then
                                     Using centre As New StringFormat() With {.Alignment = StringAlignment.Center}
                                         gr.DrawString(text, FontSmall, Brushes.Black, New RectangleF(left, y + 4 + pictureHeight + 3, boxWidth, captionHeight + 2), centre)
                                     End Using
                                 End If
                             Next
                             gr.InterpolationMode = oldMode
                         End Sub
            Blocks.Add(block)
            index += count
        End While
        AddSpace(6)
    End Sub

    ''' <summary>
    ''' The totals at the right, with an optional text at the left of them. The last total is the amount to pay and is
    ''' printed bold in a grey bar.
    ''' </summary>
    Public Sub AddTotals(ByVal g As Graphics, ByVal totals As List(Of String()), Optional ByVal leftText As String = "", Optional ByVal keepWithNext As Boolean = False)
        Const rowHeight As Single = 17
        Dim boxLeft As Single = ContentWidth * 0.58F
        Dim boxWidth As Single = ContentWidth - boxLeft
        Dim leftHeight As Single = If(Trim(leftText) = "", 0, g.MeasureString(leftText, FontSmall, CInt(boxLeft - 16)).Height)
        Dim block As New Block()
        block.Height = Math.Max(totals.Count * rowHeight + 6, leftHeight + 6) + 8
        block.KeepWithNext = keepWithNext
        block.Draw = Sub(gr As Graphics, x As Single, y As Single)
                         If leftHeight > 0 Then gr.DrawString(leftText, FontSmall, Brushes.Black, New RectangleF(x, y + 4, boxLeft - 16, leftHeight + 2))
                         Dim top As Single = y + 4
                         Using far As New StringFormat() With {.Alignment = StringAlignment.Far}
                             For i As Integer = 0 To totals.Count - 1
                                 Dim last As Boolean = i = totals.Count - 1
                                 If last Then gr.FillRectangle(Brushes.Gainsboro, x + boxLeft, top, boxWidth, rowHeight)
                                 Dim font As Font = If(last, FontBold, FontText)
                                 gr.DrawString(totals(i)(0), font, Brushes.Black, x + boxLeft + 4, top + 2)
                                 gr.DrawString(totals(i)(1), font, Brushes.Black, New RectangleF(x + boxLeft, top + 2, boxWidth - 4, rowHeight), far)
                                 top += rowHeight
                             Next
                         End Using
                         gr.DrawRectangle(Pens.Silver, x + boxLeft, y + 4, boxWidth, totals.Count * rowHeight)
                     End Sub
        Blocks.Add(block)
    End Sub

    ''' <summary>A row of equal boxes, each with a small caption and a value (the ageing of a statement).</summary>
    Public Sub AddBoxes(ByVal captions As String(), ByVal values As String(), Optional ByVal keepWithNext As Boolean = False)
        Dim block As New Block()
        block.Height = 44
        block.KeepWithNext = keepWithNext
        block.Draw = Sub(gr As Graphics, x As Single, y As Single)
                         Dim width As Single = ContentWidth / captions.Length
                         Using centre As New StringFormat() With {.Alignment = StringAlignment.Center}
                             For i As Integer = 0 To captions.Length - 1
                                 Dim left As Single = x + i * width
                                 Dim last As Boolean = i = captions.Length - 1
                                 If last Then gr.FillRectangle(Brushes.Gainsboro, left, y + 2, width, 36)
                                 gr.DrawRectangle(Pens.Silver, left, y + 2, width, 36)
                                 gr.DrawString(captions(i), FontSmallBold, Brushes.DimGray, New RectangleF(left, y + 5, width, 12), centre)
                                 gr.DrawString(values(i), If(last, FontBold, FontText), Brushes.Black, New RectangleF(left, y + 19, width, 16), centre)
                             Next
                         End Using
                     End Sub
        Blocks.Add(block)
    End Sub

    ''' <summary>The bank details with the payment QR code next to them.</summary>
    Public Sub AddPayment(ByVal g As Graphics, ByVal lines As List(Of String()), ByVal qr As Image, ByVal qrCaption As String)
        If lines.Count = 0 AndAlso qr Is Nothing Then Exit Sub
        Keep(qr)
        Const rowHeight As Single = 14
        Const qrSide As Single = 96
        Dim textHeight As Single = 20 + lines.Count * rowHeight
        Dim block As New Block()
        block.Height = Math.Max(textHeight, If(qr Is Nothing, 0, qrSide + 16)) + 12
        block.Draw = Sub(gr As Graphics, x As Single, y As Single)
                         Dim top As Single = y + 4
                         If lines.Count > 0 Then
                             gr.DrawString("BANKING DETAILS", FontSmallBold, Brushes.DimGray, x, top)
                             top += 16
                             For Each pair As String() In lines
                                 gr.DrawString(pair(0), FontBold, Brushes.Black, x, top)
                                 gr.DrawString(pair(1), FontText, Brushes.Black, x + 110, top)
                                 top += rowHeight
                             Next
                         End If
                         If qr IsNot Nothing Then
                             Dim left As Single = x + ContentWidth - qrSide
                             Dim oldMode As InterpolationMode = gr.InterpolationMode
                             gr.InterpolationMode = InterpolationMode.NearestNeighbor
                             gr.DrawImage(qr, left, y + 4, qrSide, qrSide)
                             gr.InterpolationMode = oldMode
                             Using centre As New StringFormat() With {.Alignment = StringAlignment.Center}
                                 gr.DrawString(qrCaption, FontSmall, Brushes.DimGray, New RectangleF(left - 20, y + 4 + qrSide, qrSide + 40, 12), centre)
                             End Using
                         End If
                     End Sub
        Blocks.Add(block)
    End Sub

#End Region

End Class
