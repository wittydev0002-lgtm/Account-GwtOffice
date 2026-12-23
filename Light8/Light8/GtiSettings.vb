Imports System.Data.OleDb
Imports System.Drawing.Drawing2D
Imports System.Drawing.Imaging
Imports System.IO
Imports CommonLibrary.Commons

''' <summary>
''' Milestone 4: the settings that belong to the company database (branding, bank and QR details, folders),
''' document currencies and the tables that go with them. The settings are kept in the database, so every
''' computer that uses the company shows the same logo and bank details.
''' </summary>
Module GtiSettings

#Region "Schema"

    ''' <summary>Adds the Milestone 4 tables. Only adds; nothing that exists is changed.</summary>
    Public Sub GtiEnsureDocumentSchema()
        If Not GtiTableExists("GtiSettings") Then
            GtiExecute("CREATE TABLE GtiSettings (" _
                & "SettingName NVARCHAR(60) NOT NULL PRIMARY KEY, " _
                & "TextValue NVARCHAR(MAX) NOT NULL DEFAULT '', " _
                & "BinaryValue VARBINARY(MAX) NULL, " _
                & "ChangedOn DATETIME NOT NULL DEFAULT GETDATE(), " _
                & "ChangedBy NVARCHAR(100) NOT NULL DEFAULT '')")
        End If

        ' Currency of a document. Kept in its own table, because the older screens delete and re-insert
        ' the document row when a document is edited.
        If Not GtiTableExists("GtiDocumentCurrency") Then
            GtiExecute("CREATE TABLE GtiDocumentCurrency (" _
                & "DocumentType NVARCHAR(20) NOT NULL, " _
                & "DocumentNumber INT NOT NULL, " _
                & "Currency NVARCHAR(3) NOT NULL DEFAULT '', " _
                & "ExchangeRate FLOAT NOT NULL DEFAULT 1, " _
                & "ChangedOn DATETIME NOT NULL DEFAULT GETDATE(), " _
                & "ChangedBy NVARCHAR(100) NOT NULL DEFAULT '', " _
                & "CONSTRAINT PK_GtiDocumentCurrency PRIMARY KEY (DocumentType, DocumentNumber))")
        End If

        If Not GtiTableExists("GtiAttachments") Then
            GtiExecute("CREATE TABLE GtiAttachments (" _
                & "AttachmentId INT IDENTITY(1,1) NOT NULL PRIMARY KEY, " _
                & "RecordType NVARCHAR(30) NOT NULL, " _
                & "RecordKey NVARCHAR(60) NOT NULL, " _
                & "FileName NVARCHAR(260) NOT NULL, " _
                & "FileSize INT NOT NULL DEFAULT 0, " _
                & "Note NVARCHAR(200) NOT NULL DEFAULT '', " _
                & "Content VARBINARY(MAX) NOT NULL, " _
                & "AddedOn DATETIME NOT NULL DEFAULT GETDATE(), " _
                & "AddedBy NVARCHAR(100) NOT NULL DEFAULT '')")
            GtiExecute("CREATE INDEX IX_GtiAttachments_Record ON GtiAttachments (RecordType, RecordKey)")
        End If

        If Not GtiTableExists("GtiFilingLog") Then
            GtiExecute("CREATE TABLE GtiFilingLog (" _
                & "FilingId INT IDENTITY(1,1) NOT NULL PRIMARY KEY, " _
                & "FilingMonth NVARCHAR(7) NOT NULL, " _
                & "FiledOn DATETIME NOT NULL DEFAULT GETDATE(), " _
                & "FiledBy NVARCHAR(100) NOT NULL DEFAULT '', " _
                & "Folder NVARCHAR(400) NOT NULL DEFAULT '', " _
                & "Documents INT NOT NULL DEFAULT 0, " _
                & "Summary NVARCHAR(1000) NOT NULL DEFAULT '')")
        End If

        GtiEnsureDocumentPictureSchema()
        GtiEnsureQuoteExtraSchema()
    End Sub

#End Region

#Region "Settings"

    Private ReadOnly settingCache As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)
    Private ReadOnly binaryCache As New Dictionary(Of String, Byte())(StringComparer.OrdinalIgnoreCase)
    Private cacheDatabase As String = ""

    ' The settings are read once per company; logging in to another company starts again.
    Private Sub CheckCache()
        Dim current As String = ""
        Try
            current = cnn.DataSource & "|" & cnn.Database
        Catch ex As Exception
        End Try
        If current <> cacheDatabase Then
            settingCache.Clear()
            binaryCache.Clear()
            cacheDatabase = current
        End If
    End Sub

    Public Sub GtiForgetSettings()
        settingCache.Clear()
        binaryCache.Clear()
    End Sub

    Public Function GtiSetting(ByVal name As String, Optional ByVal defaultValue As String = "") As String
        CheckCache()
        Dim value As String = Nothing
        If Not settingCache.TryGetValue(name, value) Then
            value = Nothing
            Try
                Dim found As Object = GtiScalar("SELECT TextValue FROM GtiSettings WHERE SettingName = ?", name)
                If found IsNot Nothing AndAlso Not IsDBNull(found) Then value = Convert.ToString(found)
            Catch ex As Exception
                value = Nothing
            End Try
            settingCache(name) = value
        End If
        If value Is Nothing Then Return defaultValue
        Return value
    End Function

    Public Function GtiSettingOn(ByVal name As String, Optional ByVal defaultValue As Boolean = False) As Boolean
        Dim value As String = GtiSetting(name, If(defaultValue, "Y", "N"))
        Return String.Equals(Trim(value), "Y", StringComparison.OrdinalIgnoreCase)
    End Function

    Public Function GtiSettingNumber(ByVal name As String, ByVal defaultValue As Double) As Double
        Dim value As String = Trim(GtiSetting(name, ""))
        Dim result As Double
        If value <> "" AndAlso Double.TryParse(value, Globalization.NumberStyles.Any, Globalization.CultureInfo.InvariantCulture, result) Then Return result
        Return defaultValue
    End Function

    Public Sub GtiSaveSetting(ByVal name As String, ByVal value As String)
        If value Is Nothing Then value = ""
        Dim changed As Integer = GtiRunLong(Nothing, "UPDATE GtiSettings SET TextValue = ?, ChangedOn = GETDATE(), ChangedBy = ? WHERE SettingName = ?",
            value, strUserName & "", name)
        If changed = 0 Then
            GtiRunLong(Nothing, "INSERT INTO GtiSettings (SettingName, TextValue, ChangedBy) VALUES (?, ?, ?)", name, value, strUserName & "")
        End If
        CheckCache()
        settingCache(name) = value
    End Sub

    ''' <summary>A stored picture or file, or Nothing.</summary>
    Public Function GtiSettingBytes(ByVal name As String) As Byte()
        CheckCache()
        Dim value As Byte() = Nothing
        If binaryCache.TryGetValue(name, value) Then Return value
        Try
            Dim found As Object = GtiScalar("SELECT BinaryValue FROM GtiSettings WHERE SettingName = ?", name)
            value = TryCast(found, Byte())
            If value IsNot Nothing AndAlso value.Length = 0 Then value = Nothing
        Catch ex As Exception
            value = Nothing
        End Try
        binaryCache(name) = value
        Return value
    End Function

    Public Sub GtiSaveSettingBytes(ByVal name As String, ByVal value As Byte())
        Dim parameter As Object = If(value Is Nothing OrElse value.Length = 0, CObj(New GtiNullBinary()), CObj(value))
        Dim changed As Integer = GtiRunLong(Nothing, "UPDATE GtiSettings SET BinaryValue = ?, ChangedOn = GETDATE(), ChangedBy = ? WHERE SettingName = ?",
            parameter, strUserName & "", name)
        If changed = 0 Then
            GtiRunLong(Nothing, "INSERT INTO GtiSettings (SettingName, BinaryValue, ChangedBy) VALUES (?, ?, ?)", name, parameter, strUserName & "")
        End If
        CheckCache()
        binaryCache(name) = If(value Is Nothing OrElse value.Length = 0, Nothing, value)
    End Sub

#End Region

#Region "Company details"

    ''' <summary>The company row, read fresh so a change in Organization Settings shows at once.</summary>
    Public Function GtiCompanyRow() As DataRow
        Try
            Dim table As DataTable = GtiTable("SELECT TOP 1 * FROM Company")
            If table.Rows.Count > 0 Then Return table.Rows(0)
        Catch ex As Exception
        End Try
        Return Nothing
    End Function

    Public Function GtiText(ByVal row As DataRow, ByVal column As String) As String
        If row Is Nothing OrElse Not row.Table.Columns.Contains(column) Then Return ""
        If IsDBNull(row(column)) Then Return ""
        Return Trim(Convert.ToString(row(column)))
    End Function

#End Region

#Region "Branding"

    Public Const GtiMaxFooterLogos As Integer = 6

    ''' <summary>
    ''' The company logo for documents: the one saved under Documents and Branding, or else the picture file
    ''' named in Organization Settings. The caller owns the picture and disposes it.
    ''' </summary>
    Public Function GtiLogoImage() As Image
        Dim picture As Image = GtiImageFromBytes(GtiSettingBytes("LogoImage"))
        If picture IsNot Nothing Then Return picture
        Try
            If Not String.IsNullOrEmpty(strLogoPath) AndAlso File.Exists(strLogoPath) Then Return GtiImageFromBytes(File.ReadAllBytes(strLogoPath))
        Catch ex As Exception
        End Try
        Return Nothing
    End Function

    ''' <summary>True when the logo is printed on the right, under the document number; False for the top left corner.</summary>
    Public Function GtiLogoOnRight() As Boolean
        Return GtiSetting("LogoPosition", "right") <> "left"
    End Function

    ''' <summary>The picture behind the text of a page: an own watermark picture, or else the logo. Nothing when switched off.</summary>
    Public Function GtiWatermarkImage() As Image
        If Not GtiSettingOn("WatermarkOn", True) Then Return Nothing
        Dim picture As Image = GtiImageFromBytes(GtiSettingBytes("WatermarkImage"))
        If picture IsNot Nothing Then Return picture
        Return GtiLogoImage()
    End Function

    ''' <summary>Strength of the watermark in percent (5 = hardly visible, 30 = strong).</summary>
    Public Function GtiWatermarkStrength() As Integer
        Return CInt(Math.Max(3, Math.Min(40, GtiSettingNumber("WatermarkStrength", 10))))
    End Function

    ''' <summary>The dealer or brand logos printed at the bottom of every page. The caller disposes them.</summary>
    Public Function GtiFooterLogos() As List(Of Image)
        Dim logos As New List(Of Image)
        For i As Integer = 1 To GtiMaxFooterLogos
            Dim picture As Image = GtiImageFromBytes(GtiSettingBytes("FooterLogo" & i))
            If picture IsNot Nothing Then logos.Add(picture)
        Next
        Return logos
    End Function

    ''' <summary>Draws a picture faded, centred in an area. Used for the watermark.</summary>
    Public Sub GtiDrawFaded(ByVal g As Graphics, ByVal picture As Image, ByVal area As RectangleF, ByVal strengthPercent As Integer)
        If picture Is Nothing Then Exit Sub
        Dim scale As Single = Math.Min(area.Width / picture.Width, area.Height / picture.Height)
        Dim width As Single = picture.Width * scale
        Dim height As Single = picture.Height * scale
        Dim target As New RectangleF(area.Left + (area.Width - width) / 2, area.Top + (area.Height - height) / 2, width, height)
        Using attributes As New ImageAttributes()
            Dim matrix As New ColorMatrix()
            matrix.Matrix33 = strengthPercent / 100.0F
            attributes.SetColorMatrix(matrix, ColorMatrixFlag.Default, ColorAdjustType.Bitmap)
            Dim points As PointF() = {New PointF(target.Left, target.Top), New PointF(target.Right, target.Top), New PointF(target.Left, target.Bottom)}
            Dim oldMode As InterpolationMode = g.InterpolationMode
            g.InterpolationMode = InterpolationMode.HighQualityBicubic
            g.DrawImage(picture, points, New RectangleF(0, 0, picture.Width, picture.Height), GraphicsUnit.Pixel, attributes)
            g.InterpolationMode = oldMode
        End Using
    End Sub

    ''' <summary>
    ''' A stored copy of a picture file for documents: at most 1600 pixels wide, PNG so a logo keeps its sharp edges
    ''' and its transparent background.
    ''' </summary>
    Public Function GtiPictureForStorage(ByVal fileName As String, Optional ByVal maxSide As Integer = 1600) As Byte()
        Using source As Image = GtiLoadPicture(File.ReadAllBytes(fileName))
            Dim scale As Double = Math.Min(1.0, maxSide / CDbl(Math.Max(source.Width, source.Height)))
            Dim width As Integer = Math.Max(1, CInt(Math.Round(source.Width * scale)))
            Dim height As Integer = Math.Max(1, CInt(Math.Round(source.Height * scale)))
            Using bmp As New Bitmap(width, height, PixelFormat.Format32bppArgb)
                Using g As Graphics = Graphics.FromImage(bmp)
                    g.Clear(Color.Transparent)
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality
                    g.DrawImage(source, 0, 0, width, height)
                End Using
                Using stream As New MemoryStream()
                    bmp.Save(stream, ImageFormat.Png)
                    Return stream.ToArray()
                End Using
            End Using
        End Using
    End Function

#End Region

#Region "Bank details and QR"

    ''' <summary>Bank details printed on invoices and statements.</summary>
    Public Class GtiBankDetails
        Public BankName As String = ""
        Public AccountName As String = ""
        Public AccountNumber As String = ""
        Public BranchCode As String = ""
        Public AccountType As String = ""
        Public SwiftCode As String = ""

        Public ReadOnly Property IsEmpty As Boolean
            Get
                Return Trim(BankName & AccountNumber) = ""
            End Get
        End Property
    End Class

    ''' <summary>
    ''' The bank details saved under Documents and Branding. Until they are saved there, the active company bank
    ''' account of the older bank setup is used.
    ''' </summary>
    Public Function GtiBank() As GtiBankDetails
        Dim bank As New GtiBankDetails()
        bank.BankName = Trim(GtiSetting("BankName"))
        bank.AccountName = Trim(GtiSetting("BankAccountName"))
        bank.AccountNumber = Trim(GtiSetting("BankAccountNumber"))
        bank.BranchCode = Trim(GtiSetting("BankBranchCode"))
        bank.AccountType = Trim(GtiSetting("BankAccountType"))
        bank.SwiftCode = Trim(GtiSetting("BankSwift"))
        If Not bank.IsEmpty Then Return bank
        Try
            If GtiTableExists("SystemCoyBanks") Then
                Dim hasSwift As Boolean = GtiColumnExists("SystemCoyBanks", "SwiftCode")
                Dim table As DataTable = GtiTable("SELECT TOP 1 b.BankName, c.AccountName, c.AccountNumber, c.BankCode, c.AccountType" _
                    & If(hasSwift, ", c.SwiftCode", ", '' AS SwiftCode") _
                    & " FROM SystemCoyBanks c LEFT JOIN SystemBanks b ON b.BankCode = c.BankCode WHERE c.Status = 'ACTIVE' ORDER BY c.TransactionId")
                If table.Rows.Count > 0 Then
                    bank.BankName = GtiText(table.Rows(0), "BankName")
                    bank.AccountName = GtiText(table.Rows(0), "AccountName")
                    bank.AccountNumber = GtiText(table.Rows(0), "AccountNumber")
                    bank.BranchCode = GtiText(table.Rows(0), "BankCode")
                    bank.AccountType = GtiText(table.Rows(0), "AccountType")
                    bank.SwiftCode = GtiText(table.Rows(0), "SwiftCode")
                End If
            End If
        Catch ex As Exception
        End Try
        Return bank
    End Function

    Public Const GtiDefaultQrTemplate As String = "Payment to {COMPANY}" & vbLf & "Bank: {BANK}" & vbLf & "Account name: {ACCOUNTNAME}" & vbLf _
        & "Account number: {ACCOUNT}" & vbLf & "Branch code: {BRANCH}" & vbLf & "SWIFT: {SWIFT}" & vbLf & "Reference: {REF}" & vbLf & "Amount: {CURRENCY} {AMOUNT}"

    ''' <summary>
    ''' The text inside the payment QR code. The template comes from Documents and Branding; it is either the bank
    ''' details as text, or a payment link of the bank with the reference and the amount filled in.
    ''' </summary>
    Public Function GtiQrText(ByVal reference As String, ByVal amount As Double, ByVal currency As String) As String
        Dim template As String = GtiSetting("QrTemplate", "")
        If Trim(template) = "" Then template = GtiDefaultQrTemplate
        Dim bank As GtiBankDetails = GtiBank()
        Dim isLink As Boolean = Trim(template).StartsWith("http", StringComparison.OrdinalIgnoreCase)
        Dim values As New Dictionary(Of String, String) From {
            {"{COMPANY}", Trim(strCompanyName & "")}, {"{BANK}", bank.BankName}, {"{ACCOUNTNAME}", bank.AccountName},
            {"{ACCOUNT}", bank.AccountNumber}, {"{BRANCH}", bank.BranchCode}, {"{SWIFT}", bank.SwiftCode},
            {"{REF}", reference}, {"{CURRENCY}", currency},
            {"{AMOUNT}", amount.ToString("0.00", Globalization.CultureInfo.InvariantCulture)}}
        Dim text As String = template.Replace(vbCrLf, vbLf)
        For Each pair As KeyValuePair(Of String, String) In values
            text = text.Replace(pair.Key, If(isLink, Uri.EscapeDataString(pair.Value), pair.Value))
        Next
        If Not isLink Then
            ' A line whose value is empty (for example no SWIFT code) is left out.
            Dim lines As New List(Of String)
            For Each line As String In text.Split(ChrW(10))
                If Trim(line).EndsWith(":") Then Continue For
                lines.Add(line)
            Next
            text = String.Join(vbLf, lines.ToArray())
        End If
        Return text
    End Function

    ''' <summary>The QR picture for a text, or Nothing when it cannot be made. The caller disposes it.</summary>
    Public Function GtiQrImage(ByVal text As String) As Image
        If Trim(text) = "" Then Return Nothing
        Try
            Using generator As New QRCoder.QRCodeGenerator()
                Using data As QRCoder.QRCodeData = generator.CreateQrCode(text, QRCoder.QRCodeGenerator.ECCLevel.M)
                    Using code As New QRCoder.QRCode(data)
                        Return code.GetGraphic(8, Color.Black, Color.White, True)
                    End Using
                End Using
            End Using
        Catch ex As Exception
            Return Nothing
        End Try
    End Function

#End Region

#Region "Currencies"

    ''' <summary>Currency of the books.</summary>
    Public Function GtiBaseCurrency() As String
        Dim code As String = UCase(Trim(GtiSetting("BaseCurrency", "")))
        If code = "" Then code = "ZAR"
        Return code
    End Function

    ''' <summary>Currencies a document can be issued in: the currency of the books first.</summary>
    Public Function GtiDocumentCurrencies() As String()
        Dim list As New List(Of String)
        list.Add(GtiBaseCurrency())
        For Each code As String In GtiSetting("DocumentCurrencies", "USD,GBP,EUR").Split(","c)
            Dim clean As String = UCase(Trim(code))
            If clean.Length = 3 AndAlso Not list.Contains(clean) Then list.Add(clean)
        Next
        Return list.ToArray()
    End Function

    Public Function GtiCurrencySymbol(ByVal code As String) As String
        Select Case UCase(Trim(code & ""))
            Case "ZAR", "RAND", "" : Return "R"
            Case "USD" : Return "$"
            Case "GBP" : Return ChrW(&HA3)
            Case "EUR" : Return ChrW(&H20AC)
            Case Else : Return UCase(Trim(code))
        End Select
    End Function

    ''' <summary>The last rate that was used for a currency (units of the book currency for one unit of it).</summary>
    Public Function GtiLastRate(ByVal code As String) As Double
        Return GtiSettingNumber("Rate" & UCase(Trim(code)), 0)
    End Function

    ''' <summary>Currency and rate of a document. A document without an entry is in the currency of the books.</summary>
    Public Sub GtiGetDocumentCurrency(ByVal documentType As String, ByVal documentNumber As Long, ByRef currency As String, ByRef rate As Double)
        currency = GtiBaseCurrency()
        rate = 1
        Try
            Dim table As DataTable = GtiTable("SELECT Currency, ExchangeRate FROM GtiDocumentCurrency WHERE DocumentType = ? AND DocumentNumber = ?",
                UCase(documentType), CInt(documentNumber))
            If table.Rows.Count = 0 Then Exit Sub
            Dim code As String = UCase(GtiText(table.Rows(0), "Currency"))
            Dim value As Double = GtiNumber(table.Rows(0)("ExchangeRate"))
            If code = "" OrElse code = GtiBaseCurrency() OrElse value <= 0 Then Exit Sub
            currency = code
            rate = value
        Catch ex As Exception
        End Try
    End Sub

    Public Sub GtiSetDocumentCurrency(ByVal documentType As String, ByVal documentNumber As Long, ByVal currency As String, ByVal rate As Double)
        currency = UCase(Trim(currency & ""))
        GtiExecute("DELETE FROM GtiDocumentCurrency WHERE DocumentType = ? AND DocumentNumber = ?", UCase(documentType), CInt(documentNumber))
        If currency = "" OrElse currency = GtiBaseCurrency() Then
            GtiLogActivity("GtiDocumentCurrency", documentType & " " & documentNumber & " set to " & GtiBaseCurrency())
            Exit Sub
        End If
        GtiExecute("INSERT INTO GtiDocumentCurrency (DocumentType, DocumentNumber, Currency, ExchangeRate, ChangedBy) VALUES (?, ?, ?, ?, ?)",
            UCase(documentType), CInt(documentNumber), currency, rate, strUserName & "")
        GtiSaveSetting("Rate" & currency, rate.ToString("0.######", Globalization.CultureInfo.InvariantCulture))
        GtiLogActivity("GtiDocumentCurrency", documentType & " " & documentNumber & " set to " & currency & " at rate " & rate.ToString("0.####"))
    End Sub

    ''' <summary>An amount as it is printed: 1,234.56 with the symbol of the currency in front.</summary>
    Public Function GtiMoney(ByVal amount As Double, Optional ByVal currency As String = Nothing) As String
        Dim text As String = Math.Round(amount, 2).ToString("#,##0.00")
        If currency Is Nothing Then Return text
        Return GtiCurrencySymbol(currency) & " " & text
    End Function

#End Region

#Region "Folders"

    ''' <summary>A folder under the user's Documents for the files the program writes (PDF, filing, backups).</summary>
    Public Function GtiDefaultFolder(ByVal name As String) As String
        Return Path.Combine(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "GTI Air"), name)
    End Function

    ''' <summary>Folder setting of this computer. Folders differ per computer, so they are kept in the Data folder, not in the database.</summary>
    Public Function GtiLocalSetting(ByVal name As String, ByVal defaultValue As String) As String
        Try
            Dim file As String = Path.Combine(Path.Combine(Application.StartupPath, "Data"), "GtiLocal.txt")
            If IO.File.Exists(file) Then
                For Each line As String In IO.File.ReadAllLines(file)
                    Dim index As Integer = line.IndexOf("="c)
                    If index > 0 AndAlso String.Equals(line.Substring(0, index), name, StringComparison.OrdinalIgnoreCase) Then
                        Dim value As String = line.Substring(index + 1)
                        If Trim(value) <> "" Then Return value
                    End If
                Next
            End If
        Catch ex As Exception
        End Try
        Return defaultValue
    End Function

    Public Sub GtiSaveLocalSetting(ByVal name As String, ByVal value As String)
        Dim folder As String = Path.Combine(Application.StartupPath, "Data")
        Dim file As String = Path.Combine(folder, "GtiLocal.txt")
        Dim lines As New List(Of String)
        If IO.File.Exists(file) Then
            For Each line As String In IO.File.ReadAllLines(file)
                Dim index As Integer = line.IndexOf("="c)
                If index > 0 AndAlso String.Equals(line.Substring(0, index), name, StringComparison.OrdinalIgnoreCase) Then Continue For
                If Trim(line) <> "" Then lines.Add(line)
            Next
        End If
        lines.Add(name & "=" & value)
        If Not Directory.Exists(folder) Then Directory.CreateDirectory(folder)
        IO.File.WriteAllLines(file, lines.ToArray())
    End Sub

    ''' <summary>Removes the characters a file name may not contain.</summary>
    Public Function GtiSafeFileName(ByVal name As String) As String
        Dim text As String = name & ""
        For Each c As Char In Path.GetInvalidFileNameChars()
            text = text.Replace(c, "-"c)
        Next
        text = Trim(text).TrimEnd("."c)
        If text.Length > 120 Then text = text.Substring(0, 120)
        If text = "" Then text = "file"
        Return text
    End Function

#End Region

End Module
