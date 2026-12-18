// Light8 for GTI Air - setup program.
// Copies the program to a folder, keeps the settings of an earlier installation, makes the shortcuts
// and registers the uninstaller. The program files are embedded in this exe as "payload.zip".
// Build: see build-setup.cmd in this folder.
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.Win32;

static class Program
{
    public const string ProductName = "Light8 for GTI Air";
    public const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\GTIAirLight8";

    [STAThread]
    static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        if (args.Length > 0 && args[0].ToLowerInvariant() == "/uninstall") { Uninstaller.Run(); return; }
        Application.Run(new SetupForm());
    }

    public static string Version()
    {
        Version v = Assembly.GetExecutingAssembly().GetName().Version;
        return v.Major + "." + v.Minor + "." + v.Build;
    }

    public static string InstalledFolder()
    {
        using (RegistryKey key = Registry.CurrentUser.OpenSubKey(UninstallKey))
        {
            return key == null ? "" : Convert.ToString(key.GetValue("InstallLocation", ""));
        }
    }

    public static bool HasDotNet48()
    {
        using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full"))
        {
            return key != null && Convert.ToInt32(key.GetValue("Release", 0)) >= 528040;
        }
    }

    public static bool IsRunning(string folder)
    {
        foreach (string name in new string[] { "Light8", "Light8Mobile" })
            foreach (Process p in Process.GetProcessesByName(name))
            {
                try { if (string.Equals(Path.GetDirectoryName(p.MainModule.FileName).TrimEnd('\\'), folder.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return true; }
                catch { }
            }
        return false;
    }

    public static void Shortcut(string linkFile, string target, string description)
    {
        Type shellType = Type.GetTypeFromProgID("WScript.Shell");
        object shell = Activator.CreateInstance(shellType);
        object link = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { linkFile });
        Type t = link.GetType();
        t.InvokeMember("TargetPath", BindingFlags.SetProperty, null, link, new object[] { target });
        t.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, link, new object[] { Path.GetDirectoryName(target) });
        t.InvokeMember("Description", BindingFlags.SetProperty, null, link, new object[] { description });
        t.InvokeMember("Save", BindingFlags.InvokeMethod, null, link, null);
    }

    public static string StartMenuFolder() { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "GTI Air"); }
    public static string Desktop() { return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); }
    public static string Startup() { return Environment.GetFolderPath(Environment.SpecialFolder.Startup); }
    public const string LinkMain = "Light8 GTI Air.lnk";
    public const string LinkMobile = "Light8 Mobile Job Sheets.lnk";
}

class SetupForm : Form
{
    TextBox txtFolder = new TextBox();
    CheckBox chkDesktop = new CheckBox();
    CheckBox chkMobile = new CheckBox();
    CheckBox chkStart = new CheckBox();
    Button btnInstall = new Button();
    Button btnClose = new Button();
    ProgressBar bar = new ProgressBar();
    Label lblStatus = new Label();

    public SetupForm()
    {
        Text = Program.ProductName + " - Setup";
        Font = new Font("Segoe UI", 9f);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(560, 330);

        Label title = new Label();
        title.Text = Program.ProductName;
        title.Font = new Font("Segoe UI", 15f, FontStyle.Bold);
        title.SetBounds(20, 14, 520, 32);
        Label version = new Label();
        version.Text = "Version " + Program.Version() + ". This installs the program on this computer. Your data stays in the database; nothing in the database is changed by the setup.";
        version.ForeColor = Color.DimGray;
        version.SetBounds(22, 50, 520, 36);

        Label lblFolder = new Label();
        lblFolder.Text = "Install in this folder";
        lblFolder.SetBounds(22, 98, 300, 18);
        string previous = Program.InstalledFolder();
        txtFolder.Name = "txtFolder";
        txtFolder.Text = previous != "" ? previous : @"C:\GTI Air\Light8";
        txtFolder.SetBounds(22, 118, 420, 24);
        Button btnBrowse = new Button();
        btnBrowse.Text = "Browse...";
        btnBrowse.SetBounds(450, 116, 88, 27);
        btnBrowse.Click += delegate
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = "Choose the folder for the program";
                if (dialog.ShowDialog(this) == DialogResult.OK) txtFolder.Text = Path.Combine(dialog.SelectedPath, "Light8");
            }
        };

        chkDesktop.Name = "chkDesktop";
        chkDesktop.Text = "Put a shortcut for Light8 on the desktop";
        chkDesktop.Checked = true;
        chkDesktop.SetBounds(22, 156, 500, 22);
        chkMobile.Name = "chkMobile";
        chkMobile.Text = "Also a shortcut for Light8 Mobile Job Sheets (only on the PC that serves the phones)";
        chkMobile.SetBounds(22, 180, 520, 22);
        chkStart.Name = "chkStart";
        chkStart.Text = "Start Light8 Mobile Job Sheets when Windows starts (only on that PC)";
        chkStart.SetBounds(22, 204, 520, 22);

        bar.SetBounds(22, 240, 516, 16);
        lblStatus.Name = "lblStatus";
        lblStatus.ForeColor = Color.DimGray;
        lblStatus.SetBounds(22, 260, 516, 18);
        lblStatus.Text = previous != "" ? "An earlier installation was found. It will be updated; the connection and settings are kept." : "";

        btnInstall.Name = "btnInstall";
        btnInstall.Text = previous != "" ? "Update" : "Install";
        btnInstall.SetBounds(346, 288, 94, 30);
        btnInstall.Click += delegate { Install(); };
        btnClose.Name = "btnClose";
        btnClose.Text = "Close";
        btnClose.SetBounds(446, 288, 94, 30);
        btnClose.Click += delegate { Close(); };
        AcceptButton = btnInstall;

        Controls.AddRange(new Control[] { title, version, lblFolder, txtFolder, btnBrowse, chkDesktop, chkMobile, chkStart, bar, lblStatus, btnInstall, btnClose });
    }

    public string LastMessage = "";

    void Say(string text, MessageBoxIcon icon)
    {
        LastMessage = text;
        if (Environment.GetEnvironmentVariable("LIGHT8_SETUP_QUIET") == "1") return;
        MessageBox.Show(this, text, Text, MessageBoxButtons.OK, icon);
    }

    public bool Install()
    {
        string folder = txtFolder.Text.Trim().TrimEnd('\\');
        if (folder.Length < 4 || !Path.IsPathRooted(folder)) { Say("Please enter a folder, for example C:\\GTI Air\\Light8.", MessageBoxIcon.Information); return false; }
        if (Program.IsRunning(folder)) { Say("Light8 is running from this folder. Please close Light8 (and Light8 Mobile Job Sheets) and click the button again.", MessageBoxIcon.Warning); return false; }
        if (!Program.HasDotNet48())
        {
            LastMessage = "no .NET 4.8";
            if (Environment.GetEnvironmentVariable("LIGHT8_SETUP_QUIET") != "1" &&
                MessageBox.Show(this, "This computer does not have Microsoft .NET Framework 4.8, which Light8 needs.\r\n\r\nIt is part of Windows 10 and 11 with the normal Windows updates. You can install it from Microsoft (search for \".NET Framework 4.8 runtime\").\r\n\r\nInstall Light8 anyway?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return false;
        }
        btnInstall.Enabled = false;
        Cursor = Cursors.WaitCursor;
        try
        {
            Directory.CreateDirectory(folder);
            int kept = 0;
            using (Stream payload = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"))
            using (ZipArchive zip = new ZipArchive(payload, ZipArchiveMode.Read))
            {
                bar.Maximum = zip.Entries.Count;
                bar.Value = 0;
                foreach (ZipArchiveEntry entry in zip.Entries)
                {
                    bar.Value += 1;
                    string relative = entry.FullName.Replace('/', '\\');
                    string target = Path.GetFullPath(Path.Combine(folder, relative));
                    if (!target.StartsWith(folder + "\\", StringComparison.OrdinalIgnoreCase)) continue;
                    if (relative.EndsWith("\\")) { Directory.CreateDirectory(target); continue; }
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    // The Data folder holds this computer's connection and settings: never replace what is there.
                    if (relative.StartsWith("Data\\", StringComparison.OrdinalIgnoreCase) && File.Exists(target)) { kept += 1; continue; }
                    lblStatus.Text = relative;
                    if (bar.Value % 10 == 0) Application.DoEvents();
                    if (File.Exists(target)) File.SetAttributes(target, FileAttributes.Normal);
                    entry.ExtractToFile(target, true);
                }
            }

            string exe = Path.Combine(folder, "Light8.exe");
            string mobile = Path.Combine(folder, "Light8Mobile.exe");
            Directory.CreateDirectory(Program.StartMenuFolder());
            Program.Shortcut(Path.Combine(Program.StartMenuFolder(), Program.LinkMain), exe, "Light8 accounting and job operations");
            Program.Shortcut(Path.Combine(Program.StartMenuFolder(), Program.LinkMobile), mobile, "Job sheets on the technicians' phones");
            if (chkDesktop.Checked) Program.Shortcut(Path.Combine(Program.Desktop(), Program.LinkMain), exe, "Light8 accounting and job operations");
            if (chkMobile.Checked) Program.Shortcut(Path.Combine(Program.Desktop(), Program.LinkMobile), mobile, "Job sheets on the technicians' phones");
            string startLink = Path.Combine(Program.Startup(), Program.LinkMobile);
            if (chkStart.Checked) Program.Shortcut(startLink, mobile, "Job sheets on the technicians' phones");

            string uninstaller = Path.Combine(folder, "Uninstall-Light8.exe");
            string self = Assembly.GetExecutingAssembly().Location;
            if (!string.Equals(self, uninstaller, StringComparison.OrdinalIgnoreCase)) File.Copy(self, uninstaller, true);
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(Program.UninstallKey))
            {
                key.SetValue("DisplayName", Program.ProductName);
                key.SetValue("DisplayVersion", Program.Version());
                key.SetValue("Publisher", "GTI Air");
                key.SetValue("InstallLocation", folder);
                key.SetValue("DisplayIcon", exe);
                key.SetValue("UninstallString", "\"" + uninstaller + "\" /uninstall");
                key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }

            lblStatus.Text = "Finished.";
            Cursor = Cursors.Default;
            btnInstall.Enabled = true;
            string done = "Light8 has been installed in:\r\n" + folder + "\r\n\r\n";
            done += kept > 0 ? "The connection and settings of the earlier installation were kept." : "Start Light8 and click \"Database connection...\" on the login window to connect this computer to your database.";
            Say(done, MessageBoxIcon.Information);
            return true;
        }
        catch (Exception ex)
        {
            Cursor = Cursors.Default;
            btnInstall.Enabled = true;
            lblStatus.Text = "";
            Say("The installation did not complete.\r\n\r\n" + ex.Message + "\r\n\r\nClose Light8 if it is open, or choose another folder, and try again.", MessageBoxIcon.Error);
            return false;
        }
    }
}

static class Uninstaller
{
    public static void Run()
    {
        string folder = Program.InstalledFolder().TrimEnd('\\');
        bool quiet = Environment.GetEnvironmentVariable("LIGHT8_SETUP_QUIET") == "1";
        if (folder == "" || !File.Exists(Path.Combine(folder, "Light8.exe")))
        {
            if (!quiet) MessageBox.Show("Light8 is not installed for this Windows user.", Program.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (!quiet && MessageBox.Show("Remove Light8 from this computer?\r\n\r\n" + folder + "\r\n\r\nThe database is not touched. The Data folder with this computer's connection and settings is kept.",
                Program.ProductName, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        if (Program.IsRunning(folder))
        {
            if (!quiet) MessageBox.Show("Light8 is running. Please close it first.", Program.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        foreach (string link in new string[] {
            Path.Combine(Program.StartMenuFolder(), Program.LinkMain), Path.Combine(Program.StartMenuFolder(), Program.LinkMobile),
            Path.Combine(Program.Desktop(), Program.LinkMain), Path.Combine(Program.Desktop(), Program.LinkMobile), Path.Combine(Program.Startup(), Program.LinkMobile) })
        {
            try { if (File.Exists(link)) File.Delete(link); } catch { }
        }
        try { if (Directory.Exists(Program.StartMenuFolder()) && Directory.GetFileSystemEntries(Program.StartMenuFolder()).Length == 0) Directory.Delete(Program.StartMenuFolder()); } catch { }
        string self = Assembly.GetExecutingAssembly().Location;
        foreach (string entry in Directory.GetFileSystemEntries(folder))
        {
            if (string.Equals(Path.GetFileName(entry), "Data", StringComparison.OrdinalIgnoreCase)) continue;
            if (string.Equals(entry, self, StringComparison.OrdinalIgnoreCase)) continue;
            try
            {
                if (Directory.Exists(entry)) Directory.Delete(entry, true);
                else { File.SetAttributes(entry, FileAttributes.Normal); File.Delete(entry); }
            }
            catch { }
        }
        Registry.CurrentUser.DeleteSubKeyTree(Program.UninstallKey, false);
        if (!quiet) MessageBox.Show("Light8 has been removed.", Program.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Information);
        // This exe cannot delete itself while it runs: a short command does it afterwards.
        if (string.Equals(Path.GetDirectoryName(self).TrimEnd('\\'), folder, StringComparison.OrdinalIgnoreCase))
        {
            ProcessStartInfo info = new ProcessStartInfo("cmd.exe", "/c ping -n 3 127.0.0.1 >nul & del \"" + self + "\"");
            info.CreateNoWindow = true;
            info.UseShellExecute = false;
            Process.Start(info);
        }
    }
}
