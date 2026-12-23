Imports System.Drawing.Printing
Imports System.IO
Imports CommonLibrary.Commons

''' <summary>
''' Preview of a document in the GTI Air layout. From here it is printed, saved as a PDF file or e-mailed,
''' its currency is chosen and files are attached to it.
''' </summary>
Public Class frmGtiDocumentViewer
    Inherits Form

    Private ReadOnly job As GtiPrintJob
    Private printer As GtiPagePrinter
    Private document As PrintDocument
    Private ReadOnly preview As New PrintPreviewControl()
    Private ReadOnly lblPage As New Label()
    Private ReadOnly cboCurrency As New ComboBox()
    Private ReadOnly txtRate As New TextBox()
    Private ReadOnly lblRate As New Label()
    Private ReadOnly btnAttachments As New Button()
    Private ReadOnly btnPictures As New Button()

    Public Shared Sub ShowJob(ByVal owner As Form, ByVal job As GtiPrintJob)
        Using viewer As New frmGtiDocumentViewer(job)
            If owner IsNot Nothing Then viewer.ShowDialog(owner) Else viewer.ShowDialog()
        End Using
    End Sub

    Public Sub New(ByVal printJob As GtiPrintJob)
        job = printJob
        Me.Name = "frmGtiDocumentViewer"
        Me.Text = job.Name & If(job.CustomerName <> "", " - " & job.CustomerName, "")
        Me.Font = New Font("Segoe UI", 9.0F)
        Me.StartPosition = FormStartPosition.CenterParent
        Me.ClientSize = New Size(1180, 760)
        Me.MinimizeBox = False
        Me.ShowInTaskbar = False
        Me.ShowIcon = False
        Me.KeyPreview = True

        Dim bar As New Panel() With {.Width = Me.ClientSize.Width, .Dock = DockStyle.Top, .Height = 44, .BackColor = Color.WhiteSmoke}
        Dim left As Integer = 8
        Dim add As Func(Of String, String, Integer, Button) =
            Function(name As String, text As String, width As Integer) As Button
                Dim button As New Button() With {.Name = name, .Text = text}
                button.SetBounds(left, 8, width, 28)
                bar.Controls.Add(button)
                left += width + 6
                Return button
            End Function
        Dim btnPrint As Button = add("btnPrint", "Print...", 80)
        Dim btnPdf As Button = add("btnPdf", "Save as PDF", 96)
        Dim btnEmail As Button = add("btnEmail", "E-mail", 70)
        left += 10
        Dim btnPrevious As Button = add("btnPrevious", "<", 30)
        lblPage.SetBounds(left, 14, 86, 18)
        lblPage.TextAlign = ContentAlignment.MiddleCenter
        bar.Controls.Add(lblPage)
        left += 90
        Dim btnNext As Button = add("btnNext", ">", 30)
        Dim btnZoom As Button = add("btnZoom", "Zoom", 60)
        left += 10

        Dim btnApply As Button = Nothing
        If job.CurrencyType <> "" Then
            Dim caption As New Label() With {.Text = "Currency", .AutoSize = True}
            caption.Location = New Point(left, 14)
            bar.Controls.Add(caption)
            left += 58
            cboCurrency.Name = "cboCurrency"
            cboCurrency.DropDownStyle = ComboBoxStyle.DropDownList
            cboCurrency.SetBounds(left, 10, 64, 23)
            cboCurrency.Items.AddRange(GtiDocumentCurrencies())
            bar.Controls.Add(cboCurrency)
            left += 70
            lblRate.Text = "Rate"
            lblRate.AutoSize = True
            lblRate.Location = New Point(left, 14)
            bar.Controls.Add(lblRate)
            left += 34
            txtRate.Name = "txtRate"
            txtRate.SetBounds(left, 10, 70, 23)
            bar.Controls.Add(txtRate)
            left += 76
            btnApply = add("btnApplyCurrency", "Apply", 60)
            left += 10
            Dim currency As String = Nothing
            Dim rate As Double
            GtiGetDocumentCurrency(job.CurrencyType, job.DocumentNumber, currency, rate)
            cboCurrency.SelectedIndex = Math.Max(0, cboCurrency.FindStringExact(currency))
            txtRate.Text = If(currency = GtiBaseCurrency(), "", rate.ToString("0.####"))
            ShowRateBox()
            AddHandler cboCurrency.SelectedIndexChanged, Sub()
                                                             ShowRateBox()
                                                             If txtRate.Enabled AndAlso Trim(txtRate.Text) = "" Then
                                                                 Dim last As Double = GtiLastRate(Convert.ToString(cboCurrency.SelectedItem))
                                                                 If last > 0 Then txtRate.Text = last.ToString("0.####")
                                                             End If
                                                         End Sub
            AddHandler btnApply.Click, AddressOf ApplyCurrency
        End If

        If job.AttachType <> "" Then
            btnAttachments.Name = "btnAttachments"
            btnAttachments.SetBounds(left, 8, 120, 28)
            bar.Controls.Add(btnAttachments)
            left += 126
            ShowAttachmentCount()
            AddHandler btnAttachments.Click, Sub()
                                                 GtiShowAttachments(Me, job.AttachType, job.AttachKey, job.Name)
                                                 ShowAttachmentCount()
                                             End Sub
        End If

        If job.PictureType <> "" Then
            btnPictures.Name = "btnPictures"
            btnPictures.SetBounds(left, 8, 104, 28)
            bar.Controls.Add(btnPictures)
            left += 110
            ShowPictureCount()
            AddHandler btnPictures.Click, Sub()
                                              Dim changed As Boolean = GtiShowDocumentPictures(Me, job.PictureType, job.DocumentNumber, job.Name)
                                              ShowPictureCount()
                                              If changed Then Reload()
                                          End Sub
        End If

        Dim btnClose As New Button() With {.Name = "btnClose", .Text = "Close", .Anchor = AnchorStyles.Top Or AnchorStyles.Right}
        btnClose.SetBounds(Me.ClientSize.Width - 88, 8, 80, 28)
        bar.Controls.Add(btnClose)
        Me.CancelButton = btnClose

        preview.Name = "preview"
        preview.Dock = DockStyle.Fill
        preview.AutoZoom = True
        preview.UseAntiAlias = True
        Me.Controls.Add(preview)
        Me.Controls.Add(bar)

        AddHandler btnClose.Click, Sub() Me.Close()
        AddHandler btnPrint.Click, AddressOf PrintNow
        AddHandler btnPdf.Click, AddressOf SavePdf
        AddHandler btnEmail.Click, AddressOf Email
        AddHandler btnPrevious.Click, Sub() MovePage(-1)
        AddHandler btnNext.Click, Sub() MovePage(1)
        AddHandler btnZoom.Click, Sub()
                                      If preview.AutoZoom Then
                                          preview.AutoZoom = False
                                          preview.Zoom = 1.0
                                      Else
                                          preview.AutoZoom = True
                                      End If
                                  End Sub
        AddHandler preview.StartPageChanged, Sub() ShowPage()
    End Sub

    Protected Overrides Sub OnLoad(ByVal e As EventArgs)
        MyBase.OnLoad(e)
        Reload()
    End Sub

    Protected Overrides Sub OnShown(ByVal e As EventArgs)
        MyBase.OnShown(e)
        ShowPage()
    End Sub

    Protected Overrides Sub OnFormClosed(ByVal e As FormClosedEventArgs)
        MyBase.OnFormClosed(e)
        Release()
    End Sub

    Private Sub Release()
        preview.Document = Nothing
        If document IsNot Nothing Then document.Dispose()
        If printer IsNot Nothing Then printer.Dispose()
        document = Nothing
        printer = Nothing
    End Sub

    ' Builds the document again from the current data and shows it.
    Private Sub Reload()
        Try
            Cursor = Cursors.WaitCursor
            Release()
            printer = job.CreatePrinter()
            document = printer.CreateDocument()
            preview.StartPage = 0
            preview.Document = document
            preview.InvalidatePreview()
        Catch ex As Exception
            MessageBox.Show("The document could not be shown." & vbCrLf & vbCrLf & ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
            Cursor = Cursors.Default
        End Try
        ShowPage()
    End Sub

    Private Sub ShowPage()
        Dim count As Integer = If(printer Is Nothing, 0, printer.PageCount)
        lblPage.Text = "Page " & (preview.StartPage + 1) & If(count > 0, " of " & count, "")
    End Sub

    Private Sub MovePage(ByVal by As Integer)
        Dim count As Integer = If(printer Is Nothing, 1, Math.Max(1, printer.PageCount))
        Dim target As Integer = Math.Max(0, Math.Min(count - 1, preview.StartPage + by))
        If target <> preview.StartPage Then preview.StartPage = target
        ShowPage()
    End Sub

    Private Sub ShowRateBox()
        Dim foreign As Boolean = Convert.ToString(cboCurrency.SelectedItem) <> GtiBaseCurrency()
        txtRate.Enabled = foreign
        lblRate.Enabled = foreign
        If Not foreign Then txtRate.Text = ""
    End Sub

    Private Sub ShowAttachmentCount()
        Dim count As Integer = GtiAttachmentCount(job.AttachType, job.AttachKey)
        btnAttachments.Text = "Attachments" & If(count > 0, " (" & count & ")", "...")
    End Sub

    Private Sub ShowPictureCount()
        Dim count As Integer = GtiDocumentPictureCount(job.PictureType, job.DocumentNumber)
        btnPictures.Text = "Pictures" & If(count > 0, " (" & count & ")", "...")
    End Sub

    Private Sub ApplyCurrency(ByVal sender As Object, ByVal e As EventArgs)
        Dim currency As String = Convert.ToString(cboCurrency.SelectedItem)
        Dim rate As Double = 1
        If currency <> GtiBaseCurrency() Then
            If Not Double.TryParse(Trim(txtRate.Text), rate) OrElse rate <= 0 Then
                MessageBox.Show("Please type the exchange rate: how many " & GtiBaseCurrency() & " one " & currency & " is worth, for example 18.50.",
                    "Currency", MessageBoxButtons.OK, MessageBoxIcon.Exclamation)
                txtRate.Focus()
                Exit Sub
            End If
        End If
        Try
            GtiSetDocumentCurrency(job.CurrencyType, job.DocumentNumber, currency, rate)
        Catch ex As Exception
            MessageBox.Show("The currency could not be saved." & vbCrLf & vbCrLf & ex.Message, "Currency", MessageBoxButtons.OK, MessageBoxIcon.Error)
            Exit Sub
        End Try
        Reload()
    End Sub

    Private Sub PrintNow(ByVal sender As Object, ByVal e As EventArgs)
        Try
            Using fresh As GtiPagePrinter = job.CreatePrinter()
                Using doc As PrintDocument = fresh.CreateDocument()
                    Using dialog As New PrintDialog()
                        dialog.Document = doc
                        dialog.UseEXDialog = True
                        dialog.AllowSomePages = False
                        If dialog.ShowDialog(Me) <> DialogResult.OK Then Exit Sub
                        doc.Print()
                        GtiLogActivity("Documents", job.Name & " printed")
                    End Using
                End Using
            End Using
        Catch ex As Exception
            MessageBox.Show("The document could not be printed." & vbCrLf & vbCrLf & ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

    Private Sub SavePdf(ByVal sender As Object, ByVal e As EventArgs)
        Using dialog As New SaveFileDialog()
            dialog.Filter = "PDF file (*.pdf)|*.pdf"
            dialog.FileName = GtiSafeFileName(job.Name) & ".pdf"
            Dim folder As String = GtiLocalSetting("PdfFolder", GtiDefaultFolder("PDF"))
            Try
                If Not Directory.Exists(folder) Then Directory.CreateDirectory(folder)
                dialog.InitialDirectory = folder
            Catch ex As Exception
            End Try
            If dialog.ShowDialog(Me) <> DialogResult.OK Then Exit Sub
            Try
                Cursor = Cursors.WaitCursor
                job.SavePdf(dialog.FileName)
                GtiSaveLocalSetting("PdfFolder", Path.GetDirectoryName(dialog.FileName))
                GtiLogActivity("Documents", job.Name & " saved as PDF")
                Cursor = Cursors.Default
                If MessageBox.Show("The PDF file was saved to:" & vbCrLf & dialog.FileName & vbCrLf & vbCrLf & "Open it now?", Me.Text,
                        MessageBoxButtons.YesNo, MessageBoxIcon.Information) = DialogResult.Yes Then
                    Process.Start(dialog.FileName)
                End If
            Catch ex As Exception
                Cursor = Cursors.Default
                MessageBox.Show("The PDF file could not be saved." & vbCrLf & vbCrLf & ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
            End Try
        End Using
    End Sub

    Private Sub Email(ByVal sender As Object, ByVal e As EventArgs)
        Try
            Cursor = Cursors.WaitCursor
            Dim folder As String = Path.Combine(Path.GetTempPath(), "GtiAirEmail")
            Dim fileName As String = Path.Combine(folder, GtiSafeFileName(job.Name) & ".pdf")
            job.SavePdf(fileName)
            Cursor = Cursors.Default
            Dim subject As String = job.Name & " from " & Trim(strCompanyName & "")
            Dim body As String = "Good day," & vbCrLf & vbCrLf & "Please find attached " & LCase(job.Name.Substring(0, 1)) & job.Name.Substring(1) & "." & vbCrLf & vbCrLf _
                & "Kind regards" & vbCrLf & Trim(strCompanyName & "")
            GtiEmailFile(Me, job.EmailTo, subject, body, fileName)
            GtiLogActivity("Documents", job.Name & " prepared for e-mail")
        Catch ex As Exception
            Cursor = Cursors.Default
            MessageBox.Show("The e-mail could not be prepared." & vbCrLf & vbCrLf & ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

    ''' <summary>
    ''' Opens a new e-mail with the file attached in Outlook, ready to check and send. On a computer without Outlook
    ''' the e-mail program opens with the address and subject, and the folder of the file is shown so it can be attached.
    ''' </summary>
    Public Shared Sub GtiEmailFile(ByVal owner As Form, ByVal address As String, ByVal subject As String, ByVal body As String, ByVal fileName As String)
        Dim outlook As Object = Nothing
        Try
            outlook = CreateObject("Outlook.Application")
        Catch ex As Exception
            outlook = Nothing
        End Try
        If outlook IsNot Nothing Then
            Dim message As Object = outlook.CreateItem(0)
            message.To = address & ""
            message.Subject = subject
            message.Body = body
            message.Attachments.Add(fileName)
            message.Display()
            Exit Sub
        End If
        MessageBox.Show("Outlook was not found on this computer." & vbCrLf & vbCrLf _
            & "Your e-mail program will open with the address and the subject. The PDF file is shown in a folder window: " _
            & "drag it into the e-mail to attach it.", "E-mail", MessageBoxButtons.OK, MessageBoxIcon.Information)
        Try
            Process.Start("explorer.exe", "/select,""" & fileName & """")
            Process.Start("mailto:" & Uri.EscapeDataString(address & "") & "?subject=" & Uri.EscapeDataString(subject) & "&body=" & Uri.EscapeDataString(body))
        Catch ex As Exception
            MessageBox.Show("No e-mail program could be opened. The PDF file is here:" & vbCrLf & fileName, "E-mail", MessageBoxButtons.OK, MessageBoxIcon.Information)
        End Try
    End Sub

End Class
