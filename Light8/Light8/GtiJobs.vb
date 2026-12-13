Imports System.Data.OleDb
Imports System.Drawing.Drawing2D
Imports System.Drawing.Imaging
Imports System.IO
Imports CommonLibrary.Commons

''' <summary>
''' Phase 3 (job operations): job sheets with labour, materials, photos and sign-off, the tool register,
''' the serial number and warranty register, and material purchases per project.
''' Only adds tables; nothing that existed before is changed.
''' </summary>
Module GtiJobs

#Region "Constants"

    Public Const GtiJobNew As String = "New"
    Public Const GtiJobAssigned As String = "Assigned"
    Public Const GtiJobInProgress As String = "In progress"
    Public Const GtiJobCompleted As String = "Completed"
    Public Const GtiJobReviewed As String = "Reviewed"

    ''' <summary>A job sheet holds at most this many photos.</summary>
    Public Const GtiMaxJobPhotos As Integer = 5

    Public ReadOnly Property GtiJobStatuses As String()
        Get
            Return New String() {GtiJobNew, GtiJobAssigned, GtiJobInProgress, GtiJobCompleted, GtiJobReviewed}
        End Get
    End Property

    Public ReadOnly Property GtiJobTypes As String()
        Get
            Return New String() {"Installation", "Maintenance", "Repair", "Inspection", "Other"}
        End Get
    End Property

    Public Const GtiToolWithEmployee As String = "Employee"
    Public Const GtiToolOnJob As String = "Job sheet"
    Public Const GtiToolOnProject As String = "Project"

    Public Function GtiIsTechnician() As Boolean
        Return GtiCurrentAccessLevel = GtiLevelTechnician
    End Function

#End Region

#Region "Schema"

    Public Sub GtiEnsureJobSchema()
        If Not GtiTableExists("GtiJobSheets") Then
            GtiExecute("CREATE TABLE GtiJobSheets (" _
                & "JobNumber INT NOT NULL PRIMARY KEY, " _
                & "JobDate SMALLDATETIME NOT NULL DEFAULT GETDATE(), " _
                & "CustomerNumber NVARCHAR(35) NOT NULL DEFAULT '', " _
                & "CustomerName NVARCHAR(350) NOT NULL DEFAULT '', " _
                & "ProjectNumber INT NOT NULL DEFAULT 0, " _
                & "SiteName NVARCHAR(200) NOT NULL DEFAULT '', " _
                & "SiteAddress NVARCHAR(500) NOT NULL DEFAULT '', " _
                & "ContactName NVARCHAR(150) NOT NULL DEFAULT '', " _
                & "ContactPhone NVARCHAR(70) NOT NULL DEFAULT '', " _
                & "JobType NVARCHAR(40) NOT NULL DEFAULT '', " _
                & "Description NVARCHAR(MAX) NOT NULL DEFAULT '', " _
                & "Technician NVARCHAR(150) NOT NULL DEFAULT '', " _
                & "ScheduledDate SMALLDATETIME NULL, " _
                & "Status NVARCHAR(20) NOT NULL DEFAULT 'New', " _
                & "WorkDone NVARCHAR(MAX) NOT NULL DEFAULT '', " _
                & "Notes NVARCHAR(MAX) NOT NULL DEFAULT '', " _
                & "StartedOn DATETIME NULL, " _
                & "CompletedOn DATETIME NULL, " _
                & "Latitude FLOAT NULL, " _
                & "Longitude FLOAT NULL, " _
                & "LocationText NVARCHAR(300) NOT NULL DEFAULT '', " _
                & "SignedBy NVARCHAR(150) NOT NULL DEFAULT '', " _
                & "SignedOn DATETIME NULL, " _
                & "Signature VARBINARY(MAX) NULL, " _
                & "CreatedBy NVARCHAR(150) NOT NULL DEFAULT '', " _
                & "CreatedOn DATETIME NOT NULL DEFAULT GETDATE(), " _
                & "ChangedBy NVARCHAR(150) NOT NULL DEFAULT '', " _
                & "ChangedOn DATETIME NOT NULL DEFAULT GETDATE())")
        End If

        If Not GtiTableExists("GtiJobLabour") Then
            GtiExecute("CREATE TABLE GtiJobLabour (" _
                & "LabourId INT IDENTITY(1,1) NOT NULL PRIMARY KEY, " _
                & "JobNumber INT NOT NULL, " _
                & "WorkDate SMALLDATETIME NULL, " _
                & "Person NVARCHAR(150) NOT NULL DEFAULT '', " _
                & "Hours FLOAT NOT NULL DEFAULT 0, " _
                & "Notes NVARCHAR(300) NOT NULL DEFAULT '')")
            GtiExecute("CREATE INDEX IX_GtiJobLabour_Job ON GtiJobLabour (JobNumber)")
        End If

        If Not GtiTableExists("GtiJobMaterials") Then
            GtiExecute("CREATE TABLE GtiJobMaterials (" _
                & "MaterialId INT IDENTITY(1,1) NOT NULL PRIMARY KEY, " _
                & "JobNumber INT NOT NULL, " _
                & "Description NVARCHAR(300) NOT NULL DEFAULT '', " _
                & "Quantity FLOAT NOT NULL DEFAULT 0, " _
                & "Unit NVARCHAR(20) NOT NULL DEFAULT '', " _
                & "Notes NVARCHAR(300) NOT NULL DEFAULT '')")
            GtiExecute("CREATE INDEX IX_GtiJobMaterials_Job ON GtiJobMaterials (JobNumber)")
        End If

        If Not GtiTableExists("GtiJobPhotos") Then
            GtiExecute("CREATE TABLE GtiJobPhotos (" _
                & "PhotoId INT IDENTITY(1,1) NOT NULL PRIMARY KEY, " _
                & "JobNumber INT NOT NULL, " _
                & "Caption NVARCHAR(200) NOT NULL DEFAULT '', " _
                & "Photo VARBINARY(MAX) NOT NULL, " _
                & "Thumbnail VARBINARY(MAX) NOT NULL, " _
                & "TakenOn DATETIME NOT NULL DEFAULT GETDATE(), " _
                & "UploadedBy NVARCHAR(150) NOT NULL DEFAULT '')")
            GtiExecute("CREATE INDEX IX_GtiJobPhotos_Job ON GtiJobPhotos (JobNumber)")
        End If

        If Not GtiTableExists("GtiTools") Then
            GtiExecute("CREATE TABLE GtiTools (" _
                & "ToolId INT IDENTITY(1,1) NOT NULL PRIMARY KEY, " _
                & "ToolCode NVARCHAR(35) NOT NULL DEFAULT '', " _
                & "ToolName NVARCHAR(150) NOT NULL DEFAULT '', " _
                & "Category NVARCHAR(100) NOT NULL DEFAULT '', " _
                & "SerialNumber NVARCHAR(100) NOT NULL DEFAULT '', " _
                & "Condition NVARCHAR(50) NOT NULL DEFAULT '', " _
                & "DateAcquired SMALLDATETIME NULL, " _
                & "Cost FLOAT NOT NULL DEFAULT 0, " _
                & "Notes NVARCHAR(500) NOT NULL DEFAULT '', " _
                & "Status NVARCHAR(20) NOT NULL DEFAULT 'Active', " _
                & "AssetCode NVARCHAR(35) NOT NULL DEFAULT '')")
            ' The tools that are already in the asset register are taken over once, so they do not have to be typed again.
            If GtiTableExists("Assets") Then
                GtiExecute("INSERT INTO GtiTools (ToolCode, ToolName, Category, Condition, DateAcquired, Cost, Notes, AssetCode) " _
                    & "SELECT a.AssetCode, a.AssetName, 'Tools', ISNULL(a.Condition, ''), a.DateAcquired, ISNULL(a.CostPrice, 0), " _
                    & "LEFT(ISNULL(a.Model, ''), 500), a.AssetCode FROM Assets a WHERE UPPER(LTRIM(RTRIM(a.Category))) IN ('TOOLS', 'TOOL') " _
                    & "AND a.DisposalDate IS NULL ORDER BY a.AssetCode")
            End If
        End If

        If Not GtiTableExists("GtiToolAllocations") Then
            GtiExecute("CREATE TABLE GtiToolAllocations (" _
                & "AllocationId INT IDENTITY(1,1) NOT NULL PRIMARY KEY, " _
                & "ToolId INT NOT NULL, " _
                & "AllocatedType NVARCHAR(12) NOT NULL DEFAULT 'Employee', " _
                & "EmployeeName NVARCHAR(150) NOT NULL DEFAULT '', " _
                & "JobNumber INT NOT NULL DEFAULT 0, " _
                & "ProjectNumber INT NOT NULL DEFAULT 0, " _
                & "DateOut SMALLDATETIME NOT NULL DEFAULT GETDATE(), " _
                & "DateReturned SMALLDATETIME NULL, " _
                & "ReturnCondition NVARCHAR(50) NOT NULL DEFAULT '', " _
                & "Notes NVARCHAR(300) NOT NULL DEFAULT '', " _
                & "UserName NVARCHAR(150) NOT NULL DEFAULT '')")
            GtiExecute("CREATE INDEX IX_GtiToolAllocations_Tool ON GtiToolAllocations (ToolId)")
        End If

        If Not GtiTableExists("GtiEquipment") Then
            GtiExecute("CREATE TABLE GtiEquipment (" _
                & "EquipmentId INT IDENTITY(1,1) NOT NULL PRIMARY KEY, " _
                & "Description NVARCHAR(300) NOT NULL DEFAULT '', " _
                & "Make NVARCHAR(100) NOT NULL DEFAULT '', " _
                & "Model NVARCHAR(100) NOT NULL DEFAULT '', " _
                & "SerialNumber NVARCHAR(100) NOT NULL DEFAULT '', " _
                & "InvoiceNumber INT NOT NULL DEFAULT 0, " _
                & "InvoiceDate SMALLDATETIME NULL, " _
                & "CustomerNumber NVARCHAR(35) NOT NULL DEFAULT '', " _
                & "CustomerName NVARCHAR(350) NOT NULL DEFAULT '', " _
                & "ProjectNumber INT NOT NULL DEFAULT 0, " _
                & "JobNumber INT NOT NULL DEFAULT 0, " _
                & "WarrantyMonths INT NOT NULL DEFAULT 0, " _
                & "WarrantyStart SMALLDATETIME NULL, " _
                & "WarrantyEnd SMALLDATETIME NULL, " _
                & "SupplierName NVARCHAR(250) NOT NULL DEFAULT '', " _
                & "SupplierInvoice NVARCHAR(60) NOT NULL DEFAULT '', " _
                & "Notes NVARCHAR(500) NOT NULL DEFAULT '', " _
                & "FlaggedOn DATETIME NOT NULL DEFAULT GETDATE(), " _
                & "UserName NVARCHAR(150) NOT NULL DEFAULT '')")
        End If

        If Not GtiTableExists("GtiProjectMaterials") Then
            GtiExecute("CREATE TABLE GtiProjectMaterials (" _
                & "MaterialId INT IDENTITY(1,1) NOT NULL PRIMARY KEY, " _
                & "ProjectNumber INT NOT NULL, " _
                & "Description NVARCHAR(450) NOT NULL DEFAULT '', " _
                & "Unit NVARCHAR(20) NOT NULL DEFAULT '', " _
                & "QuotedQty FLOAT NOT NULL DEFAULT 0, " _
                & "QuoteNumber INT NOT NULL DEFAULT 0, " _
                & "Notes NVARCHAR(300) NOT NULL DEFAULT '')")
            GtiExecute("CREATE INDEX IX_GtiProjectMaterials_Project ON GtiProjectMaterials (ProjectNumber)")
        End If

        If Not GtiTableExists("GtiMaterialPurchases") Then
            GtiExecute("CREATE TABLE GtiMaterialPurchases (" _
                & "PurchaseId INT IDENTITY(1,1) NOT NULL PRIMARY KEY, " _
                & "MaterialId INT NOT NULL, " _
                & "ProjectNumber INT NOT NULL, " _
                & "PurchaseDate SMALLDATETIME NOT NULL DEFAULT GETDATE(), " _
                & "Supplier NVARCHAR(250) NOT NULL DEFAULT '', " _
                & "OrderNumber INT NOT NULL DEFAULT 0, " _
                & "SupplierInvoice NVARCHAR(60) NOT NULL DEFAULT '', " _
                & "Quantity FLOAT NOT NULL DEFAULT 0, " _
                & "UnitCost FLOAT NOT NULL DEFAULT 0, " _
                & "Notes NVARCHAR(300) NOT NULL DEFAULT '', " _
                & "UserName NVARCHAR(150) NOT NULL DEFAULT '', " _
                & "SavedOn DATETIME NOT NULL DEFAULT GETDATE())")
            GtiExecute("CREATE INDEX IX_GtiMaterialPurchases_Material ON GtiMaterialPurchases (MaterialId)")
        End If
        ' 'Order' = written by a purchase order, 'Manual' = typed on the project materials screen.
        GtiAddColumn("GtiMaterialPurchases", "Source", "NVARCHAR(10) NOT NULL DEFAULT 'Manual'")
        ' A purchase order can be linked to the project it buys for.
        GtiAddColumn("PurchasesOrderMain", "ProjectNumber", "INT NOT NULL DEFAULT 0")
    End Sub

#End Region

#Region "Database helpers for long text and pictures"

    ''' <summary>
    ''' Runs a statement inside an optional transaction. Pictures (Byte arrays) and long texts are passed with
    ''' their long OLE DB types, which the normal helper does not do.
    ''' </summary>
    Public Function GtiRunLong(ByVal transaction As OleDbTransaction, ByVal sql As String, ByVal ParamArray args As Object()) As Integer
        Using cmd As New OleDbCommand(sql, cnn, transaction)
            GtiAddLongParameters(cmd, args)
            Return cmd.ExecuteNonQuery()
        End Using
    End Function

    Public Function GtiScalarLong(ByVal transaction As OleDbTransaction, ByVal sql As String, ByVal ParamArray args As Object()) As Object
        Using cmd As New OleDbCommand(sql, cnn, transaction)
            GtiAddLongParameters(cmd, args)
            Return cmd.ExecuteScalar()
        End Using
    End Function

    Private Sub GtiAddLongParameters(ByVal cmd As OleDbCommand, ByVal args As Object())
        If args Is Nothing Then Exit Sub
        For Each arg As Object In args
            If TypeOf arg Is Byte() Then
                Dim bytes As Byte() = DirectCast(arg, Byte())
                Dim p As OleDbParameter = cmd.Parameters.Add("?", OleDbType.LongVarBinary, Math.Max(1, bytes.Length))
                p.Value = bytes
            ElseIf TypeOf arg Is String AndAlso DirectCast(arg, String).Length > 2000 Then
                Dim text As String = DirectCast(arg, String)
                Dim p As OleDbParameter = cmd.Parameters.Add("?", OleDbType.LongVarWChar, text.Length)
                p.Value = text
            ElseIf TypeOf arg Is GtiNullBinary Then
                Dim p As OleDbParameter = cmd.Parameters.Add("?", OleDbType.LongVarBinary, 1)
                p.Value = DBNull.Value
            Else
                cmd.Parameters.AddWithValue("?", If(arg, DBNull.Value))
            End If
        Next
    End Sub

    ''' <summary>Marks an empty picture parameter, so the database receives a NULL of the right type.</summary>
    Public Class GtiNullBinary
    End Class

    ''' <summary>A date for the database ('yyyy-MM-dd'), or NULL.</summary>
    Public Function GtiDbDate(ByVal value As Date?) As Object
        If Not value.HasValue Then Return DBNull.Value
        Return value.Value.ToString("yyyy-MM-dd")
    End Function

    Public Function GtiDbDateTime(ByVal value As Date?) As Object
        If Not value.HasValue Then Return DBNull.Value
        Return value.Value.ToString("yyyy-MM-dd HH:mm:ss")
    End Function

    Public Function GtiToDate(ByVal value As Object) As Date?
        If value Is Nothing OrElse IsDBNull(value) Then Return Nothing
        If TypeOf value Is Date Then Return CDate(value)
        Dim result As Date
        If Date.TryParse(value.ToString(), result) Then Return result
        Return Nothing
    End Function

    Public Function GtiDateText(ByVal value As Object, Optional ByVal format As String = "dd-MM-yyyy") As String
        Dim d As Date? = GtiToDate(value)
        If Not d.HasValue Then Return ""
        Return d.Value.ToString(format)
    End Function

#End Region

#Region "Pictures"

    ''' <summary>
    ''' Makes a JPEG no larger than the given size from a picture. Photos from a phone or camera are several megabytes;
    ''' they are stored reduced so the database stays small and the lists open quickly.
    ''' </summary>
    Public Function GtiResizeToJpeg(ByVal source As Image, ByVal maxSide As Integer, Optional ByVal quality As Long = 82) As Byte()
        Dim scale As Double = Math.Min(1.0, maxSide / CDbl(Math.Max(source.Width, source.Height)))
        Dim width As Integer = Math.Max(1, CInt(Math.Round(source.Width * scale)))
        Dim height As Integer = Math.Max(1, CInt(Math.Round(source.Height * scale)))
        Using bmp As New Bitmap(width, height, PixelFormat.Format24bppRgb)
            Using g As Graphics = Graphics.FromImage(bmp)
                g.Clear(Color.White)
                g.InterpolationMode = InterpolationMode.HighQualityBicubic
                g.SmoothingMode = SmoothingMode.HighQuality
                g.PixelOffsetMode = PixelOffsetMode.HighQuality
                g.DrawImage(source, 0, 0, width, height)
            End Using
            Using stream As New MemoryStream()
                Dim codec As ImageCodecInfo = Nothing
                For Each c As ImageCodecInfo In ImageCodecInfo.GetImageEncoders()
                    If c.FormatID = ImageFormat.Jpeg.Guid Then codec = c
                Next
                If codec Is Nothing Then
                    bmp.Save(stream, ImageFormat.Jpeg)
                Else
                    Using parameters As New EncoderParameters(1)
                        parameters.Param(0) = New EncoderParameter(Imaging.Encoder.Quality, quality)
                        bmp.Save(stream, codec, parameters)
                    End Using
                End If
                Return stream.ToArray()
            End Using
        End Using
    End Function

    ''' <summary>Opens a picture file and turns it the right way up (phones store the rotation separately).</summary>
    Public Function GtiLoadPicture(ByVal bytes As Byte()) As Image
        Dim copy As Image
        Using stream As New MemoryStream(bytes)
            Using loaded As Image = Image.FromStream(stream)
                copy = New Bitmap(loaded)
                Const orientationId As Integer = &H112
                If Array.IndexOf(loaded.PropertyIdList, orientationId) >= 0 Then
                    Select Case loaded.GetPropertyItem(orientationId).Value(0)
                        Case 3 : copy.RotateFlip(RotateFlipType.Rotate180FlipNone)
                        Case 6 : copy.RotateFlip(RotateFlipType.Rotate90FlipNone)
                        Case 8 : copy.RotateFlip(RotateFlipType.Rotate270FlipNone)
                    End Select
                End If
            End Using
        End Using
        Return copy
    End Function

    Public Function GtiImageFromBytes(ByVal value As Object) As Image
        If value Is Nothing OrElse IsDBNull(value) Then Return Nothing
        Dim bytes As Byte() = TryCast(value, Byte())
        If bytes Is Nothing OrElse bytes.Length = 0 Then Return Nothing
        Try
            Using stream As New MemoryStream(bytes)
                Using loaded As Image = Image.FromStream(stream)
                    Return New Bitmap(loaded)
                End Using
            End Using
        Catch ex As Exception
            Return Nothing
        End Try
    End Function

#End Region

#Region "Lists used by several screens"

    ''' <summary>Login names of the users, technicians first.</summary>
    Public Function GtiUserNames() As List(Of String)
        Dim names As New List(Of String)
        For Each row As DataRow In GtiTable("SELECT UserName FROM Users ORDER BY CASE WHEN AccessLevel = ? THEN 0 ELSE 1 END, UserName", GtiLevelTechnician).Rows
            names.Add(Convert.ToString(row(0)))
        Next
        Return names
    End Function

    ''' <summary>Names of the employees, for labour lines and tool allocation.</summary>
    Public Function GtiEmployeeNames() As List(Of String)
        Dim names As New List(Of String)
        If Not GtiTableExists("EmployeeMaster") Then Return names
        For Each row As DataRow In GtiTable("SELECT LTRIM(RTRIM(ISNULL(FirstName, '') + ' ' + ISNULL(LastName, ''))) FROM EmployeeMaster " _
                & "WHERE ISNULL(Status, 'ACTIVE') <> 'DISCHARGED' ORDER BY FirstName, LastName").Rows
            Dim name As String = Trim(Convert.ToString(row(0)))
            If name <> "" AndAlso Not names.Contains(name) Then names.Add(name)
        Next
        Return names
    End Function

    ''' <summary>"number - name" of a project, or an empty text.</summary>
    Public Function GtiProjectCaption(ByVal projectNumber As Integer) As String
        If projectNumber <= 0 Then Return ""
        Dim name As Object = GtiScalar("SELECT ContractName FROM ProjectsMain WHERE ContractNumber = ?", projectNumber)
        If name Is Nothing OrElse IsDBNull(name) Then Return projectNumber.ToString()
        Return projectNumber & " - " & Convert.ToString(name)
    End Function

    ''' <summary>Total hours booked on a job sheet.</summary>
    Public Function GtiJobHours(ByVal jobNumber As Integer) As Double
        Return GtiNumber(GtiScalar("SELECT SUM(Hours) FROM GtiJobLabour WHERE JobNumber = ?", jobNumber))
    End Function

    ''' <summary>Warranty state of a registered item on a given day.</summary>
    Public Function GtiWarrantyStatus(ByVal warrantyStart As Date?, ByVal warrantyEnd As Date?, ByVal months As Integer) As String
        If months <= 0 OrElse Not warrantyEnd.HasValue Then Return "No warranty"
        If warrantyStart.HasValue AndAlso warrantyStart.Value.Date > Date.Today Then Return "Not started"
        If warrantyEnd.Value.Date < Date.Today Then Return "Expired"
        If warrantyEnd.Value.Date <= Date.Today.AddDays(30) Then Return "Expires in 30 days"
        Return "In warranty"
    End Function

#End Region

#Region "Project materials"

    ''' <summary>Quantity of a project material that was bought so far. One purchase order or one purchase can be left out (when it is being saved again).</summary>
    Public Function GtiMaterialBought(ByVal materialId As Integer, Optional ByVal exceptOrder As Integer = 0, Optional ByVal exceptPurchaseId As Integer = 0) As Double
        Return GtiNumber(GtiScalar("SELECT SUM(Quantity) FROM GtiMaterialPurchases WHERE MaterialId = ? AND PurchaseId <> ? " _
            & "AND NOT (Source = 'Order' AND OrderNumber = ? AND ? > 0)", materialId, exceptPurchaseId, exceptOrder, exceptOrder))
    End Function

    Public Function GtiQuantityText(ByVal value As Double) As String
        Return value.ToString("#,##0.##")
    End Function

    ''' <summary>
    ''' The warnings for buying a quantity of a project material: more than was quoted, or what looks like the same purchase twice.
    ''' An empty list means there is nothing to warn about.
    ''' </summary>
    Public Function GtiPurchaseWarnings(ByVal materialId As Integer, ByVal quantity As Double, ByVal supplier As String, ByVal supplierInvoice As String,
                                        ByVal orderNumber As Integer, Optional ByVal exceptPurchaseId As Integer = 0) As List(Of String)
        Dim warnings As New List(Of String)
        Dim material As DataTable = GtiTable("SELECT Description, Unit, QuotedQty FROM GtiProjectMaterials WHERE MaterialId = ?", materialId)
        If material.Rows.Count = 0 Then Return warnings
        Dim description As String = Trim(Convert.ToString(material.Rows(0)("Description")))
        Dim unit As String = Trim(Convert.ToString(material.Rows(0)("Unit")))
        Dim quoted As Double = GtiNumber(material.Rows(0)("QuotedQty"))
        Dim bought As Double = GtiMaterialBought(materialId, orderNumber, exceptPurchaseId)

        ' 1. Over-ordering
        If bought + quantity > quoted + 0.0001 Then
            warnings.Add("OVER THE QUOTED QUANTITY - " & description & vbCrLf _
                & "   Quoted: " & GtiQuantityText(quoted) & " " & unit & "    Already bought: " & GtiQuantityText(bought) & "    This purchase: " & GtiQuantityText(quantity) & vbCrLf _
                & "   That is " & GtiQuantityText(bought + quantity - quoted) & " " & unit & " more than was quoted.")
        End If

        ' 2. Buying the same thing twice
        Dim earlier As DataTable = GtiTable("SELECT PurchaseDate, Supplier, OrderNumber, SupplierInvoice, Quantity, Source FROM GtiMaterialPurchases " _
            & "WHERE MaterialId = ? AND PurchaseId <> ? AND NOT (Source = 'Order' AND OrderNumber = ? AND ? > 0) ORDER BY PurchaseDate DESC, PurchaseId DESC",
            materialId, exceptPurchaseId, orderNumber, orderNumber)
        For Each row As DataRow In earlier.Rows
            Dim reason As String = ""
            Dim sameInvoice As Boolean = Trim(supplierInvoice) <> "" AndAlso String.Equals(Trim(Convert.ToString(row("SupplierInvoice"))), Trim(supplierInvoice), StringComparison.OrdinalIgnoreCase)
            Dim sameSupplier As Boolean = Trim(supplier) <> "" AndAlso String.Equals(Trim(Convert.ToString(row("Supplier"))), Trim(supplier), StringComparison.OrdinalIgnoreCase)
            Dim days As Double = Math.Abs((Date.Today - CDate(row("PurchaseDate")).Date).TotalDays)
            If sameInvoice Then
                reason = "the same supplier invoice number"
            ElseIf sameSupplier AndAlso Math.Abs(GtiNumber(row("Quantity")) - quantity) < 0.0001 Then
                reason = "the same quantity from the same supplier"
            ElseIf days <= 7 Then
                reason = "bought in the last 7 days"
            End If
            If reason = "" Then Continue For
            Dim order As Integer = CInt(GtiNumber(row("OrderNumber")))
            warnings.Add("POSSIBLE DUPLICATE - " & description & " (" & reason & ")" & vbCrLf _
                & "   Already bought on " & GtiDateText(row("PurchaseDate")) & ": " & GtiQuantityText(GtiNumber(row("Quantity"))) & " " & unit _
                & If(Trim(Convert.ToString(row("Supplier"))) = "", "", " from " & Trim(Convert.ToString(row("Supplier")))) _
                & If(order > 0, ", order " & order, "") _
                & If(Trim(Convert.ToString(row("SupplierInvoice"))) = "", "", ", supplier invoice " & Trim(Convert.ToString(row("SupplierInvoice")))) & ".")
            Exit For    ' one duplicate warning per material is enough
        Next
        Return warnings
    End Function

    ''' <summary>Shows purchase warnings and asks whether to go on. True when there are none or the user accepts them.</summary>
    Public Function GtiConfirmPurchaseWarnings(ByVal owner As IWin32Window, ByVal warnings As List(Of String), ByVal title As String) As Boolean
        If warnings Is Nothing OrElse warnings.Count = 0 Then Return True
        Dim text As String = "Please check before you buy:" & vbCrLf & vbCrLf & String.Join(vbCrLf & vbCrLf, warnings.ToArray()) & vbCrLf & vbCrLf & "Do you want to save it anyway?"
        Return MessageBox.Show(owner, text, title, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) = DialogResult.Yes
    End Function

#End Region

#Region "Small export helper"

    ''' <summary>Saves a grid as a file that opens in Excel.</summary>
    Public Sub GtiExportGrid(ByVal owner As Form, ByVal grid As DataGridView, ByVal suggestedName As String)
        If grid.Rows.Count = 0 Then Exit Sub
        Using dialog As New SaveFileDialog()
            dialog.Filter = "Excel file (*.csv)|*.csv"
            dialog.FileName = suggestedName & " " & Date.Today.ToString("yyyy-MM-dd") & ".csv"
            If dialog.ShowDialog(owner) <> DialogResult.OK Then Exit Sub
            Try
                Dim text As New System.Text.StringBuilder()
                Dim cells As New List(Of String)
                For Each column As DataGridViewColumn In grid.Columns
                    If column.Visible Then cells.Add(GtiCsv(column.HeaderText))
                Next
                text.AppendLine(String.Join(",", cells.ToArray()))
                For Each row As DataGridViewRow In grid.Rows
                    If row.IsNewRow Then Continue For
                    cells.Clear()
                    For Each column As DataGridViewColumn In grid.Columns
                        If Not column.Visible Then Continue For
                        Dim value As Object = row.Cells(column.Index).Value
                        If TypeOf value Is Decimal OrElse TypeOf value Is Double Then
                            cells.Add(Convert.ToDouble(value).ToString("0.00", Globalization.CultureInfo.InvariantCulture))
                        ElseIf TypeOf value Is Date Then
                            cells.Add(CDate(value).ToString("yyyy-MM-dd"))
                        Else
                            cells.Add(GtiCsv(Convert.ToString(value)))
                        End If
                    Next
                    text.AppendLine(String.Join(",", cells.ToArray()))
                Next
                File.WriteAllText(dialog.FileName, text.ToString(), New System.Text.UTF8Encoding(True))
                MessageBox.Show("The list was saved to:" & vbCrLf & dialog.FileName, owner.Text, MessageBoxButtons.OK, MessageBoxIcon.Information)
            Catch ex As Exception
                MessageBox.Show("The file could not be saved." & vbCrLf & vbCrLf & ex.Message, owner.Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
            End Try
        End Using
    End Sub

    Private Function GtiCsv(ByVal value As String) As String
        ' A leading = + - @ would be read by Excel as a formula.
        If value.Length > 0 AndAlso "=+-@".IndexOf(value(0)) >= 0 Then value = "'" & value
        Return """" & value.Replace("""", """""") & """"
    End Function

#End Region

End Module
