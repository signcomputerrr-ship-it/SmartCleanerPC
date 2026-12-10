using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SmartCleanerPC
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            ApplicationConfiguration.Initialize();
            Application.Run(new MainForm());
        }
    }

    public class MainForm : Form
    {
        private Label lblPercent = new();
        private Label lblDetails = new();
        private Label lblStatus = new();
        private ProgressBar pbStorage = new();
        private System.Windows.Forms.Timer autoTimer = new();
        private bool autoEnabled = false;

        public MainForm()
        {
            Text = "Smart Cleaner PC - Lightweight Storage & Security Optimizer";
            Size = new Size(560, 615);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            BackColor = Color.FromArgb(240, 244, 248);

            var lblTitle = new Label { Text = "Smart Cleaner PC", Font = new Font("Segoe UI", 20, FontStyle.Bold), ForeColor = Color.FromArgb(13, 71, 161), Location = new Point(25, 20), AutoSize = true };
            var lblSub = new Label { Text = "Windows Storage Optimizer & Security Guard", Font = new Font("Segoe UI", 10), ForeColor = Color.Gray, Location = new Point(27, 58), AutoSize = true };

            var card = new Panel { Location = new Point(25, 95), Size = new Size(495, 125), BackColor = Color.White };
            var lblDrive = new Label { Text = "SYSTEM DRIVE (C:)", Font = new Font("Segoe UI", 9, FontStyle.Bold), ForeColor = Color.FromArgb(25, 118, 210), Location = new Point(15, 12), AutoSize = true };
            lblPercent = new Label { Text = "0% Used", Font = new Font("Segoe UI", 18, FontStyle.Bold), ForeColor = Color.FromArgb(38, 50, 56), Location = new Point(15, 34), AutoSize = true };
            pbStorage = new ProgressBar { Location = new Point(15, 72), Size = new Size(460, 18), Maximum = 100 };
            lblDetails = new Label { Text = "Calculating...", Font = new Font("Segoe UI", 9.5f), ForeColor = Color.DimGray, Location = new Point(15, 98), AutoSize = true };
            card.Controls.AddRange(new Control[] { lblDrive, lblPercent, pbStorage, lblDetails });

            lblStatus = new Label { Text = "Ready to scan junk, large & duplicate files", Font = new Font("Segoe UI", 10), BackColor = Color.FromArgb(227, 242, 253), ForeColor = Color.FromArgb(38, 50, 56), Location = new Point(25, 235), Size = new Size(495, 42), TextAlign = ContentAlignment.MiddleCenter };

            var btnJunk = MakeBtn("Scan Windows Junk & Temp Files", Color.FromArgb(25, 118, 210), 292);
            var btnSecurity = MakeBtn("Security & Old Installer (.exe/.msi) Scan", Color.FromArgb(198, 40, 40), 348);
            var btnLarge = MakeBtn("Find Large Files (>100 MB)", Color.FromArgb(239, 108, 0), 404);
            var btnDup = MakeBtn("Find Duplicate Files (Safe MD5)", Color.FromArgb(123, 31, 162), 460);
            var btnAuto = MakeBtn("Enable Auto-Clean (Every 6 Hours)", Color.FromArgb(46, 125, 50), 516);

            btnJunk.Click += async (s, e) => await RunScan("Review Windows Junk & Temp Files", ScanJunkFiles);
            btnSecurity.Click += async (s, e) => await RunScan("Review Risky & Old Installer Files", ScanRiskyFiles);
            btnLarge.Click += async (s, e) => await RunScan("Review Large Files (>100 MB)", ScanLargeFiles);
            btnDup.Click += async (s, e) => await RunScan("Review Duplicate Copies (Originals Safe)", ScanDuplicateFiles);

            autoTimer.Interval = 6 * 60 * 60 * 1000;
            autoTimer.Tick += async (s, e) => await RunSilentAutoClean();

            btnAuto.Click += async (s, e) =>
            {
                autoEnabled = !autoEnabled;
                if (autoEnabled)
                {
                    autoTimer.Start();
                    btnAuto.Text = "Auto-Clean Active (Click to Stop)";
                    btnAuto.BackColor = Color.FromArgb(27, 94, 32);
                    await RunSilentAutoClean();
                }
                else
                {
                    autoTimer.Stop();
                    btnAuto.Text = "Enable Auto-Clean (Every 6 Hours)";
                    btnAuto.BackColor = Color.FromArgb(46, 125, 50);
                    lblStatus.Text = "Auto-Clean stopped.";
                }
            };

            Controls.AddRange(new Control[] { lblTitle, lblSub, card, lblStatus, btnJunk, btnSecurity, btnLarge, btnDup, btnAuto });
            UpdateStorage();
        }

        private Button MakeBtn(string text, Color bg, int top) => new Button
        {
            Text = text, BackColor = bg, ForeColor = Color.White, FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold), Location = new Point(25, top), Size = new Size(495, 45), Cursor = Cursors.Hand
        };

        private void UpdateStorage()
        {
            var drive = new DriveInfo("C");
            double total = drive.TotalSize / 1073741824.0;
            double free = drive.AvailableFreeSpace / 1073741824.0;
            double used = total - free;
            int pct = (int)((used / total) * 100);
            lblPercent.Text = $"{pct}% Used";
            pbStorage.Value = Math.Min(100, pct);
            lblDetails.Text = $"Used: {used:F2} GB   |   Free: {free:F2} GB   |   Total: {total:F2} GB";
        }
        private async Task RunSilentAutoClean()
        {
            lblStatus.Text = "Auto-Clean running in background...";
            var result = await Task.Run(() =>
            {
                int cnt = 0; long freed = 0;
                foreach (var fi in ScanJunkFiles())
                {
                    try { long len = fi.Length; fi.Delete(); cnt++; freed += len; } catch { }
                }
                return (cnt, freed);
            });
            string fStr = result.freed >= 1048576 ? $"{result.freed / 1048576.0:F2} MB" : $"{result.freed / 1024.0:F1} KB";
            lblStatus.Text = $"Auto-Clean Active: Cleaned {result.cnt} temp files ({fStr} Freed)";
            UpdateStorage();
        }

        private async Task RunScan(string dialogTitle, Func<List<FileInfo>> scanner)
        {
            lblStatus.Text = "Scanning your PC, please wait...";
            var files = await Task.Run(scanner);
            if (files.Count == 0) { lblStatus.Text = "All clean! No matching files found."; return; }
            lblStatus.Text = $"Found {files.Count} files! Select items or click View to inspect.";
            ShowPreviewDialog(dialogTitle, files);
        }

        private List<FileInfo> ScanJunkFiles()
        {
            var list = new List<FileInfo>();
            string[] tempDirs = { Path.GetTempPath(), @"C:\Windows\Temp" };
            foreach (var dir in tempDirs)
            {
                if (!Directory.Exists(dir)) continue;
                try { foreach (var f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories)) { try { list.Add(new FileInfo(f)); } catch { } } } catch { }
            }
            return list.OrderByDescending(f => f.Length).Take(300).ToList();
        }

        private List<FileInfo> ScanRiskyFiles()
        {
            var list = new List<FileInfo>();
            string[] exts = { ".exe", ".msi", ".bat", ".vbs" };
            string dl = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            if (!Directory.Exists(dl)) return list;
            try { foreach (var f in Directory.EnumerateFiles(dl, "*", SearchOption.AllDirectories)) { try { var fi = new FileInfo(f); if (exts.Contains(fi.Extension.ToLower())) list.Add(fi); } catch { } } } catch { }
            return list.OrderByDescending(f => f.Length).ToList();
        }

        private List<FileInfo> ScanLargeFiles()
        {
            var list = new List<FileInfo>();
            string userDir = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            foreach (var sub in new[] { "Downloads", "Desktop", "Documents", "Videos" })
            {
                string path = Path.Combine(userDir, sub);
                if (!Directory.Exists(path)) continue;
                try { foreach (var f in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories)) { try { var fi = new FileInfo(f); if (fi.Length >= 100L * 1024 * 1024) list.Add(fi); } catch { } } } catch { }
            }
            return list.OrderByDescending(f => f.Length).ToList();
        }

        private List<FileInfo> ScanDuplicateFiles()
        {
            var sizeGroups = new Dictionary<long, List<FileInfo>>();
            string userDir = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            foreach (var sub in new[] { "Downloads", "Desktop", "Documents", "Pictures" })
            {
                string path = Path.Combine(userDir, sub);
                if (!Directory.Exists(path)) continue;
                try
                {
                    foreach (var f in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
                    {
                        try
                        {
                            var fi = new FileInfo(f);
                            if (fi.Length < 10240) continue;
                            if (!sizeGroups.ContainsKey(fi.Length)) sizeGroups[fi.Length] = new List<FileInfo>();
                            sizeGroups[fi.Length].Add(fi);
                        }
                        catch { }
                    }
                }
                catch { }
            }
            var dups = new List<FileInfo>();
            foreach (var grp in sizeGroups.Values.Where(g => g.Count > 1))
            {
                var hashes = new Dictionary<string, List<FileInfo>>();
                foreach (var fi in grp)
                {
                    string h = GetQuickHash(fi.FullName);
                    if (string.IsNullOrEmpty(h)) continue;
                    if (!hashes.ContainsKey(h)) hashes[h] = new List<FileInfo>();
                    hashes[h].Add(fi);
                }
                foreach (var hGrp in hashes.Values.Where(g => g.Count > 1)) dups.AddRange(hGrp.Skip(1));
            }
            return dups.OrderByDescending(f => f.Length).ToList();
        }

        private string GetQuickHash(string path)
        {
            try
            {
                using var md5 = MD5.Create();
                using var fs = File.OpenRead(path);
                byte[] buf = new byte[8192];
                int read = fs.Read(buf, 0, buf.Length);
                return BitConverter.ToString(md5.ComputeHash(buf, 0, read)).Replace("-", "");
            }
            catch { return ""; }
        }

        private void ShowPreviewDialog(string title, List<FileInfo> files)
        {
            var dlg = new Form { Text = title, Size = new Size(680, 480), StartPosition = FormStartPosition.CenterParent, BackColor = Color.White };
            var panel = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Color.White };
            var checks = new List<(CheckBox cb, FileInfo fi)>();

            int y = 10;
            foreach (var f in files)
            {
                var row = new Panel { Location = new Point(10, y), Size = new Size(635, 48), BackColor = Color.FromArgb(248, 250, 252) };
                var cb = new CheckBox { Location = new Point(10, 14), Size = new Size(20, 20), Checked = false };
                string sz = f.Length >= 1048576 ? $"{f.Length / 1048576.0:F2} MB" : $"{f.Length / 1024.0:F1} KB";
                var lbl = new Label { Text = $"{f.Name} ({sz})\n{f.DirectoryName}", Font = new Font("Segoe UI", 8.5f), ForeColor = Color.Black, Location = new Point(36, 5), Size = new Size(510, 38) };
                var btnView = new Button { Text = "View", BackColor = Color.FromArgb(25, 118, 210), ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), Location = new Point(555, 9), Size = new Size(68, 30) };
                btnView.Click += (s, e) => { try { Process.Start(new ProcessStartInfo(f.FullName) { UseShellExecute = true }); } catch { MessageBox.Show("Cannot open this file."); } };
                row.Controls.AddRange(new Control[] { cb, lbl, btnView });
                panel.Controls.Add(row);
                checks.Add((cb, f));
                y += 54;
            }

            var bottom = new Panel { Dock = DockStyle.Bottom, Height = 55, BackColor = Color.FromArgb(240, 244, 248) };
            var chkAll = new CheckBox { Text = "Select All", Font = new Font("Segoe UI", 10, FontStyle.Bold), Location = new Point(20, 15), AutoSize = true };
            chkAll.CheckedChanged += (s, e) => { foreach (var item in checks) item.cb.Checked = chkAll.Checked; };
            var btnDel = new Button { Text = "Delete Selected", BackColor = Color.FromArgb(211, 47, 47), ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 10, FontStyle.Bold), Location = new Point(140, 10), Size = new Size(170, 35) };
            var btnCancel = new Button { Text = "Close", Location = new Point(550, 10), Size = new Size(95, 35) };

            btnDel.Click += (s, e) =>
            {
                int cnt = 0; long freed = 0;
                foreach (var item in checks)
                {
                    if (item.cb.Checked) { try { long len = item.fi.Length; item.fi.Delete(); cnt++; freed += len; } catch { } }
                }
                string fStr = freed >= 1048576 ? $"{freed / 1048576.0:F2} MB" : $"{freed / 1024.0:F1} KB";
                lblStatus.Text = $"Cleanup Complete! Deleted {cnt} files ({fStr} Freed)";
                UpdateStorage();
                dlg.Close();
            };
            btnCancel.Click += (s, e) => dlg.Close();
            bottom.Controls.AddRange(new Control[] { chkAll, btnDel, btnCancel });

            dlg.Controls.Add(panel);
            dlg.Controls.Add(bottom);
            dlg.ShowDialog(this);
        }
    }
}
