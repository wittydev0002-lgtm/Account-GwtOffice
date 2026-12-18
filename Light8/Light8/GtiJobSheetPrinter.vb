Imports System.Drawing.Drawing2D
Imports System.Drawing.Printing
Imports CommonLibrary.Commons

''' <summary>
''' Prints a job sheet: company heading, job details, work done, labour, materials, photos and the sign-off.
''' The sheet runs over as many pages as it needs.
''' </summary>
Public Class GtiJobSheetPrinter

    ' One piece of the sheet: it knows its height and how to draw itself.
    Private Class Block
        Public Height As Single
        Public Draw As Action(Of Graphics, Single, Single)   ' graphics, left, top
        Public KeepWithNext As Boolean
    End Class

    Private ReadOnly jobNumber As Integer
    Private ReadOnly blocks As New List(Of Block)
    Private ReadOnly pictures As New List(Of Image)
    Private nextBlock As Integer
    Private pageNumber As Integer
    Private contentWidth As Single

    Private ReadOnly fontTitle As New Font("Arial", 16.0F, FontStyle.Bold)
    Private ReadOnly fontHeading As New Font("Arial", 10.0F, FontStyle.Bold)
    Private ReadOnly fontBold As New Font("Arial", 9.0F, FontStyle.Bold)
    Private ReadOnly fontText As New Font("Arial", 9.0F)
    Private ReadOnly fontSmall As New Font("Arial", 7.5F)

    Private Sub New(ByVal number As Integer)
        jobNumber = number
    End Sub

    ''' <summary>Shows the print preview of a job sheet. From the preview it can be printed.</summary>
    Public Shared Sub Preview(ByVal owner As Form, ByVal jobNumber As Integer)
        Dim printer As New GtiJobSheetPrinter(jobNumber)
        Try
            Using document As PrintDocument = printer.CreateDocument()
                Using dialog As New PrintPreviewDialog()
                    dialog.Document = document
                    dialog.Text = "Job Sheet " & jobNumber
                    dialog.StartPosition = FormStartPosition.CenterParent
                    dialog.ClientSize = New Size(900, 700)
                    dialog.ShowIcon = False
                    dialog.ShowDialog(owner)
                End Using
            End Using
        Catch ex As Exception
            MessageBox.Show("The job sheet could not be printed." & vbCrLf & vbCrLf & ex.Message, "Job Sheet", MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
            printer.Release()
        End Try
    End Sub

    ''' <summary>Number of pages the sheet needs on the default printer. Used by the tests.</summary>
    Public Shared Function CountPages(ByVal jobNumber As Integer) As Integer
        Dim printer As New GtiJobSheetPrinter(jobNumber)
        Try
            Using document As PrintDocument = printer.CreateDocument()
                document.PrintController = New PreviewPrintController()
                document.Print()
            End Using
            Return printer.pageNumber
        Finally
            printer.Release()
        End Try
    End Function

    ''' <summary>Saves a job sheet as a PDF file (used by the monthly filing).</summary>
    Public Shared Sub SavePdf(ByVal jobNumber As Integer, ByVal fileName As String)
        Dim printer As New GtiJobSheetPrinter(jobNumber)
        Try
            GtiSavePdf(AddressOf printer.CreateDocument, fileName)
        Finally
            printer.Release()
        End Try
    End Sub

    Private Sub Release()
        For Each picture As Image In pictures
            picture.Dispose()
        Next
        pictures.Clear()
        watermark = Nothing
        footerLogos = Nothing
    End Sub

    ' Branding shared with the other documents: the faded watermark and the dealer logos at the bottom.
    Private watermark As Image
    Private watermarkStrength As Integer
    Private footerLogos As List(Of Image)

    Private Sub LoadBranding()
        If footerLogos IsNot Nothing Then Exit Sub
        footerLogos = GtiFooterLogos()
        pictures.AddRange(footerLogos)
        watermark = GtiWatermarkImage()
        If watermark IsNot Nothing Then pictures.Add(watermark)
        watermarkStrength = GtiWatermarkStrength()
    End Sub

    Private Function CreateDocument() As PrintDocument
        Dim document As New PrintDocument()
        document.DocumentName = "Job Sheet " & jobNumber
        LoadBranding()
        document.DefaultPageSettings.Margins = New Margins(60, 60, 50, If(footerLogos.Count > 0, 105, 60))
        AddHandler document.BeginPrint, Sub(sender As Object, e As PrintEventArgs)
                                            nextBlock = 0
                                            pageNumber = 0
                                            blocks.Clear()
                                        End Sub
        AddHandler document.PrintPage, AddressOf PrintPage
        Return document
    End Function

    Private Sub PrintPage(ByVal sender As Object, ByVal e As PrintPageEventArgs)
        Dim g As Graphics = e.Graphics
        Dim area As Rectangle = e.MarginBounds
        If blocks.Count = 0 Then
            contentWidth = area.Width
            BuildBlocks(g)
        End If
        pageNumber += 1
        If watermark IsNot Nothing Then
            Dim side As Single = area.Width * 0.72F
            GtiDrawFaded(g, watermark, New RectangleF(area.Left + (area.Width - side) / 2, area.Top + (area.Height - side) / 2, side, side), watermarkStrength)
        End If
        Dim y As Single = area.Top
        Dim firstOnPage As Boolean = True
        While nextBlock < blocks.Count
            Dim block As Block = blocks(nextBlock)
            Dim needed As Single = block.Height
            ' A heading stays with the block that follows it.
            If block.KeepWithNext AndAlso nextBlock + 1 < blocks.Count Then needed += blocks(nextBlock + 1).Height
            If Not firstOnPage AndAlso y + needed > area.Bottom Then Exit While
            block.Draw(g, area.Left, y)
            y += block.Height
            nextBlock += 1
            firstOnPage = False
        End While
        Dim footerTop As Single = area.Bottom + 12
        If footerLogos.Count > 0 Then
            ' The dealer and brand logos, in a row above the page line.
            Const rowHeight As Single = 36
            Const gap As Single = 22
            Dim widths As New List(Of Single)
            Dim total As Single = gap * (footerLogos.Count - 1)
            Dim maxWidth As Single = (area.Width - total) / footerLogos.Count
            For Each picture As Image In footerLogos
                Dim scale As Single = Math.Min(rowHeight / picture.Height, maxWidth / picture.Width)
                widths.Add(picture.Width * scale)
                total += picture.Width * scale
            Next
            Dim left As Single = area.Left + (area.Width - total) / 2
            Dim oldMode As InterpolationMode = g.InterpolationMode
            g.InterpolationMode = InterpolationMode.HighQualityBicubic
            For i As Integer = 0 To footerLogos.Count - 1
                Dim height As Single = footerLogos(i).Height * (widths(i) / footerLogos(i).Width)
                g.DrawImage(footerLogos(i), left, area.Bottom + 10 + (rowHeight - height) / 2, widths(i), height)
                left += widths(i) + gap
            Next
            g.InterpolationMode = oldMode
            footerTop = area.Bottom + 54
        End If
        g.DrawString("Job sheet " & jobNumber & "   -   page " & pageNumber, fontSmall, Brushes.Gray, area.Left, footerTop)
        g.DrawString("Printed " & Date.Now.ToString("dd-MM-yyyy HH:mm"), fontSmall, Brushes.Gray,
            New RectangleF(area.Left, footerTop, area.Width, 14), New StringFormat() With {.Alignment = StringAlignment.Far})
        e.HasMorePages = nextBlock < blocks.Count
    End Sub

#Region "Content"

    Private Sub BuildBlocks(ByVal g As Graphics)
        Dim table As DataTable = GtiTable("SELECT * FROM GtiJobSheets WHERE JobNumber = ?", jobNumber)
        If table.Rows.Count = 0 Then Throw New InvalidOperationException("Job sheet " & jobNumber & " was not found.")
        Dim job As DataRow = table.Rows(0)

        AddHeader(g, job)

        Dim projectNumber As Integer = CInt(GtiNumber(job("ProjectNumber")))
        Dim left As New List(Of String())
        left.Add(New String() {"Customer", Convert.ToString(job("CustomerName"))})
        If projectNumber > 0 Then left.Add(New String() {"Project", GtiProjectCaption(projectNumber)})
        left.Add(New String() {"Site", Convert.ToString(job("SiteName"))})
        left.Add(New String() {"Site address", Convert.ToString(job("SiteAddress"))})
        left.Add(New String() {"Contact", Trim(Convert.ToString(job("ContactName")) & "  " & Convert.ToString(job("ContactPhone")))})
        Dim right As New List(Of String())
        right.Add(New String() {"Date", GtiDateText(job("JobDate"))})
        right.Add(New String() {"Type", Convert.ToString(job("JobType"))})
        right.Add(New String() {"Technician", Convert.ToString(job("Technician"))})
        right.Add(New String() {"Scheduled", GtiDateText(job("ScheduledDate"))})
        right.Add(New String() {"Status", Convert.ToString(job("Status"))})
        AddTwoColumns(g, left, right)

        AddTextSection(g, "WORK TO BE DONE", Convert.ToString(job("Description")))
        AddTextSection(g, "WORK DONE", Convert.ToString(job("WorkDone")))
        AddTextSection(g, "NOTES", Convert.ToString(job("Notes")))

        Dim labour As DataTable = GtiTable("SELECT WorkDate, Person, Hours, Notes FROM GtiJobLabour WHERE JobNumber = ? ORDER BY LabourId", jobNumber)
        If labour.Rows.Count > 0 Then
            AddHeading("LABOUR")
            Dim widths As Single() = {0.14F, 0.3F, 0.1F, 0.46F}
            AddTableRow(g, New String() {"Date", "Person", "Hours", "Notes"}, widths, New Boolean() {False, False, True, False}, True)
            Dim total As Double = 0
            For Each row As DataRow In labour.Rows
                total += GtiNumber(row("Hours"))
                AddTableRow(g, New String() {GtiDateText(row("WorkDate")), Convert.ToString(row("Person")), GtiNumber(row("Hours")).ToString("0.##"), Convert.ToString(row("Notes"))},
                    widths, New Boolean() {False, False, True, False}, False)
            Next
            AddTableRow(g, New String() {"", "Total hours", total.ToString("0.##"), ""}, widths, New Boolean() {False, False, True, False}, True)
            AddSpace(8)
        End If

        Dim materials As DataTable = GtiTable("SELECT Description, Quantity, Unit, Notes FROM GtiJobMaterials WHERE JobNumber = ? ORDER BY MaterialId", jobNumber)
        If materials.Rows.Count > 0 Then
            AddHeading("MATERIALS USED")
            Dim widths As Single() = {0.5F, 0.1F, 0.1F, 0.3F}
            AddTableRow(g, New String() {"Description", "Qty", "Unit", "Notes"}, widths, New Boolean() {False, True, False, False}, True)
            For Each row As DataRow In materials.Rows
                AddTableRow(g, New String() {Convert.ToString(row("Description")), GtiNumber(row("Quantity")).ToString("0.##"), Convert.ToString(row("Unit")), Convert.ToString(row("Notes"))},
                    widths, New Boolean() {False, True, False, False}, False)
            Next
            AddSpace(8)
        End If

        AddPhotos(g)
        AddSignOff(g, job)
    End Sub

    Private Sub AddHeader(ByVal g As Graphics, ByVal job As DataRow)
        Dim logo As Image = Nothing
        Try
            ' The logo saved under Documents and Branding, or else the picture file of Organization Settings.
            logo = GtiLogoImage()
            If logo IsNot Nothing Then pictures.Add(logo)
        Catch ex As Exception
            logo = Nothing
        End Try

        Dim lines As New List(Of String)
        For Each line As String In New String() {strCompanyAddress1, strCompanyAddress2, strCompanyAddress3, strCompanyAddress4}
            If Trim(line & "") <> "" Then lines.Add(Trim(line))
        Next
        If Trim(strCompanyTelephone & "") <> "" Then lines.Add("Tel: " & Trim(strCompanyTelephone))
        If Trim(strCompanyEmailAddress & "") <> "" Then lines.Add("Email: " & Trim(strCompanyEmailAddress))
        Dim address As String = String.Join(vbCrLf, lines.ToArray())
        Dim company As String = Trim(strCompanyName & "")
        Dim leftWidth As Single = contentWidth * 0.6F
        Dim logoHeight As Single = 0
        Dim logoWidth As Single = 0
        ' A wide logo (a letterhead banner) is printed large across the top, with the title below it.
        ' A small or square logo stays in the top left corner, next to the title.
        Dim banner As Boolean = False
        If logo IsNot Nothing Then
            banner = logo.Width >= logo.Height * 1.5F AndAlso logo.Width >= 300
            Dim scale As Single
            If banner Then
                scale = Math.Min(1.5F, Math.Min(contentWidth / logo.Width, 200.0F / logo.Height))
            Else
                scale = Math.Min(1.0F, Math.Min(220.0F / logo.Width, 90.0F / logo.Height))
            End If
            logoWidth = logo.Width * scale
            logoHeight = logo.Height * scale
        End If
        Dim companyHeight As Single = If(company = "", 0, g.MeasureString(company, fontHeading, CInt(leftWidth)).Height)
        Dim addressHeight As Single = If(address = "", 0, g.MeasureString(address, fontSmall, CInt(leftWidth)).Height)
        ' The title goes next to the banner when there is room, otherwise below it.
        Dim titleTop As Single = If(banner AndAlso contentWidth - logoWidth < 190, logoHeight + 8, 0)
        Dim height As Single
        If banner Then
            height = logoHeight + 8 + Math.Max(companyHeight + addressHeight + 6, If(titleTop > 0, 54, 0)) + 10
        Else
            height = Math.Max(logoHeight + companyHeight + addressHeight + 6, 64) + 10
        End If
        Dim number As String = "No. " & jobNumber.ToString("00000")

        Dim block As New Block()
        block.Height = height
        block.Draw = Sub(gr As Graphics, x As Single, y As Single)
                         Dim top As Single = y
                         If logo IsNot Nothing Then
                             Dim oldMode As InterpolationMode = gr.InterpolationMode
                             gr.InterpolationMode = InterpolationMode.HighQualityBicubic
                             gr.DrawImage(logo, x, top, logoWidth, logoHeight)
                             gr.InterpolationMode = oldMode
                             top += logoHeight + If(banner, 8, 4)
                         End If
                         If company <> "" Then
                             gr.DrawString(company, fontHeading, Brushes.Black, New RectangleF(x, top, leftWidth, companyHeight + 2))
                             top += companyHeight
                         End If
                         If address <> "" Then gr.DrawString(address, fontSmall, Brushes.Black, New RectangleF(x, top, leftWidth, addressHeight + 2))
                         Dim far As New StringFormat() With {.Alignment = StringAlignment.Far}
                         gr.DrawString("JOB SHEET", fontTitle, Brushes.Black, New RectangleF(x, y + titleTop, contentWidth, 28), far)
                         gr.DrawString(number, fontHeading, Brushes.Black, New RectangleF(x, y + titleTop + 30, contentWidth, 18), far)
                         gr.DrawLine(Pens.Black, x, y + height - 6, x + contentWidth, y + height - 6)
                     End Sub
        blocks.Add(block)
    End Sub

    Private Sub AddTwoColumns(ByVal g As Graphics, ByVal left As List(Of String()), ByVal right As List(Of String()))
        Dim leftWidth As Single = contentWidth * 0.6F
        Dim rightWidth As Single = contentWidth - leftWidth - 10
        Const labelWidth As Single = 82
        Dim leftHeights As New List(Of Single)
        Dim rightHeights As New List(Of Single)
        Dim leftTotal As Single = 0
        Dim rightTotal As Single = 0
        For Each pair As String() In left
            Dim h As Single = Math.Max(15, g.MeasureString(If(pair(1) = "", " ", pair(1)), fontText, CInt(leftWidth - labelWidth)).Height + 2)
            leftHeights.Add(h) : leftTotal += h
        Next
        For Each pair As String() In right
            Dim h As Single = Math.Max(15, g.MeasureString(If(pair(1) = "", " ", pair(1)), fontText, CInt(rightWidth - labelWidth)).Height + 2)
            rightHeights.Add(h) : rightTotal += h
        Next
        Dim block As New Block()
        block.Height = Math.Max(leftTotal, rightTotal) + 10
        block.Draw = Sub(gr As Graphics, x As Single, y As Single)
                         Dim top As Single = y
                         For i As Integer = 0 To left.Count - 1
                             gr.DrawString(left(i)(0), fontBold, Brushes.Black, x, top)
                             gr.DrawString(left(i)(1), fontText, Brushes.Black, New RectangleF(x + labelWidth, top, leftWidth - labelWidth, leftHeights(i)))
                             top += leftHeights(i)
                         Next
                         top = y
                         Dim rx As Single = x + leftWidth + 10
                         For i As Integer = 0 To right.Count - 1
                             gr.DrawString(right(i)(0), fontBold, Brushes.Black, rx, top)
                             gr.DrawString(right(i)(1), fontText, Brushes.Black, New RectangleF(rx + labelWidth, top, rightWidth - labelWidth, rightHeights(i)))
                             top += rightHeights(i)
                         Next
                     End Sub
        blocks.Add(block)
    End Sub

    Private Sub AddHeading(ByVal text As String)
        Dim block As New Block()
        block.Height = 22
        block.KeepWithNext = True
        block.Draw = Sub(gr As Graphics, x As Single, y As Single)
                         gr.FillRectangle(Brushes.Gainsboro, x, y + 1, contentWidth, 18)
                         gr.DrawString(text, fontBold, Brushes.Black, x + 3, y + 3)
                     End Sub
        blocks.Add(block)
    End Sub

    Private Sub AddSpace(ByVal height As Single)
        blocks.Add(New Block() With {.Height = height, .Draw = Sub(gr As Graphics, x As Single, y As Single)
                                                                 End Sub})
    End Sub

    ' A long text is split into paragraphs, so it can continue on the next page.
    Private Sub AddTextSection(ByVal g As Graphics, ByVal heading As String, ByVal text As String)
        If Trim(text) = "" Then Exit Sub
        AddHeading(heading)
        For Each paragraph As String In text.Replace(vbCrLf, vbLf).Split(ChrW(10))
            Dim line As String = paragraph
            Dim height As Single = If(Trim(line) = "", 8, g.MeasureString(line, fontText, CInt(contentWidth - 6)).Height + 1)
            Dim block As New Block()
            block.Height = height
            block.Draw = Sub(gr As Graphics, x As Single, y As Single)
                             gr.DrawString(line, fontText, Brushes.Black, New RectangleF(x + 3, y, contentWidth - 6, height + 2))
                         End Sub
            blocks.Add(block)
        Next
        AddSpace(8)
    End Sub

    Private Sub AddTableRow(ByVal g As Graphics, ByVal cells As String(), ByVal widths As Single(), ByVal rightAligned As Boolean(), ByVal bold As Boolean)
        Dim font As Font = If(bold, fontBold, fontText)
        Dim height As Single = 15
        For i As Integer = 0 To cells.Length - 1
            height = Math.Max(height, g.MeasureString(If(cells(i) = "", " ", cells(i)), font, CInt(contentWidth * widths(i) - 6)).Height + 3)
        Next
        Dim block As New Block()
        block.Height = height
        block.Draw = Sub(gr As Graphics, x As Single, y As Single)
                         Dim left As Single = x
                         For i As Integer = 0 To cells.Length - 1
                             Dim width As Single = contentWidth * widths(i)
                             Dim format As New StringFormat()
                             If rightAligned(i) Then format.Alignment = StringAlignment.Far
                             gr.DrawString(cells(i), font, Brushes.Black, New RectangleF(left + 3, y + 1, width - 6, height), format)
                             left += width
                         Next
                         gr.DrawLine(Pens.Silver, x, y + height - 1, x + contentWidth, y + height - 1)
                     End Sub
        blocks.Add(block)
    End Sub

    ' Photos are printed as thumbnails, five to a row, each with its caption.
    Private Sub AddPhotos(ByVal g As Graphics)
        Dim table As DataTable = GtiTable("SELECT Caption, Photo FROM GtiJobPhotos WHERE JobNumber = ? ORDER BY PhotoId", jobNumber)
        If table.Rows.Count = 0 Then Exit Sub
        Dim items As New List(Of KeyValuePair(Of Image, String))
        For Each row As DataRow In table.Rows
            Dim picture As Image = GtiImageFromBytes(row("Photo"))
            If picture Is Nothing Then Continue For
            pictures.Add(picture)
            items.Add(New KeyValuePair(Of Image, String)(picture, Convert.ToString(row("Caption"))))
        Next
        If items.Count = 0 Then Exit Sub
        AddHeading("PHOTOS")
        Const perRow As Integer = 5
        Const gap As Single = 10
        Dim cellWidth As Single = (contentWidth - gap * (perRow - 1)) / perRow
        Dim pictureHeight As Single = cellWidth * 0.75F
        For start As Integer = 0 To items.Count - 1 Step perRow
            Dim first As Integer = start
            Dim count As Integer = Math.Min(perRow, items.Count - first)
            Dim captionHeight As Single = 0
            For i As Integer = 0 To count - 1
                If items(first + i).Value <> "" Then captionHeight = Math.Max(captionHeight, g.MeasureString(items(first + i).Value, fontSmall, CInt(cellWidth)).Height)
            Next
            Dim rowCaptionHeight As Single = captionHeight
            Dim block As New Block()
            block.Height = pictureHeight + rowCaptionHeight + 12
            block.Draw = Sub(gr As Graphics, x As Single, y As Single)
                             For i As Integer = 0 To count - 1
                                 Dim picture As Image = items(first + i).Key
                                 Dim left As Single = x + i * (cellWidth + gap)
                                 Dim scale As Single = Math.Min(cellWidth / picture.Width, pictureHeight / picture.Height)
                                 Dim w As Single = picture.Width * scale
                                 Dim h As Single = picture.Height * scale
                                 gr.DrawImage(picture, left + (cellWidth - w) / 2, y + 4 + (pictureHeight - h) / 2, w, h)
                                 gr.DrawRectangle(Pens.Silver, left, y + 4, cellWidth, pictureHeight)
                                 If items(first + i).Value <> "" Then
                                     gr.DrawString(items(first + i).Value, fontSmall, Brushes.Black, New RectangleF(left, y + 6 + pictureHeight, cellWidth, rowCaptionHeight + 2))
                                 End If
                             Next
                         End Sub
            blocks.Add(block)
        Next
        AddSpace(6)
    End Sub

    Private Sub AddSignOff(ByVal g As Graphics, ByVal job As DataRow)
        Dim signatureImage As Image = GtiImageFromBytes(job("Signature"))
        If signatureImage IsNot Nothing Then pictures.Add(signatureImage)
        Dim signedBy As String = Convert.ToString(job("SignedBy"))
        Dim signedOn As String = GtiDateText(job("SignedOn"), "dd-MM-yyyy HH:mm")
        Dim details As New List(Of String)
        Dim started As String = GtiDateText(job("StartedOn"), "dd-MM-yyyy HH:mm")
        Dim completed As String = GtiDateText(job("CompletedOn"), "dd-MM-yyyy HH:mm")
        If started <> "" Then details.Add("Work started: " & started)
        If completed <> "" Then details.Add("Work completed: " & completed)
        If Trim(Convert.ToString(job("LocationText"))) <> "" Then details.Add("Location: " & Trim(Convert.ToString(job("LocationText"))))
        If Not IsDBNull(job("Latitude")) AndAlso Not IsDBNull(job("Longitude")) Then
            details.Add("GPS position: " & CDbl(job("Latitude")).ToString("0.000000", Globalization.CultureInfo.InvariantCulture) & ", " _
                & CDbl(job("Longitude")).ToString("0.000000", Globalization.CultureInfo.InvariantCulture))
        End If
        Dim detailText As String = String.Join(vbCrLf, details.ToArray())

        AddHeading("CUSTOMER SIGN-OFF")
        Dim block As New Block()
        block.Height = 118
        block.Draw = Sub(gr As Graphics, x As Single, y As Single)
                         Const boxWidth As Single = 250
                         Const boxHeight As Single = 80
                         gr.DrawRectangle(Pens.Silver, x, y + 4, boxWidth, boxHeight)
                         If signatureImage IsNot Nothing Then
                             Dim scale As Single = Math.Min((boxWidth - 8) / signatureImage.Width, (boxHeight - 8) / signatureImage.Height)
                             gr.DrawImage(signatureImage, x + 4, y + 8, signatureImage.Width * scale, signatureImage.Height * scale)
                         End If
                         gr.DrawString("Name: " & signedBy, fontText, Brushes.Black, x, y + boxHeight + 8)
                         gr.DrawString("Date: " & signedOn, fontText, Brushes.Black, x, y + boxHeight + 22)
                         gr.DrawString(detailText, fontText, Brushes.Black, New RectangleF(x + boxWidth + 20, y + 4, contentWidth - boxWidth - 20, 110))
                     End Sub
        blocks.Add(block)
    End Sub

#End Region

End Class
