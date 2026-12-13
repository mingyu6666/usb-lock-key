using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace UsbLock
{
    static class App
    {
        public const string Title = "USB 安全锁";
        public const string Version = "2.0";
        public const string RunName = "UsbLockGuard";

        public static string Dir { get { return AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\', '/'); } }
        public static string CfgPath { get { return Path.Combine(Dir, "config.ini"); } }
        public static string TargetDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "UsbLock"); }
        }

        public static string Sha256(string s)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] h = sha.ComputeHash(Encoding.UTF8.GetBytes(s));
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < h.Length; i++) sb.Append(h[i].ToString("x2"));
                return sb.ToString();
            }
        }

        // 结束其他正在运行的 UsbLock 进程（安装时要覆盖目标 exe，旧实例会占着文件）
        public static void KillOtherInstances()
        {
            int me = Process.GetCurrentProcess().Id;
            foreach (Process p in Process.GetProcessesByName("UsbLock"))
            {
                if (p.Id == me) continue;
                try { p.Kill(); p.WaitForExit(2000); }
                catch { }
            }
        }

        public static void SetAutostart(bool on)
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Run", true))
            {
                if (k == null) return;
                if (on) k.SetValue(RunName, "\"" + Path.Combine(TargetDir, "UsbLock.exe") + "\"");
                else k.DeleteValue(RunName, false);
            }
        }

        public static bool GetAutostart()
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Run", false))
            {
                if (k == null) return false;
                return k.GetValue(RunName) != null;
            }
        }

        public static void Msg(string m)
        {
            MessageBox.Show(m, Title, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        public static void Warn(string m)
        {
            MessageBox.Show(m, Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        public static bool Ask(string m)
        {
            return MessageBox.Show(m, Title, MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) == DialogResult.OK;
        }
    }

    class Config
    {
        public string PasswordHash = "";
        public string RecoveryHash = "";
        public string KeyVolume = "";
        public string KeyLabel = "";
        public bool Enabled = true;
        public bool BootScreen = true;
        public bool LockOnUnplug = true;
        public string BootStyle = "bios";
        public string LockStyle = "bsod";
        public int UnlockMinutes = 15;
        public int AutoExitSeconds = 600;
        public DateTime PauseUntil = DateTime.MinValue;

        public bool Ready { get { return PasswordHash.Length > 0; } }

        public static Config Load()
        {
            if (!File.Exists(App.CfgPath)) return null;
            Config c = new Config();
            string[] lines;
            try { lines = File.ReadAllLines(App.CfgPath, Encoding.UTF8); }
            catch { return null; }
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string k = line.Substring(0, eq).Trim().ToLowerInvariant();
                string v = line.Substring(eq + 1).Trim();
                if (k == "passwordhash") c.PasswordHash = v.ToLowerInvariant();
                else if (k == "recoveryhash") c.RecoveryHash = v.ToLowerInvariant();
                else if (k == "keyvolume") c.KeyVolume = v.ToUpperInvariant();
                else if (k == "keylabel") c.KeyLabel = v;
                else if (k == "enabled") c.Enabled = v != "0";
                else if (k == "bootscreen") c.BootScreen = v != "0";
                else if (k == "lockonunplug") c.LockOnUnplug = v != "0";
                else if (k == "bootstyle") c.BootStyle = v.ToLowerInvariant();
                else if (k == "lockstyle") c.LockStyle = v.ToLowerInvariant();
                else if (k == "unlockminutes") { int n; if (int.TryParse(v, out n)) c.UnlockMinutes = n; }
                else if (k == "autoexitseconds") { int n; if (int.TryParse(v, out n)) c.AutoExitSeconds = n; }
                else if (k == "pauseuntil") { DateTime d; if (DateTime.TryParse(v, out d)) c.PauseUntil = d; }
            }
            return c;
        }

        public void Save() { Save(App.CfgPath); }

        public void Save(string path)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# USB 安全锁 配置文件");
            sb.AppendLine("version=2");
            sb.AppendLine("passwordhash=" + PasswordHash);
            sb.AppendLine("recoveryhash=" + RecoveryHash);
            sb.AppendLine("keyvolume=" + KeyVolume);
            sb.AppendLine("keylabel=" + KeyLabel);
            sb.AppendLine("enabled=" + (Enabled ? "1" : "0"));
            sb.AppendLine("bootscreen=" + (BootScreen ? "1" : "0"));
            sb.AppendLine("lockonunplug=" + (LockOnUnplug ? "1" : "0"));
            sb.AppendLine("bootstyle=" + BootStyle);
            sb.AppendLine("lockstyle=" + LockStyle);
            sb.AppendLine("unlockminutes=" + UnlockMinutes);
            sb.AppendLine("autoexitseconds=" + AutoExitSeconds);
            sb.AppendLine("pauseuntil=" + (PauseUntil == DateTime.MinValue ? "" : PauseUntil.ToString("yyyy-MM-dd HH:mm")));
            string dir = Path.GetDirectoryName(path);
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
        }

        public Config Clone()
        {
            Config c = new Config();
            c.PasswordHash = PasswordHash;
            c.RecoveryHash = RecoveryHash;
            c.KeyVolume = KeyVolume;
            c.KeyLabel = KeyLabel;
            c.Enabled = Enabled;
            c.BootScreen = BootScreen;
            c.LockOnUnplug = LockOnUnplug;
            c.BootStyle = BootStyle;
            c.LockStyle = LockStyle;
            c.UnlockMinutes = UnlockMinutes;
            c.AutoExitSeconds = AutoExitSeconds;
            c.PauseUntil = PauseUntil;
            return c;
        }
    }

    class Vol
    {
        public string Root = "";
        public string Label = "";
        public string Serial = "";
        public string Kind = "";
        public override string ToString()
        {
            string lb = Label.Length > 0 ? Label : "(无卷标)";
            return string.Format("{0}   {1}   [{2}]   {3}", Root, lb, Serial, Kind);
        }
    }

    static class Usb
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        static extern bool GetVolumeInformation(
            string root, StringBuilder label, int labelSize,
            out uint serial, out uint maxLen, out uint flags,
            StringBuilder fs, int fsSize);

        public static string SerialOf(string root, out string label)
        {
            label = "";
            try
            {
                StringBuilder lb = new StringBuilder(256);
                StringBuilder fs = new StringBuilder(32);
                uint serial, maxLen, flags;
                if (GetVolumeInformation(root, lb, 256, out serial, out maxLen, out flags, fs, 32))
                {
                    label = lb.ToString();
                    return serial.ToString("X8");
                }
            }
            catch { }
            return "";
        }

        public static bool Present(string serial)
        {
            if (string.IsNullOrEmpty(serial)) return false;
            DriveInfo[] all;
            try { all = DriveInfo.GetDrives(); }
            catch { return false; }
            for (int i = 0; i < all.Length; i++)
            {
                try
                {
                    if (all[i].DriveType != DriveType.Removable && all[i].DriveType != DriveType.Fixed) continue;
                    string lb;
                    if (SerialOf(all[i].RootDirectory.FullName, out lb) == serial) return true;
                }
                catch { }
            }
            return false;
        }

        public static List<Vol> List(bool includeFixed)
        {
            List<Vol> list = new List<Vol>();
            string sysRoot = "";
            try { sysRoot = Path.GetPathRoot(Environment.SystemDirectory); }
            catch { }
            DriveInfo[] all;
            try { all = DriveInfo.GetDrives(); }
            catch { return list; }
            for (int i = 0; i < all.Length; i++)
            {
                try
                {
                    DriveInfo d = all[i];
                    if (d.DriveType != DriveType.Removable && d.DriveType != DriveType.Fixed) continue;
                    if (d.DriveType == DriveType.Fixed && !includeFixed) continue;
                    if (string.Equals(d.RootDirectory.FullName, sysRoot, StringComparison.OrdinalIgnoreCase)) continue;
                    string label;
                    string serial = SerialOf(d.RootDirectory.FullName, out label);
                    if (serial.Length == 0) continue;
                    Vol v = new Vol();
                    v.Root = d.RootDirectory.FullName;
                    v.Label = label;
                    v.Serial = serial;
                    v.Kind = d.DriveType == DriveType.Removable ? "可移动盘" : "固定盘";
                    list.Add(v);
                }
                catch { }
            }
            return list;
        }
    }

    class PwdForm : Form
    {
        public string Value = "";
        TextBox t1;
        TextBox t2;

        public PwdForm(string title, bool confirm)
        {
            Text = title;
            ClientSize = new Size(380, confirm ? 180 : 128);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = false;
            Font = new Font("Microsoft YaHei UI", 9f);

            Label l1 = new Label();
            l1.Text = "密码";
            l1.Bounds = new Rectangle(20, 18, 80, 22);
            Controls.Add(l1);

            t1 = new TextBox();
            t1.Bounds = new Rectangle(20, 42, 336, 24);
            t1.UseSystemPasswordChar = true;
            Controls.Add(t1);

            if (confirm)
            {
                Label l2 = new Label();
                l2.Text = "再输入一次";
                l2.Bounds = new Rectangle(20, 76, 100, 22);
                Controls.Add(l2);

                t2 = new TextBox();
                t2.Bounds = new Rectangle(20, 100, 336, 24);
                t2.UseSystemPasswordChar = true;
                Controls.Add(t2);
            }

            Button ok = new Button();
            ok.Text = "确定";
            ok.Bounds = new Rectangle(180, confirm ? 140 : 84, 84, 30);
            ok.Click += new EventHandler(OnOk);
            Controls.Add(ok);

            Button cancel = new Button();
            cancel.Text = "取消";
            cancel.Bounds = new Rectangle(272, confirm ? 140 : 84, 84, 30);
            cancel.DialogResult = DialogResult.Cancel;
            Controls.Add(cancel);

            AcceptButton = ok;
            CancelButton = cancel;
        }

        void OnOk(object s, EventArgs e)
        {
            if (t1.Text.Length == 0) { MessageBox.Show("密码不能为空。", Text); return; }
            if (t2 != null && t1.Text != t2.Text) { MessageBox.Show("两次输入不一致。", Text); return; }
            Value = t1.Text;
            DialogResult = DialogResult.OK;
        }
    }

    // 全屏锁定/假故障画面：mode = "crash" 开机伪装, "lock" 拔盘锁定
    class LockForm : Form
    {
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr hWnd, out int pid);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hWnd);

        Config cfg;
        public string Mode = "lock";
        public string Skin = "bios";
        public bool UnlockedByPassword = false;
        public bool UnlockedByKey = false;
        public bool UnlockedByRecovery = false;

        bool allowClose = false;
        int state = 0;              // 0 检测中, 1 主画面, 2 密码
        string buf = "";
        string errMsg = "";
        long errUntil = 0;
        int ticks = 0;
        Stopwatch sw = new Stopwatch();
        Timer tick;
        Font mono, big, ui, bigLatin;

        public LockForm(Config c, string mode)
        {
            cfg = c;
            Mode = mode;
            Skin = (mode == "crash")
                ? (c.BootStyle == "bsod" ? "bsod" : "bios")
                : (c.LockStyle == "lock" || c.LockStyle == "bios" ? "lock" : "bsod");
            Text = App.Title;
            BackColor = Color.FromArgb(0, 120, 215);
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            KeyPreview = true;
            DoubleBuffered = true;
            TopMost = true;
            Bounds = SystemInformation.VirtualScreen;

            float pt = Math.Max(10f, Bounds.Height / 60f);
            try { mono = new Font("Consolas", pt, FontStyle.Regular, GraphicsUnit.Point); }
            catch { mono = new Font("Courier New", pt); }
            try { big = new Font("Microsoft YaHei UI", pt * 2.6f, FontStyle.Regular, GraphicsUnit.Point); }
            catch { big = new Font("SimHei", pt * 2.6f); }
            try { ui = new Font("Microsoft YaHei UI", pt * 0.92f, FontStyle.Regular, GraphicsUnit.Point); }
            catch { ui = new Font("SimSun", pt * 0.92f); }
            try { bigLatin = new Font("Segoe UI", pt * 3.6f, FontStyle.Regular, GraphicsUnit.Point); }
            catch { bigLatin = new Font("Arial", pt * 3.6f); }

            tick = new Timer();
            tick.Interval = 150;
            tick.Tick += new EventHandler(OnTick);
            tick.Start();
            sw.Start();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Cursor.Hide();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            Cursor.Show();
            tick.Stop();
            base.OnFormClosed(e);
        }

        public void ForceClose(string by)
        {
            if (by == "key") UnlockedByKey = true;
            allowClose = true;
            Close();
        }

        void OnTick(object sender, EventArgs e)
        {
            ticks++;

            if (Mode == "crash" && state == 0 && sw.ElapsedMilliseconds > 2400) state = 1;
            if (errMsg.Length > 0 && sw.ElapsedMilliseconds > errUntil) errMsg = "";

            // 钥匙插回来 -> 立刻解除
            if (ticks % 4 == 0 && Usb.Present(cfg.KeyVolume))
            {
                ForceClose("key");
                return;
            }
            // 开机伪装画面的兜底：到点自动放行（锁定画面不会自动放行）
            if (Mode == "crash" && cfg.AutoExitSeconds > 0 && sw.Elapsed.TotalSeconds > cfg.AutoExitSeconds)
            {
                allowClose = true;
                Close();
                return;
            }

            KeepOnTop();
            Invalidate();
        }

        void KeepOnTop()
        {
            IntPtr fg = GetForegroundWindow();
            int pid = 0;
            GetWindowThreadProcessId(fg, out pid);
            string name = "";
            try
            {
                Process p = Process.GetProcessById(pid);
                name = p.ProcessName.ToLowerInvariant();
                p.Dispose();
            }
            catch { }
            // 任务管理器、锁屏界面永远放行：保证有逃生口
            if (name == "taskmgr" || name == "logonui" || name == "lockapp" || name == "consent") return;
            TopMost = true;
            if (Form.ActiveForm != this)
            {
                Activate();
                SetForegroundWindow(Handle);
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!allowClose) { e.Cancel = true; return; }
            base.OnFormClosing(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            bool combo = e.Control && e.Alt && e.Shift && e.KeyCode == Keys.F12;
            if (combo)
            {
                state = (state == 2) ? 1 : 2;
                buf = "";
                errMsg = "";
                Invalidate();
                return;
            }
            if (state == 2 && e.KeyCode == Keys.Escape) { state = 1; buf = ""; Invalidate(); }
        }

        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            if (state != 2) return;
            if (e.KeyChar == '\r') { Check(); return; }
            if (e.KeyChar == '\b')
            {
                if (buf.Length > 0) buf = buf.Substring(0, buf.Length - 1);
                Invalidate();
                return;
            }
            if (!char.IsControl(e.KeyChar) && buf.Length < 40)
            {
                buf += e.KeyChar;
                Invalidate();
            }
        }

        void Check()
        {
            if (cfg.RecoveryHash.Length > 0 && App.Sha256(buf) == cfg.RecoveryHash)
            {
                UnlockedByRecovery = true;
                allowClose = true;
                Close();
                return;
            }
            if (cfg.PasswordHash.Length == 0 || App.Sha256(buf) == cfg.PasswordHash)
            {
                UnlockedByPassword = true;
                allowClose = true;
                Close();
                return;
            }
            errMsg = "密码错误";
            errUntil = sw.ElapsedMilliseconds + 2000;
            buf = "";
            try { Console.Beep(320, 120); } catch { }
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            if (Skin == "bios") PaintCrash(g);
            else PaintBsod(g);
            if (state == 2) PaintAuth(g);
        }

        void PaintCrash(Graphics g)
        {
            g.Clear(Color.Black);
            float padX = ClientSize.Width * 0.06f;
            float padY = ClientSize.Height * 0.08f;
            float lh = mono.GetHeight(g) * 1.22f;
            string[] lines;
            string cursorAfter = null;

            if (state == 0)
            {
                lines = new string[] {
                    "American Megatrends Inc. BIOS (C) 2015 American Megatrends, Inc.",
                    "Version 2.17.1264",
                    "",
                    "SATA Port0 : ST1000DM003-1ER162",
                    "SATA Port1 : WDC WD10EZEX-08WN4A0",
                    "SATA Port2 : Not Detected",
                    "SATA Port3 : Not Detected",
                    "",
                };
                string dots = new string('.', (int)((sw.ElapsedMilliseconds / 300) % 8) + 1);
                Array.Resize(ref lines, lines.Length + 1);
                lines[lines.Length - 1] = "Checking media presence " + dots;
            }
            else
            {
                lines = new string[] {
                    "American Megatrends Inc. BIOS (C) 2015 American Megatrends, Inc.",
                    "Version 2.17.1264",
                    "",
                    "SATA Port0 : ST1000DM003-1ER162",
                    "SATA Port1 : WDC WD10EZEX-08WN4A0",
                    "SATA Port2 : Not Detected",
                    "SATA Port3 : Not Detected",
                    "",
                    "Boot device : Not Found",
                    "",
                    "",
                    "Reboot and Select proper Boot device",
                    "or Insert Boot Media in selected Boot device and press a key",
                };
                cursorAfter = "or Insert Boot Media in selected Boot device and press a key";
            }

            using (SolidBrush b = new SolidBrush(Color.FromArgb(220, 220, 220)))
            {
                for (int i = 0; i < lines.Length; i++)
                {
                    if (lines[i].Length == 0) continue;
                    g.DrawString(lines[i], mono, b, padX, padY + i * lh);
                }
            }

            if (cursorAfter != null && (sw.ElapsedMilliseconds / 520) % 2 == 0)
            {
                int idx = Array.LastIndexOf(lines, cursorAfter);
                SizeF sz = g.MeasureString(cursorAfter, mono);
                float cw = g.MeasureString("M", mono).Width * 0.55f;
                using (SolidBrush cb = new SolidBrush(Color.FromArgb(220, 220, 220)))
                    g.FillRectangle(cb, padX + sz.Width + 4, padY + idx * lh + lh * 0.42f, cw, lh * 0.52f);
            }
        }

        void PaintBsod(Graphics g)
        {
            float w = ClientSize.Width, h = ClientSize.Height;
            float left = w * 0.10f;
            float lh = mono.GetHeight(g) * 1.45f;
            int pct = (Mode == "lock") ? (int)Math.Min(35, sw.Elapsed.TotalSeconds * 0.8) : 0;

            g.Clear(Color.FromArgb(0, 120, 215));

            using (SolidBrush b = new SolidBrush(Color.White))
            {
                g.DrawString(":(", bigLatin, b, left, h * 0.10f);
                g.DrawString("你的电脑遇到问题，需要重新启动。", mono, b, left, h * 0.44f);
                g.DrawString("我们只收集某些错误信息，然后为你重新启动。", mono, b, left, h * 0.44f + lh);
                g.DrawString(pct + "% 完成", mono, b, left, h * 0.44f + lh * 2.6f);

                float by = h * 0.74f;
                g.DrawString("有关此问题的详细信息和可能的解决方法，请访问 https://www.windows.com/stopcode",
                    ui, b, left, by);
                g.DrawString("如果致电支持人员，请向他们提供以下信息：", ui, b, left, by + lh);
                g.DrawString("停止代码: INACCESSIBLE_BOOT_DEVICE", ui, b, left, by + lh * 2f);
            }
        }

        void PaintLock(Graphics g)
        {
            float w = ClientSize.Width, h = ClientSize.Height;

            using (LinearGradientBrush bg = new LinearGradientBrush(
                new Rectangle(0, 0, (int)w, (int)h),
                Color.FromArgb(10, 14, 24), Color.FromArgb(4, 6, 12), 90f))
                g.FillRectangle(bg, 0, 0, w, h);

            float iconSize = h * 0.16f;
            RectangleF iconRect = new RectangleF(w / 2 - iconSize / 2, h * 0.24f, iconSize, iconSize);
            DrawLock(g, iconRect, Color.FromArgb(235, 236, 242));

            StringFormat sf = new StringFormat();
            sf.Alignment = StringAlignment.Center;

            using (SolidBrush b = new SolidBrush(Color.FromArgb(240, 242, 250)))
                g.DrawString("电脑已锁定", big, b, new RectangleF(0, h * 0.45f, w, h * 0.12f), sf);

            using (SolidBrush b = new SolidBrush(Color.FromArgb(150, 162, 190)))
                g.DrawString("请插入安全密钥（U 盘）以继续使用", ui, b, new RectangleF(0, h * 0.57f, w, h * 0.08f), sf);

            if (state == 1 && (sw.ElapsedMilliseconds / 1200) % 2 == 0)
            {
                using (SolidBrush b = new SolidBrush(Color.FromArgb(90, 110, 150)))
                    g.DrawString("等待设备 ……", ui, b, new RectangleF(0, h * 0.66f, w, h * 0.06f), sf);
            }

            using (SolidBrush b = new SolidBrush(Color.FromArgb(70, 82, 108)))
            {
                g.DrawString(Environment.MachineName + "   ·   受 " + App.Title + " 保护",
                    ui, b, new RectangleF(0, h * 0.90f, w, h * 0.05f), sf);
            }
        }

        void DrawLock(Graphics g, RectangleF r, Color c)
        {
            float w = r.Width, h = r.Height;
            float bodyW = w * 0.74f, bodyH = h * 0.52f;
            float bx = r.X + (w - bodyW) / 2, by = r.Y + h - bodyH;

            using (Pen p = new Pen(c, w * 0.085f))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                g.DrawArc(p, bx + bodyW * 0.14f, r.Y + h * 0.02f, bodyW * 0.72f, h * 0.56f, 180, 180);
            }
            using (SolidBrush b = new SolidBrush(c))
                g.FillRectangle(b, bx, by, bodyW, bodyH);
            using (SolidBrush hole = new SolidBrush(Color.FromArgb(12, 16, 26)))
            {
                float cw = bodyW * 0.16f;
                g.FillEllipse(hole, bx + bodyW / 2 - cw / 2, by + bodyH * 0.20f, cw, cw);
                g.FillRectangle(hole, bx + bodyW / 2 - cw * 0.22f, by + bodyH * 0.42f, cw * 0.44f, bodyH * 0.34f);
            }
        }

        void PaintAuth(Graphics g)
        {
            float w = ClientSize.Width, h = ClientSize.Height;
            int bw = (int)Math.Min(w * 0.42f, 620f);
            int bh = (int)Math.Min(h * 0.24f, 220f);
            Rectangle box = new Rectangle((int)(w / 2 - bw / 2), (int)(h / 2 - bh / 2), bw, bh);
            using (SolidBrush bg = new SolidBrush(Color.FromArgb(245, 14, 14, 20)))
            using (Pen p = new Pen(Color.FromArgb(190, 70, 190, 255), 1.4f))
            {
                g.FillRectangle(bg, box);
                g.DrawRectangle(p, box);
            }
            StringFormat sf = new StringFormat();
            sf.Alignment = StringAlignment.Center;
            using (SolidBrush b = new SolidBrush(Color.FromArgb(200, 220, 240)))
                g.DrawString("输入密码 / 恢复码，回车确认", ui, b,
                    new RectangleF(box.X, box.Y + bh * 0.14f, box.Width, bh * 0.28f), sf);

            string masked = new string('●', buf.Length);
            if (masked.Length == 0) masked = " ";
            using (SolidBrush b = new SolidBrush(Color.White))
                g.DrawString(masked, ui, b,
                    new RectangleF(box.X, box.Y + bh * 0.46f, box.Width, bh * 0.3f), sf);

            if (errMsg.Length > 0)
                using (SolidBrush eb = new SolidBrush(Color.FromArgb(255, 120, 120)))
                    g.DrawString(errMsg, ui, eb,
                        new RectangleF(box.X, box.Y + bh * 0.76f, box.Width, bh * 0.2f), sf);
        }
    }

    class RecoveryForm : Form
    {
        public RecoveryForm(string code)
        {
            Text = "恢复码";
            ClientSize = new Size(480, 340);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Microsoft YaHei UI", 9f);

            Label t = new Label();
            t.Text = "这是你的恢复码，请务必抄下来";
            t.Font = new Font("Microsoft YaHei UI", 13f, FontStyle.Bold);
            t.Bounds = new Rectangle(20, 18, 440, 28);
            Controls.Add(t);

            Label s = new Label();
            s.Text = "U 盘丢了：锁定画面按 Ctrl+Alt+Shift+F12\n输入恢复码解锁，并重新绑定新 U 盘。";
            s.ForeColor = Color.DimGray;
            s.Bounds = new Rectangle(20, 50, 440, 48);
            Controls.Add(s);

            Label c = new Label();
            c.Text = code;
            c.Font = new Font("Consolas", 21f, FontStyle.Bold);
            c.ForeColor = Color.FromArgb(20, 90, 160);
            c.TextAlign = ContentAlignment.MiddleCenter;
            c.BorderStyle = BorderStyle.FixedSingle;
            c.Bounds = new Rectangle(20, 100, 440, 64);
            Controls.Add(c);

            LinkLabel copy = new LinkLabel();
            copy.Text = "复制到剪贴板";
            copy.Bounds = new Rectangle(20, 174, 120, 22);
            copy.LinkClicked += delegate
            {
                try { Clipboard.SetText(code); App.Msg("已复制。建议粘贴到手机备忘录或自己的邮箱里。"); }
                catch { App.Warn("复制失败，请手动抄写。"); }
            };
            Controls.Add(copy);

            CheckBox cb = new CheckBox();
            cb.Text = "我已经抄好 / 存好，丢了不怪程序";
            cb.Bounds = new Rectangle(20, 208, 440, 24);
            Controls.Add(cb);

            Button ok = new Button();
            ok.Text = "完成设置";
            ok.Bounds = new Rectangle(300, 276, 160, 40);
            ok.Click += delegate
            {
                if (!cb.Checked) { App.Warn("请先把恢复码保存好，再继续。"); return; }
                DialogResult = DialogResult.OK;
            };
            Controls.Add(ok);
        }
    }
    class WizardForm : Form
    {
        TextBox t1, t2;
        ComboBox cmb;
        CheckBox cbBoot, cbLock, cbAgree;
        public bool Done = false;

        public WizardForm()
        {
            Text = App.Title + " · 首次设置";
            ClientSize = new Size(560, 560);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Microsoft YaHei UI", 9f);

            int y = 16;
            Label h = new Label();
            h.Text = "把一块 U 盘变成这把电脑的钥匙";
            h.Font = new Font("Microsoft YaHei UI", 15f, FontStyle.Bold);
            h.Bounds = new Rectangle(20, y, 520, 32);
            Controls.Add(h);
            y += 38;

            Label sub = new Label();
            sub.Text = "插着 U 盘正常用 · 拔掉立刻锁定 · 开机没插就显示“电脑坏了”";
            sub.ForeColor = Color.DimGray;
            sub.Bounds = new Rectangle(20, y, 520, 24);
            Controls.Add(sub);
            y += 38;

            Controls.Add(Label2("１  设置解锁密码（忘了密码要靠安全模式恢复，请记牢）", 20, y));
            y += 26;
            t1 = new TextBox();
            t1.Bounds = new Rectangle(20, y, 240, 26);
            t1.UseSystemPasswordChar = true;
            t1.Text = "密码";
            Controls.Add(t1);
            t2 = new TextBox();
            t2.Bounds = new Rectangle(280, y, 240, 26);
            t2.UseSystemPasswordChar = true;
            t2.Text = "再输一次";
            Controls.Add(t2);
            y += 40;

            Controls.Add(Label2("２  插上要当钥匙的 U 盘，然后选它", 20, y));
            y += 26;
            cmb = new ComboBox();
            cmb.DropDownStyle = ComboBoxStyle.DropDownList;
            cmb.Bounds = new Rectangle(20, y, 400, 26);
            Controls.Add(cmb);
            Button scan = new Button();
            scan.Text = "重新扫描";
            scan.Bounds = new Rectangle(432, y, 110, 26);
            scan.Click += delegate { FillDrives(); };
            Controls.Add(scan);
            y += 40;

            Controls.Add(Label2("３  选择保护方式", 20, y));
            y += 26;
            cbBoot = new CheckBox();
            cbBoot.Text = "开机时如果没插钥匙，显示“电脑坏了”（几乎没人怀疑）";
            cbBoot.Checked = true;
            cbBoot.Bounds = new Rectangle(20, y, 500, 24);
            Controls.Add(cbBoot);
            y += 26;
            cbLock = new CheckBox();
            cbLock.Text = "使用过程中拔掉钥匙，立即全屏锁定（插回去自动恢复）";
            cbLock.Checked = true;
            cbLock.Bounds = new Rectangle(20, y, 500, 24);
            Controls.Add(cbLock);
            y += 34;

            cbAgree = new CheckBox();
            cbAgree.Text = "我知道：钥匙丢了要靠安全模式自救，电脑是我自己的。";
            cbAgree.Checked = true;
            cbAgree.Bounds = new Rectangle(20, y, 520, 40);
            Controls.Add(cbAgree);
            y += 52;

            Button ok = new Button();
            ok.Text = "完成设置并启用";
            ok.Bounds = new Rectangle(20, y, 240, 42);
            ok.Font = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold);
            ok.Click += new EventHandler(OnDone);
            Controls.Add(ok);

            Button cancel = new Button();
            cancel.Text = "取消";
            cancel.Bounds = new Rectangle(280, y, 110, 42);
            cancel.DialogResult = DialogResult.Cancel;
            Controls.Add(cancel);

            FillDrives();
            AcceptButton = ok;
        }

        Label Label2(string t, int x, int y)
        {
            Label l = new Label();
            l.Text = t;
            l.Bounds = new Rectangle(x, y, 520, 22);
            return l;
        }

        string MakeRecoveryCode()
        {
            const string abc = "ACDEFGHJKLMNPQRTUVWXY34679";
            StringBuilder sb = new StringBuilder();
            Random rnd = new Random();
            for (int i = 0; i < 12; i++) sb.Append(abc[rnd.Next(abc.Length)]);
            return sb.ToString(0, 4) + "-" + sb.ToString(4, 4) + "-" + sb.ToString(8, 4);
        }

        void FillDrives()
        {
            cmb.Items.Clear();
            List<Vol> vols = Usb.List(true);
            for (int i = 0; i < vols.Count; i++) cmb.Items.Add(vols[i]);
            if (cmb.Items.Count > 0) cmb.SelectedIndex = 0;
        }

        void OnDone(object s, EventArgs e)
        {
            if (t1.Text.Length < 4) { App.Warn("密码至少 4 位。"); return; }
            if (t1.Text != t2.Text) { App.Warn("两次输入的密码不一致。"); return; }
            Vol v = cmb.SelectedItem as Vol;
            if (v == null) { App.Warn("没有检测到 U 盘。请插上 U 盘后点“重新扫描”。"); return; }
            if (!cbBoot.Checked && !cbLock.Checked) { App.Warn("至少选择一种保护方式。"); return; }
            if (!cbAgree.Checked) { App.Warn("请先勾选最后那一条确认。"); return; }

            string code = MakeRecoveryCode();
            using (RecoveryForm rf = new RecoveryForm(code))
            {
                if (rf.ShowDialog(this) != DialogResult.OK) return;
            }

            Config c = new Config();
            c.PasswordHash = App.Sha256(t1.Text);
            c.RecoveryHash = App.Sha256(code);
            c.KeyVolume = v.Serial;
            c.KeyLabel = v.Label.Length > 0 ? v.Label : v.Root;
            c.BootScreen = cbBoot.Checked;
            c.LockOnUnplug = cbLock.Checked;
            c.Enabled = true;

            // 装到固定位置（避免用户从下载目录直接运行）
            string target = App.TargetDir;
            string src = Application.ExecutablePath;
            string dstExe = Path.Combine(target, "UsbLock.exe");
            bool needCopy = !string.Equals(src, dstExe, StringComparison.OrdinalIgnoreCase);
            if (needCopy)
            {
                Directory.CreateDirectory(target);
                try { File.Copy(src, dstExe, true); }
                catch (IOException)
                {
                    // 目标文件被已在运行的旧实例占用：先结束它们再复制一次
                    App.KillOtherInstances();
                    System.Threading.Thread.Sleep(700);
                    try { File.Copy(src, dstExe, true); }
                    catch (Exception ex2)
                    {
                        App.Warn("复制程序失败：" + ex2.Message +
                            "\n\n请右键右下角托盘里的小锁图标 → 退出，然后再点一次\"完成设置并启用\"。");
                        return;
                    }
                }
                catch (Exception ex) { App.Warn("复制程序失败：" + ex.Message); return; }
                c.Save(Path.Combine(target, "config.ini"));
            }
            else
            {
                c.Save();
            }

            App.SetAutostart(true);
            Done = true;

            if (needCopy)
            {
                try { Process.Start(dstExe); } catch { }
            }
            DialogResult = DialogResult.OK;
            Close();
        }
    }

    class PanelForm : Form
    {
        Config cfg;
        Label lblState, lblKey;
        Button btnOn, btnOff, btnPause, btnKey, btnPwd, btnPreview, btnUninstall;
        Timer t;

        public PanelForm()
        {
            cfg = Config.Load();
            Text = App.Title + " · 管理面板";
            ClientSize = new Size(520, 600);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Microsoft YaHei UI", 9f);
            Build();
            RefreshStatus();

            t = new Timer();
            t.Interval = 900;
            t.Tick += delegate { cfg = Config.Load() ?? cfg; SyncLocked(); };
            t.Start();
        }

        void Build()
        {
            Label title = new Label();
            title.Text = App.Title + " · 管理面板";
            title.Font = new Font("Microsoft YaHei UI", 14f, FontStyle.Bold);
            title.Bounds = new Rectangle(16, 14, 480, 32);
            Controls.Add(title);

            lblState = new Label();
            lblState.Bounds = new Rectangle(16, 52, 480, 28);
            lblState.Font = new Font("Microsoft YaHei UI", 12f, FontStyle.Bold);
            Controls.Add(lblState);

            lblKey = new Label();
            lblKey.Bounds = new Rectangle(16, 84, 480, 46);
            lblKey.ForeColor = Color.DimGray;
            Controls.Add(lblKey);

            btnOff = Btn("停用保护（需钥匙）", 16, 140, 232, 40);
            btnOff.Click += new EventHandler(OnDisable);
            Controls.Add(btnOff);

            btnOn = Btn("重新启用", 264, 140, 232, 40);
            btnOn.Click += delegate
            {
                if (!NeedKey()) return;
                Config c = Config.Load();
                c.Enabled = true;
                c.PauseUntil = DateTime.MinValue;
                c.Save();
                App.Msg("保护已启用。");
            };
            Controls.Add(btnOn);

            btnPause = Btn("暂停到明天早上 08:00（需钥匙）", 16, 190, 480, 38);
            btnPause.Click += delegate
            {
                if (!NeedKey()) return;
                Config c = Config.Load();
                c.PauseUntil = DateTime.Today.AddDays(1).AddHours(8);
                c.Save();
                App.Msg("已暂停到 " + c.PauseUntil.ToString("M月d日 HH:mm") + "。");
            };
            Controls.Add(btnPause);

            btnKey = Btn("绑定 / 更换钥匙 U 盘", 16, 240, 232, 40);
            btnKey.Click += new EventHandler(OnChangeKey);
            Controls.Add(btnKey);

            btnPwd = Btn("修改密码（需钥匙）", 264, 240, 232, 40);
            btnPwd.Click += new EventHandler(OnChangePwd);
            Controls.Add(btnPwd);

            btnPreview = Btn("预览锁定画面", 16, 290, 232, 40);
            btnPreview.Click += delegate
            {
                Config previewCfg = cfg.Clone();
                previewCfg.KeyVolume = "";
                LockForm preview = new LockForm(previewCfg, "lock");
                preview.Show();
                Timer close = new Timer();
                close.Interval = 4000;
                close.Tick += delegate { close.Stop(); preview.ForceClose("preview"); };
                close.Start();
            };
            Controls.Add(btnPreview);

            btnUninstall = Btn("卸载并删除（需钥匙）", 264, 290, 232, 40);
            btnUninstall.ForeColor = Color.Firebrick;
            btnUninstall.Click += new EventHandler(OnUninstall);
            Controls.Add(btnUninstall);

            Label hint = new Label();
            hint.Bounds = new Rectangle(16, 340, 480, 240);
            hint.ForeColor = Color.Gray;
            hint.Text =
                "使用说明\n" +
                "· 日常：插着钥匙 U 盘就是普通电脑；拔掉它，屏幕立刻锁定。\n" +
                "· 开机：没插钥匙时出现“电脑坏了”的画面，插上钥匙 2 秒内自动恢复。\n" +
                "· 忘记带盘：Ctrl+Alt+Shift+F12 输密码，临时解锁 15 分钟。\n" +
                "· U 盘丢了：同一处输恢复码，可解绑旧盘并换新盘。\n" +
                "· 严格保护：停用、换钥匙、改密码、卸载，都必须插着当前钥匙才能做。\n\n" +
                "安全兜底\n" +
                "· 开机画面 10 分钟后自动放行（可在 config.ini 改）。\n" +
                "· 任务管理器（Ctrl+Alt+Del）可以直接结束本程序，这条路永远保留。\n" +
                "· 钥匙和密码都丢了：重启进安全模式，删掉 " + App.TargetDir + " 文件夹，\n" +
                "   再删除注册表 HKCU\\...\\Run 下的 " + App.RunName + " 项。";
            Controls.Add(hint);
        }

        Button Btn(string text, int x, int y, int w, int h)
        {
            Button b = new Button();
            b.Text = text;
            b.Bounds = new Rectangle(x, y, w, h);
            return b;
        }

        bool NeedKey()
        {
            if (cfg.KeyVolume.Length == 0) return true;   // 还没绑钥匙（恢复态），无需校验
            if (Usb.Present(cfg.KeyVolume)) return true;
            App.Warn("请先插上当前钥匙 U 盘，再执行这个操作。\n\n（这是为了防止别人拿到密码就关掉保护）");
            return false;
        }

        void SyncLocked()
        {
            bool hasKey = Usb.Present(cfg.KeyVolume) || cfg.KeyVolume.Length == 0;
            btnOff.Enabled = hasKey;
            btnPause.Enabled = hasKey;
            btnKey.Enabled = hasKey;
            btnPwd.Enabled = hasKey;
            btnUninstall.Enabled = hasKey;
            btnOn.Enabled = hasKey;
            RefreshStatus();
        }


        void RefreshStatus()
        {
            if (cfg == null) return;
            if (!cfg.Enabled) { lblState.Text = "● 保护已停用"; lblState.ForeColor = Color.SeaGreen; }
            else if (cfg.PauseUntil > DateTime.Now)
            {
                lblState.Text = "● 暂停中，至 " + cfg.PauseUntil.ToString("M月d日 HH:mm");
                lblState.ForeColor = Color.DarkOrange;
            }
            else { lblState.Text = "● 保护生效中"; lblState.ForeColor = Color.Firebrick; }

            string keys = (cfg.KeyLabel.Length > 0 ? cfg.KeyLabel : "(无卷标)") + "  " + cfg.KeyVolume;
            bool hasKey = Usb.Present(cfg.KeyVolume);
            lblKey.Text = "钥匙：" + keys + "   " + (hasKey ? "● 已插入" : "○ 未插入") +
                "\n方式：" + (cfg.BootScreen ? "开机伪装 " : "") + (cfg.LockOnUnplug ? "拔盘锁定" : "");
        }

        void OnDisable(object s, EventArgs e)
        {
            if (!NeedKey()) return;
            if (!App.Ask("停用保护？停用后开机、拔盘都不会再锁定，直到你重新启用。")) return;
            Config c = Config.Load();
            c.Enabled = false;
            c.PauseUntil = DateTime.MinValue;
            c.Save();
            App.Msg("已停用。");
            SyncLocked();
        }

        void OnChangeKey(object s, EventArgs e)
        {
            if (!NeedKey()) return;
            using (KeyPickForm f = new KeyPickForm(cfg.KeyVolume))
            {
                if (f.ShowDialog(this) != DialogResult.OK || f.Selected == null) return;
                Config c = Config.Load();
                c.KeyVolume = f.Selected.Serial;
                c.KeyLabel = f.Selected.Label.Length > 0 ? f.Selected.Label : f.Selected.Root;
                c.Save();
                App.Msg("钥匙已更换为：" + c.KeyLabel);
            }
        }

        void OnChangePwd(object s, EventArgs e)
        {
            if (!NeedKey()) return;
            using (PwdForm f = new PwdForm("设置新密码", true))
            {
                if (f.ShowDialog(this) != DialogResult.OK) return;
                Config c = Config.Load();
                c.PasswordHash = App.Sha256(f.Value);
                c.Save();
                App.Msg("密码已更新。");
            }
        }

        void OnUninstall(object s, EventArgs e)
        {
            if (!NeedKey()) return;
            if (!App.Ask("卸载并删除？\n\n会移除开机自启、关闭保护，然后删除程序文件夹。")) return;
            App.SetAutostart(false);
            try
            {
                Process.Start("cmd.exe", "/c timeout /t 2 >nul & rmdir /s /q \"" + App.TargetDir + "\"");
            }
            catch { }
            Application.Exit();
        }
    }

    // 换钥匙时选盘
    class KeyPickForm : Form
    {
        public Vol Selected = null;
        ComboBox cmb;
        public KeyPickForm(string current)
        {
            Text = "选择新的钥匙 U 盘";
            ClientSize = new Size(520, 190);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Microsoft YaHei UI", 9f);

            Label l = new Label();
            l.Text = "插上新的 U 盘 → 重新扫描 → 选中 → 确定";
            l.Bounds = new Rectangle(16, 14, 480, 22);
            Controls.Add(l);

            cmb = new ComboBox();
            cmb.DropDownStyle = ComboBoxStyle.DropDownList;
            cmb.Bounds = new Rectangle(16, 44, 380, 26);
            Controls.Add(cmb);

            Button scan = new Button();
            scan.Text = "重新扫描";
            scan.Bounds = new Rectangle(404, 44, 100, 26);
            scan.Click += delegate { Fill(); };
            Controls.Add(scan);

            Button ok = new Button();
            ok.Text = "确定";
            ok.Bounds = new Rectangle(280, 130, 100, 32);
            ok.Click += delegate
            {
                Selected = cmb.SelectedItem as Vol;
                if (Selected == null) { App.Warn("请先选择一块 U 盘。"); return; }
                if (Selected.Serial == current) { App.Warn("这就是当前钥匙，没有变化。"); return; }
                DialogResult = DialogResult.OK;
            };
            Controls.Add(ok);

            Button cancel = new Button();
            cancel.Text = "取消";
            cancel.Bounds = new Rectangle(392, 130, 100, 32);
            cancel.DialogResult = DialogResult.Cancel;
            Controls.Add(cancel);

            Fill();
            AcceptButton = ok;
            CancelButton = cancel;
        }

        void Fill()
        {
            cmb.Items.Clear();
            List<Vol> vols = Usb.List(true);
            for (int i = 0; i < vols.Count; i++) cmb.Items.Add(vols[i]);
            if (cmb.Items.Count > 0) cmb.SelectedIndex = 0;
        }
    }

    class TrayApp : ApplicationContext
    {
        Config cfg;
        NotifyIcon ni;
        Timer watch;
        LockForm lockForm;
        DateTime graceUntil = DateTime.MinValue;
        int ticks = 0;

        public TrayApp()
        {
            cfg = Config.Load();
            BuildTray();

            // 开机伪装：没插钥匙就先盖住屏幕
            if (cfg != null && cfg.Ready && cfg.KeyVolume.Length > 0 && cfg.Enabled &&
                cfg.PauseUntil <= DateTime.Now && cfg.BootScreen && !Usb.Present(cfg.KeyVolume))
            {
                ShowLock("crash");
            }

            watch = new Timer();
            watch.Interval = 700;
            watch.Tick += delegate { Watch(); };
            watch.Start();
        }

        void BuildTray()
        {
            ni = new NotifyIcon();
            ni.Icon = MakeIcon();
            ni.Text = App.Title;
            ni.Visible = true;

            ContextMenuStrip m = new ContextMenuStrip();

            ToolStripMenuItem miPanel = new ToolStripMenuItem("打开管理面板");
            miPanel.Click += delegate { OpenPanel(); };
            m.Items.Add(miPanel);

            ToolStripMenuItem miLock = new ToolStripMenuItem("立即锁定");
            miLock.Click += delegate
            {
                if (Usb.Present(cfg.KeyVolume)) { App.Msg("钥匙还插着，锁不上。先拔掉 U 盘再试。"); return; }
                ShowLock("lock");
            };
            m.Items.Add(miLock);

            m.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem miExit = new ToolStripMenuItem("退出");
            miExit.Click += delegate
            {
                if (!Usb.Present(cfg.KeyVolume)) { App.Warn("请插上钥匙 U 盘再退出。"); return; }
                if (!App.Ask("退出后保护会暂时失效（下次开机恢复）。确定退出？")) return;
                Quit();
            };
            m.Items.Add(miExit);

            ni.ContextMenuStrip = m;
            ni.DoubleClick += delegate { OpenPanel(); };
        }

        Icon MakeIcon()
        {
            Bitmap bmp = new Bitmap(32, 32, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (SolidBrush bg = new SolidBrush(Color.FromArgb(30, 40, 62)))
                    g.FillRectangle(bg, 0, 0, 32, 32);
                LockFormHelper.DrawLockIcon(g, new RectangleF(5, 4, 22, 24), Color.FromArgb(90, 170, 255));
            }
            return Icon.FromHandle(bmp.GetHicon());
        }

        void OpenPanel()
        {
            Config c = Config.Load();
            if (c == null) { App.Warn("配置文件丢失。"); return; }
            using (PwdForm f = new PwdForm(App.Title + " · 请输入管理密码", false))
            {
                if (f.ShowDialog() != DialogResult.OK) return;
                if (App.Sha256(f.Value) != c.PasswordHash) { App.Warn("密码错误。"); return; }
            }
            using (PanelForm p = new PanelForm()) p.ShowDialog();
            cfg = Config.Load() ?? cfg;
        }

        void Watch()
        {
            ticks++;
            if (ticks % 6 == 0) cfg = Config.Load() ?? cfg;
            if (cfg == null || !cfg.Ready) return;
            if (lockForm != null) return;
            if (cfg.KeyVolume.Length == 0) return;   // 没绑钥匙：不锁定

            bool present = Usb.Present(cfg.KeyVolume);

            if (!cfg.Enabled || cfg.PauseUntil > DateTime.Now)
            {
                graceUntil = DateTime.MinValue;
                return;
            }

            if (present)
            {
                graceUntil = DateTime.MinValue;
                return;
            }
            if (DateTime.Now < graceUntil) return;
            if (!cfg.LockOnUnplug) return;

            ShowLock("lock");
        }

        void ShowLock(string mode)
        {
            LockForm f = new LockForm(cfg, mode);
            lockForm = f;
            f.ShowDialog();
            lockForm = null;

            if (f.UnlockedByPassword)
                graceUntil = DateTime.Now.AddMinutes(Math.Max(1, cfg.UnlockMinutes));
            else if (f.UnlockedByKey)
                graceUntil = DateTime.MinValue;

            if (f.UnlockedByRecovery)
            {
                if (App.Ask("恢复码验证通过。\n\n是否解除旧钥匙绑定？\n解除后旧 U 盘不再有效，也不会再锁屏；之后请打开管理面板绑定一块新 U 盘。"))
                {
                    Config c2 = Config.Load() ?? cfg;
                    c2.KeyVolume = "";
                    c2.KeyLabel = "";
                    c2.Save();
                    cfg = c2;
                    App.Msg("已解除绑定。\n\n现在双击托盘小锁图标 → 输入密码 → 点「绑定 / 更换钥匙 U 盘」，插上新 U 盘即可。");
                }
            }
        }

        void Quit()
        {
            if (watch != null) watch.Stop();
            if (ni != null) { ni.Visible = false; ni.Dispose(); }
            ExitThread();
        }
    }

    static class LockFormHelper
    {
        public static void DrawLockIcon(Graphics g, RectangleF r, Color c)
        {
            float w = r.Width, h = r.Height;
            float bodyW = w * 0.74f, bodyH = h * 0.52f;
            float bx = r.X + (w - bodyW) / 2, by = r.Y + h - bodyH;

            using (Pen p = new Pen(c, Math.Max(2f, w * 0.10f)))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                g.DrawArc(p, bx + bodyW * 0.14f, r.Y + h * 0.02f, bodyW * 0.72f, h * 0.56f, 180, 180);
            }
            using (SolidBrush b = new SolidBrush(c))
                g.FillRectangle(b, bx, by, bodyW, bodyH);
            using (SolidBrush hole = new SolidBrush(Color.FromArgb(30, 40, 62)))
            {
                float cw = bodyW * 0.16f;
                g.FillEllipse(hole, bx + bodyW / 2 - cw / 2, by + bodyH * 0.20f, cw, cw);
                g.FillRectangle(hole, bx + bodyW / 2 - cw * 0.22f, by + bodyH * 0.42f, cw * 0.44f, bodyH * 0.34f);
            }
        }
    }

    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            string a = args.Length > 0 ? args[0].ToLowerInvariant() : "";

            if (a == "--uninstall-emergency")
            {
                App.SetAutostart(false);
                App.Msg("已移除开机自启。程序文件请在安全模式下删除。");
                return;
            }

            Config cfg = Config.Load();
            if (cfg == null || !cfg.Ready)
            {
                using (WizardForm w = new WizardForm())
                {
                    if (w.ShowDialog() != DialogResult.OK || !w.Done) return;
                }
                // 如果已复制到目标目录，新进程会被拉起；这里直接退出
                if (!string.Equals(Application.ExecutablePath,
                        Path.Combine(App.TargetDir, "UsbLock.exe"), StringComparison.OrdinalIgnoreCase))
                    return;
                cfg = Config.Load();
            }

            Application.Run(new TrayApp());
        }
    }
}
