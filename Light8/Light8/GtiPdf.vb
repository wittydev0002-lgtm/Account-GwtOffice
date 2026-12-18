Imports System.Drawing.Drawing2D
Imports System.Drawing.Imaging
Imports System.Drawing.Printing
Imports System.IO

''' <summary>
''' Saves anything the program can print as a PDF file. The Windows PDF printer is used when the computer has it
''' (sharp text that can be searched and copied); otherwise the pages are stored in the PDF as pictures.
''' </summary>
Module GtiPdf

    Private Const PdfPrinterName As String = "Microsoft Print to PDF"

    ''' <summary>
    ''' Saves a print document as a PDF file. 'createDocument' makes a fresh document each time it is called
    ''' (the caller's page and margin settings included).
    ''' </summary>
    Public Sub GtiSavePdf(ByVal createDocument As Func(Of PrintDocument), ByVal fileName As String)
        Dim folder As String = Path.GetDirectoryName(fileName)
        If folder <> "" AndAlso Not Directory.Exists(folder) Then Directory.CreateDirectory(folder)
        If File.Exists(fileName) Then File.Delete(fileName)
        If Not String.Equals(GtiLocalSetting("PdfMode", "auto"), "pictures", StringComparison.OrdinalIgnoreCase) Then
            Try
                If SaveWithPdfPrinter(createDocument, fileName) Then Exit Sub
            Catch ex As Exception
                ' Fall through to the picture method.
            End Try
            Try
                If File.Exists(fileName) Then File.Delete(fileName)
            Catch ex As Exception
            End Try
        End If
        SaveAsPictures(createDocument, fileName)
    End Sub

    Private Sub UseA4(ByVal document As PrintDocument)
        Dim landscape As Boolean = document.DefaultPageSettings.Landscape
        For Each size As PaperSize In document.PrinterSettings.PaperSizes
            If size.Kind = PaperKind.A4 Then
                document.DefaultPageSettings.PaperSize = size
                Exit For
            End If
        Next
        document.DefaultPageSettings.Landscape = landscape
    End Sub

    Private Function SaveWithPdfPrinter(ByVal createDocument As Func(Of PrintDocument), ByVal fileName As String) As Boolean
        Dim found As Boolean = False
        For Each name As String In PrinterSettings.InstalledPrinters
            If String.Equals(name, PdfPrinterName, StringComparison.OrdinalIgnoreCase) Then found = True
        Next
        If Not found Then Return False
        Using document As PrintDocument = createDocument()
            Dim margins As Margins = document.DefaultPageSettings.Margins
            Dim landscape As Boolean = document.DefaultPageSettings.Landscape
            document.PrinterSettings.PrinterName = PdfPrinterName
            If Not document.PrinterSettings.IsValid Then Return False
            document.PrinterSettings.PrintToFile = True
            document.PrinterSettings.PrintFileName = fileName
            document.DefaultPageSettings.Landscape = landscape
            UseA4(document)
            document.DefaultPageSettings.Margins = margins
            document.PrintController = New StandardPrintController()
            document.Print()
        End Using
        ' The file is written by the print spooler: wait until it is complete.
        Dim waited As Integer = 0
        Dim lastSize As Long = -1
        While waited < 60000
            Threading.Thread.Sleep(120)
            waited += 120
            If Not File.Exists(fileName) Then Continue While
            Try
                Dim size As Long = New FileInfo(fileName).Length
                If size > 0 AndAlso size = lastSize Then
                    Using stream As New FileStream(fileName, FileMode.Open, FileAccess.Read, FileShare.None)
                        Return True
                    End Using
                End If
                lastSize = size
            Catch ex As IOException
                ' Still being written.
            End Try
        End While
        Return False
    End Function

    Private Sub SaveAsPictures(ByVal createDocument As Func(Of PrintDocument), ByVal fileName As String)
        Using document As PrintDocument = createDocument()
            Dim controller As New PreviewPrintController()
            controller.UseAntiAlias = True
            document.PrintController = controller
            document.Print()
            Dim pages As PreviewPageInfo() = controller.GetPreviewPageInfo()
            If pages.Length = 0 Then Throw New InvalidOperationException("The document has no pages.")
            Dim pdf As iTextSharp.text.Document = Nothing
            Using output As New FileStream(fileName, FileMode.Create, FileAccess.Write)
                For i As Integer = 0 To pages.Length - 1
                    ' Page size in hundredths of an inch; the picture is made at 200 dots per inch.
                    Dim size As Size = pages(i).PhysicalSize
                    Dim pdfSize As New iTextSharp.text.Rectangle(size.Width * 0.72F, size.Height * 0.72F)
                    If pdf Is Nothing Then
                        pdf = New iTextSharp.text.Document(pdfSize, 0, 0, 0, 0)
                        iTextSharp.text.pdf.PdfWriter.GetInstance(pdf, output)
                        pdf.AddTitle(document.DocumentName)
                        pdf.Open()
                    Else
                        pdf.SetPageSize(pdfSize)
                        pdf.NewPage()
                    End If
                    Using bmp As New Bitmap(size.Width * 2, size.Height * 2, PixelFormat.Format24bppRgb)
                        Using g As Graphics = Graphics.FromImage(bmp)
                            g.Clear(Color.White)
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic
                            g.DrawImage(pages(i).Image, New Rectangle(0, 0, bmp.Width, bmp.Height))
                        End Using
                        Dim picture As iTextSharp.text.Image = iTextSharp.text.Image.GetInstance(bmp, ImageFormat.Png)
                        picture.ScaleAbsolute(pdfSize.Width, pdfSize.Height)
                        picture.SetAbsolutePosition(0, 0)
                        pdf.Add(picture)
                    End Using
                    pages(i).Image.Dispose()
                Next
                pdf.Close()
            End Using
        End Using
    End Sub

End Module
