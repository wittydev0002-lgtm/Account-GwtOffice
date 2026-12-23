Imports System.IO
Imports CommonLibrary.Commons

''' <summary>
''' Documents and Branding: the logo, the watermark, the dealer logos at the bottom of the page, the bank details,
''' the payment QR code, the document currencies and the standard notes. Saved in the company database.
''' </summary>
Public Class frmGtiBranding
    Inherits Form

    ' One picture that can be chosen and removed.
    Private Class PictureSlot
        Public Setting As String
        Public Box As PictureBox
        Public Bytes As Byte()
        Public Changed As Boolean
    End Class

    Private ReadOnly slots As New List(Of PictureSlot)
    Private ReadOnly chkLayout As New CheckBox()
    Private ReadOnly chkWatermark As New CheckBox()
    Private ReadOnly chkLogoRight As New CheckBox()
    Private ReadOnly numStrength As New NumericUpDown()
    Private ReadOnly txtFooter As New TextBox()
    Private ReadOnly txtBank As New TextBox()
    Private ReadOnly txtAccountName As New TextBox()
    Private ReadOnly txtAccountNumber As New TextBox()
    Private ReadOnly txtBranch As New TextBox()
    Private ReadOnly txtAccountType As New TextBox()
    Private ReadOnly txtSwift As New TextBox()
    Private ReadOnly chkBank As New CheckBox()
    Private ReadOnly chkQr As New CheckBox()
    Private ReadOnly txtQr As New TextBox()
    Private ReadOnly txtCurrencies As New TextBox()
    Private ReadOnly txtNoteInvoice As New TextBox()
    Private ReadOnly txtNoteQuote As New TextBox()
    Private ReadOnly txtNoteProforma As New TextBox()
    Private ReadOnly txtNoteStatement As New TextBox()

    Public Sub New()
        Me.Name = "frmGtiBranding"
        Me.Text = "Documents and Branding"
        Me.Font = New Font("Segoe UI", 9.0F)
        Me.StartPosition = FormStartPosition.CenterParent
        Me.FormBorderStyle = FormBorderStyle.FixedDialog
        Me.ClientSize = New Size(760, 560)
        Me.MaximizeBox = False
        Me.MinimizeBox = False
        Me.ShowInTaskbar = False
        Me.ShowIcon = False

        Dim tabs As New TabControl() With {.Name = "tabs"}
        tabs.SetBounds(8, 8, 744, 500)
        Dim pageLogo As New TabPage("Logo and letterhead") With {.BackColor = Color.White}
        Dim pageBank As New TabPage("Bank details and QR code") With {.BackColor = Color.White}
        Dim pageNotes As New TabPage("Currencies and notes") With {.BackColor = Color.White}
        tabs.TabPages.AddRange(New TabPage() {pageLogo, pageBank, pageNotes})

        ' --- Logo and letterhead ---
        chkLayout.Name = "chkLayout"
        chkLayout.Text = "Print invoices, quotations, pro formas, credit notes and statements in the GTI Air layout"
        chkLayout.SetBounds(14, 12, 700, 22)
        pageLogo.Controls.Add(chkLayout)

        AddCaption(pageLogo, "Company logo", 14, 44, True)
        AddCaption(pageLogo, "Printed at the top of every document.", 14, 62)
        AddSlot(pageLogo, "LogoImage", 14, 84, 330, 120)
        chkLogoRight.Name = "chkLogoRight"
        chkLogoRight.Text = "Print the logo on the right," & vbCrLf & "under the document number"
        chkLogoRight.SetBounds(172, 205, 204, 34)
        pageLogo.Controls.Add(chkLogoRight)

        AddCaption(pageLogo, "Watermark", 380, 44, True)
        chkWatermark.Name = "chkWatermark"
        chkWatermark.Text = "Print a faded picture behind the text"
        chkWatermark.SetBounds(380, 62, 330, 22)
        pageLogo.Controls.Add(chkWatermark)
        AddSlot(pageLogo, "WatermarkImage", 380, 88, 200, 116)
        AddCaption(pageLogo, "Leave empty to use" & vbCrLf & "the company logo.", 590, 132)
        AddCaption(pageLogo, "Strength (%)", 590, 90)
        numStrength.Name = "numStrength"
        numStrength.Minimum = 3
        numStrength.Maximum = 40
        numStrength.SetBounds(668, 87, 54, 23)
        pageLogo.Controls.Add(numStrength)

        AddCaption(pageLogo, "Dealer and brand logos", 14, 250, True)
        AddCaption(pageLogo, "Up to six logos, printed in a row at the bottom of every page.", 14, 268)
        For i As Integer = 1 To GtiMaxFooterLogos
            AddSlot(pageLogo, "FooterLogo" & i, 14 + (i - 1) * 120, 290, 112, 70)
        Next

        AddCaption(pageLogo, "Footer text", 14, 408, True)
        txtFooter.Name = "txtFooter"
        txtFooter.MaxLength = 300
        txtFooter.SetBounds(14, 428, 708, 23)
        pageLogo.Controls.Add(txtFooter)

        ' --- Bank and QR ---
        AddCaption(pageBank, "Bank details printed on invoices, pro formas and statements", 14, 14, True)
        Dim top As Integer = 40
        AddField(pageBank, "Bank", txtBank, "txtBank", top, 60) : top += 30
        AddField(pageBank, "Account name", txtAccountName, "txtAccountName", top, 100) : top += 30
        AddField(pageBank, "Account number", txtAccountNumber, "txtAccountNumber", top, 40) : top += 30
        AddField(pageBank, "Branch code", txtBranch, "txtBranch", top, 20) : top += 30
        AddField(pageBank, "Account type", txtAccountType, "txtAccountType", top, 30) : top += 30
        AddField(pageBank, "SWIFT code", txtSwift, "txtSwift", top, 20) : top += 34
        chkBank.Name = "chkBank"
        chkBank.Text = "Print the bank details"
        chkBank.SetBounds(140, top, 300, 22)
        pageBank.Controls.Add(chkBank)
        top += 30
        AddCaption(pageBank, "Payment QR code", 14, top, True) : top += 22
        chkQr.Name = "chkQr"
        chkQr.Text = "Print a QR code next to the bank details"
        chkQr.SetBounds(14, top, 400, 22)
        pageBank.Controls.Add(chkQr)
        top += 26
        AddCaption(pageBank, "What a phone shows when the code is scanned. Either the payment details as text, or the payment link of your bank." & vbCrLf _
            & "These words are replaced: {COMPANY} {BANK} {ACCOUNTNAME} {ACCOUNT} {BRANCH} {SWIFT} {REF} {AMOUNT} {CURRENCY}", 14, top)
        top += 36
        txtQr.Name = "txtQr"
        txtQr.Multiline = True
        txtQr.AcceptsReturn = True
        txtQr.ScrollBars = ScrollBars.Vertical
        txtQr.SetBounds(14, top, 560, 132)
        pageBank.Controls.Add(txtQr)
        Dim btnQrReset As New Button() With {.Name = "btnQrReset", .Text = "Standard text"}
        btnQrReset.SetBounds(586, top, 120, 28)
        pageBank.Controls.Add(btnQrReset)
        AddHandler btnQrReset.Click, Sub() txtQr.Text = GtiDefaultQrTemplate.Replace(vbLf, vbCrLf)

        ' --- Currencies and notes ---
        AddCaption(pageNotes, "Currencies for international invoices", 14, 14, True)
        AddCaption(pageNotes, "The books are kept in " & GtiBaseCurrency() & ". Other currencies a document can be issued in (codes with a comma between them):", 14, 34)
        txtCurrencies.Name = "txtCurrencies"
        txtCurrencies.MaxLength = 60
        txtCurrencies.SetBounds(14, 56, 200, 23)
        pageNotes.Controls.Add(txtCurrencies)
        AddCaption(pageNotes, "Standard notes printed at the bottom of each document", 14, 96, True)
        top = 120
        AddNote(pageNotes, "Tax invoice", txtNoteInvoice, "txtNoteInvoice", top) : top += 86
        AddNote(pageNotes, "Quotation", txtNoteQuote, "txtNoteQuote", top) : top += 86
        AddNote(pageNotes, "Pro forma", txtNoteProforma, "txtNoteProforma", top) : top += 86
        AddNote(pageNotes, "Statement", txtNoteStatement, "txtNoteStatement", top)

        Dim btnExample As New Button() With {.Name = "btnExample", .Text = "Show an example"}
        btnExample.SetBounds(8, 520, 130, 30)
        Dim btnSave As New Button() With {.Name = "btnSave", .Text = "Save"}
        btnSave.SetBounds(566, 520, 90, 30)
        Dim btnClose As New Button() With {.Name = "btnClose", .Text = "Close"}
        btnClose.SetBounds(662, 520, 90, 30)
        Me.Controls.AddRange(New Control() {tabs, btnExample, btnSave, btnClose})
        Me.CancelButton = btnClose
        AddHandler btnClose.Click, Sub() Me.Close()
        AddHandler btnSave.Click, Sub()
                                      If SaveAll() Then MessageBox.Show("The settings have been saved.", Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Information)
                                  End Sub
        AddHandler btnExample.Click, Sub() ShowExample()
    End Sub

    Private Sub AddCaption(ByVal page As Control, ByVal text As String, ByVal x As Integer, ByVal y As Integer, Optional ByVal bold As Boolean = False)
        Dim label As New Label() With {.Text = text, .AutoSize = True}
        label.Location = New Point(x, y)
        If bold Then label.Font = New Font(Me.Font, FontStyle.Bold) Else label.ForeColor = Color.DimGray
        page.Controls.Add(label)
    End Sub

    Private Sub AddField(ByVal page As Control, ByVal caption As String, ByVal box As TextBox, ByVal name As String, ByVal top As Integer, ByVal maxLength As Integer)
        Dim label As New Label() With {.Text = caption, .AutoSize = True}
        label.Location = New Point(14, top + 4)
        box.Name = name
        box.MaxLength = maxLength
        box.SetBounds(140, top, 300, 23)
        page.Controls.Add(label)
        page.Controls.Add(box)
    End Sub

    Private Sub AddNote(ByVal page As Control, ByVal caption As String, ByVal box As TextBox, ByVal name As String, ByVal top As Integer)
        Dim label As New Label() With {.Text = caption, .AutoSize = True}
        label.Location = New Point(14, top + 4)
        box.Name = name
        box.Multiline = True
        box.AcceptsReturn = True
        box.ScrollBars = ScrollBars.Vertical
        box.MaxLength = 1500
        box.SetBounds(110, top, 612, 76)
        page.Controls.Add(label)
        page.Controls.Add(box)
    End Sub

    Private Sub AddSlot(ByVal page As Control, ByVal setting As String, ByVal x As Integer, ByVal y As Integer, ByVal width As Integer, ByVal height As Integer)
        Dim slot As New PictureSlot() With {.Setting = setting}
        slot.Box = New PictureBox() With {.Name = "pic" & setting, .BorderStyle = BorderStyle.FixedSingle, .SizeMode = PictureBoxSizeMode.Zoom, .BackColor = Color.White}
        slot.Box.SetBounds(x, y, width, height)
        ' A narrow slot gets two narrow buttons, so six slots fit next to each other.
        Dim narrow As Boolean = width < 150
        Dim btnChoose As New Button() With {.Name = "btnChoose" & setting, .Text = If(narrow, "Choose", "Choose...")}
        btnChoose.SetBounds(x, y + height + 4, If(narrow, (width - 2) \ 2, 76), 26)
        Dim btnRemove As New Button() With {.Name = "btnRemove" & setting, .Text = If(narrow, "Clear", "Remove")}
        btnRemove.SetBounds(If(narrow, x + width - (width - 2) \ 2, x + 80), y + height + 4, If(narrow, (width - 2) \ 2, 70), 26)
        page.Controls.AddRange(New Control() {slot.Box, btnChoose, btnRemove})
        slots.Add(slot)
        AddHandler btnChoose.Click, Sub()
                                        Using dialog As New OpenFileDialog()
                                            dialog.Title = "Choose a picture"
                                            dialog.Filter = "Pictures (*.png;*.jpg;*.jpeg;*.bmp;*.gif)|*.png;*.jpg;*.jpeg;*.bmp;*.gif"
                                            If dialog.ShowDialog(Me) <> DialogResult.OK Then Exit Sub
                                            SetSlotFile(slot, dialog.FileName)
                                        End Using
                                    End Sub
        AddHandler btnRemove.Click, Sub()
                                        slot.Bytes = Nothing
                                        slot.Changed = True
                                        ShowSlot(slot)
                                    End Sub
    End Sub

    ''' <summary>Puts a picture file into a slot (also used by the tests).</summary>
    Public Function SetPicture(ByVal setting As String, ByVal fileName As String) As Boolean
        For Each slot As PictureSlot In slots
            If slot.Setting = setting Then Return SetSlotFile(slot, fileName)
        Next
        Return False
    End Function

    Private Function SetSlotFile(ByVal slot As PictureSlot, ByVal fileName As String) As Boolean
        Try
            slot.Bytes = GtiPictureForStorage(fileName)
            slot.Changed = True
            ShowSlot(slot)
            Return True
        Catch ex As Exception
            MessageBox.Show("This file is not a picture the program can read." & vbCrLf & vbCrLf & ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Exclamation)
            Return False
        End Try
    End Function

    Private Sub ShowSlot(ByVal slot As PictureSlot)
        Dim old As Image = slot.Box.Image
        slot.Box.Image = GtiImageFromBytes(slot.Bytes)
        If old IsNot Nothing Then old.Dispose()
    End Sub

    Protected Overrides Sub OnLoad(ByVal e As EventArgs)
        MyBase.OnLoad(e)
        GtiForgetSettings()
        chkLayout.Checked = GtiUseNewLayout()
        chkWatermark.Checked = GtiSettingOn("WatermarkOn", True)
        chkLogoRight.Checked = GtiLogoOnRight()
        numStrength.Value = GtiWatermarkStrength()
        txtFooter.Text = GtiSetting("FooterText", "")
        For Each slot As PictureSlot In slots
            slot.Bytes = GtiSettingBytes(slot.Setting)
            slot.Changed = False
            ShowSlot(slot)
        Next
        Dim bank As GtiBankDetails = GtiBank()
        txtBank.Text = bank.BankName
        txtAccountName.Text = bank.AccountName
        txtAccountNumber.Text = bank.AccountNumber
        txtBranch.Text = bank.BranchCode
        txtAccountType.Text = bank.AccountType
        txtSwift.Text = bank.SwiftCode
        chkBank.Checked = GtiSettingOn("PrintBank", True)
        chkQr.Checked = GtiSettingOn("PrintQr", True)
        Dim template As String = GtiSetting("QrTemplate", "")
        If Trim(template) = "" Then template = GtiDefaultQrTemplate
        txtQr.Text = template.Replace(vbCrLf, vbLf).Replace(vbLf, vbCrLf)
        txtCurrencies.Text = GtiSetting("DocumentCurrencies", "USD,GBP,EUR")
        txtNoteInvoice.Text = GtiSetting("NoteINVOICE", "")
        txtNoteQuote.Text = GtiSetting("NoteQUOTATION", "")
        txtNoteProforma.Text = GtiSetting("NotePROFORMA", "")
        txtNoteStatement.Text = GtiSetting("NoteSTATEMENT", "")
    End Sub

    Private Function SaveAll() As Boolean
        Dim codes As New List(Of String)
        For Each code As String In txtCurrencies.Text.Split(","c)
            Dim clean As String = UCase(Trim(code))
            If clean = "" Then Continue For
            If clean.Length <> 3 Then
                MessageBox.Show("A currency code has three letters, for example USD. Please check: " & clean, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Exclamation)
                Return False
            End If
            If Not codes.Contains(clean) Then codes.Add(clean)
        Next
        Try
            Cursor = Cursors.WaitCursor
            GtiSaveSetting("NewDocumentLayout", If(chkLayout.Checked, "Y", "N"))
            GtiSaveSetting("WatermarkOn", If(chkWatermark.Checked, "Y", "N"))
            GtiSaveSetting("LogoPosition", If(chkLogoRight.Checked, "right", "left"))
            GtiSaveSetting("WatermarkStrength", CInt(numStrength.Value).ToString())
            GtiSaveSetting("FooterText", Trim(txtFooter.Text))
            For Each slot As PictureSlot In slots
                If slot.Changed Then
                    GtiSaveSettingBytes(slot.Setting, slot.Bytes)
                    slot.Changed = False
                End If
            Next
            GtiSaveSetting("BankName", Trim(txtBank.Text))
            GtiSaveSetting("BankAccountName", Trim(txtAccountName.Text))
            GtiSaveSetting("BankAccountNumber", Trim(txtAccountNumber.Text))
            GtiSaveSetting("BankBranchCode", Trim(txtBranch.Text))
            GtiSaveSetting("BankAccountType", Trim(txtAccountType.Text))
            GtiSaveSetting("BankSwift", Trim(txtSwift.Text))
            GtiSaveSetting("PrintBank", If(chkBank.Checked, "Y", "N"))
            GtiSaveSetting("PrintQr", If(chkQr.Checked, "Y", "N"))
            Dim template As String = txtQr.Text.Replace(vbCrLf, vbLf).Trim()
            GtiSaveSetting("QrTemplate", If(template = GtiDefaultQrTemplate, "", template))
            GtiSaveSetting("DocumentCurrencies", String.Join(",", codes.ToArray()))
            GtiSaveSetting("NoteINVOICE", txtNoteInvoice.Text.Trim())
            GtiSaveSetting("NoteQUOTATION", txtNoteQuote.Text.Trim())
            GtiSaveSetting("NotePROFORMA", txtNoteProforma.Text.Trim())
            GtiSaveSetting("NoteSTATEMENT", txtNoteStatement.Text.Trim())
            GtiLogActivity("GtiSettings", "Documents and Branding settings changed")
            Cursor = Cursors.Default
            Return True
        Catch ex As Exception
            Cursor = Cursors.Default
            MessageBox.Show("The settings could not be saved." & vbCrLf & vbCrLf & ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
            Return False
        End Try
    End Function

    ' Shows the newest invoice with the settings as they are on the screen (they are saved first).
    Private Sub ShowExample()
        If Not SaveAll() Then Exit Sub
        Try
            Dim number As Long = CLng(GtiNumber(GtiScalar("SELECT TOP 1 InvoiceNumber FROM CustomerSalesMain ORDER BY TransDate DESC, InvoiceNumber DESC")))
            Dim job As GtiPrintJob = If(number > 0, GtiDocumentJob(number, GtiDocInvoice), Nothing)
            If job Is Nothing Then
                MessageBox.Show("There is no invoice yet to show as an example.", Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Information)
                Exit Sub
            End If
            frmGtiDocumentViewer.ShowJob(Me, job)
        Catch ex As Exception
            MessageBox.Show("The example could not be shown." & vbCrLf & vbCrLf & ex.Message, Me.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

End Class
