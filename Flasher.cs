using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.IO.Compression;
using System.Management;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("XB-HDMI Flasher")]
[assembly: AssemblyCompany("RetroModz")]
[assembly: AssemblyProduct("XB-HDMI Flasher")]
[assembly: AssemblyVersion("1.1.0.0")]
[assembly: AssemblyFileVersion("1.1.0.0")]

class Flasher : Form
{
    const string BuiltIn = "0.3.1";
    static readonly Color Bg = Color.FromArgb(20, 20, 20), Head = Color.FromArgb(28, 28, 28), Card = Color.FromArgb(34, 34, 34),
        Edge = Color.FromArgb(58, 58, 58), Grey = Color.FromArgb(180, 180, 180), Green = Color.FromArgb(108, 201, 58),
        Lime = Color.FromArgb(142, 224, 92), Amber = Color.FromArgb(242, 201, 76), Red = Color.FromArgb(255, 122, 107),
        BtnBg = Color.FromArgb(47, 47, 47);

    float S = 1;
    int P(int v) { return (int)Math.Round(v * S); }
    Font F(int px, bool bold) { return new Font("Segoe UI", px * S, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel); }

    string work, ocd;
    Panel[] pages = new Panel[3];
    Button[] tabs = new Button[3];
    Label dotProbe, dotBoard, onBoard, onBoardSub, fileName, fileSub, stepText, stepPct, wireResult, makeResult;
    TextBox log;
    Panel bar;
    int pct;
    string chosen;              // null = the built-in firmware
    volatile bool busy;
    bool probe;
    bool? board;
    List<Button> actions = new List<Button>();
    System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();

    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetProcessDPIAware();

    [STAThread]
    static void Main(string[] args)
    {
        try { SetProcessDPIAware(); } catch { }
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        bool first;
        using (var one = new Mutex(true, "RetroModz.XBHDMIFlasher", out first))
        {
            if (!first) { MessageBox.Show("XB-HDMI Flasher is already open.", "XB-HDMI Flasher"); return; }
            var f = new Flasher();
            if (args.Length > 1 && args[0] == "--tab") f.Show_(int.Parse(args[1]));
            Application.Run(f);
        }
    }

    static byte[] Res(string name)
    {
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
        {
            var m = new MemoryStream(); s.CopyTo(m); return m.ToArray();
        }
    }

    Label Text_(Control parent, string t, int x, int y, int w, int h, int px, bool bold, Color c)
    {
        var l = new Label { Text = t, Bounds = new Rectangle(P(x), P(y), P(w), P(h)), Font = F(px, bold), ForeColor = c, BackColor = Color.Transparent, UseMnemonic = false };
        parent.Controls.Add(l); return l;
    }
    Button Btn(Control parent, string t, int x, int y, int w, int h, bool go, EventHandler click)
    {
        var b = new Button { Text = t, Bounds = new Rectangle(P(x), P(y), P(w), P(h)), FlatStyle = FlatStyle.Flat, Font = F(go ? 19 : 15, true),
            BackColor = go ? Green : BtnBg, ForeColor = go ? Color.FromArgb(14, 26, 7) : Color.White, UseVisualStyleBackColor = false };
        b.FlatAppearance.BorderColor = go ? Green : Color.FromArgb(85, 85, 85);
        b.Click += click; parent.Controls.Add(b); return b;
    }
    Panel Box(Control parent, int x, int y, int w, int h, Color edge)
    {
        var p = new Panel { Bounds = new Rectangle(P(x), P(y), P(w), P(h)), BackColor = Card };
        p.Paint += (s, e) => e.Graphics.DrawRectangle(new Pen(edge), 0, 0, p.Width - 1, p.Height - 1);
        parent.Controls.Add(p); return p;
    }

    Flasher()
    {
        using (var g = CreateGraphics()) S = g.DpiX / 96f;
        Text = "XB-HDMI Flasher";
        ClientSize = new Size(P(960), P(624));
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Bg;
        AutoScaleMode = AutoScaleMode.None;
        try { Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

        work = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RetroModz\\XB-HDMI Flasher");

        var head = new Panel { Bounds = new Rectangle(0, 0, P(960), P(117)), BackColor = Head };
        Controls.Add(head);
        var logo = new PictureBox { Bounds = new Rectangle(P(32), P(15), P(160), P(43)), SizeMode = PictureBoxSizeMode.Zoom, Image = Image.FromStream(new MemoryStream(Res("logo.png"))) };
        head.Controls.Add(logo);
        Text_(head, "XB-HDMI Flasher", 208, 20, 260, 34, 24, true, Color.White);
        dotProbe = Text_(head, "", 500, 28, 225, 22, 14, true, Amber);
        dotBoard = Text_(head, "", 735, 28, 205, 22, 14, true, Amber);
        dotProbe.TextAlign = dotBoard.TextAlign = ContentAlignment.TopRight;

        string[] names = { "1. Make a programmer", "2. Wiring", "3. Flash" };
        int[] widths = { 196, 108, 92 };
        int tx = 20;
        for (int i = 0; i < 3; i++)
        {
            int n = i;
            var b = Btn(head, names[i], tx, 72, widths[i], 44, false, (s, e) => Show_(n));
            b.BackColor = Head; b.FlatAppearance.BorderSize = 0;
            b.Paint += (s, e) => { if (pages[n].Visible) e.Graphics.FillRectangle(new SolidBrush(Green), 0, b.Height - P(3), b.Width, P(3)); };
            tabs[i] = b; tx += widths[i];
        }
        var guide = Btn(head, "Save printable guide", 740, 74, 200, 38, false, SaveGuide);
        guide.BackColor = Head; guide.ForeColor = Lime; guide.FlatAppearance.BorderSize = 0;

        var src = Btn(head, "Save source files", 560, 74, 170, 38, false, SaveSource);
        src.BackColor = Head; src.ForeColor = Grey; src.FlatAppearance.BorderSize = 0;

        for (int i = 0; i < 3; i++)
        {
            pages[i] = new Panel { Bounds = new Rectangle(0, P(118), P(960), P(506)), BackColor = Bg, Visible = false };
            Controls.Add(pages[i]);
        }
        MakeTab(pages[0]); WireTab(pages[1]); FlashTab(pages[2]);
        Show_(0);
        Dots();

        timer.Interval = 1500;
        timer.Tick += (s, e) => Poll();
        timer.Start();
        FormClosing += (s, e) =>
        {
            if (busy) { e.Cancel = true; MessageBox.Show(this, "Still working. Wait for it to finish, and do not remove power.", "XB-HDMI Flasher"); }
        };
    }

    void Show_(int n)
    {
        for (int i = 0; i < 3; i++) { pages[i].Visible = i == n; if (tabs[i] != null) { tabs[i].ForeColor = i == n ? Color.White : Grey; tabs[i].Invalidate(); } }
    }

    void MakeTab(Panel p)
    {
        string[,] s = {
            { "Get an RP2040 board", "A Raspberry Pi Pico, or the small black RP2040 board." },
            { "Hold the BOOT button and plug in USB", "Then let go. Windows shows it as a drive called RPI-RP2." },
            { "Press Make programmer", "The app copies the programmer file across and the board restarts." },
            { "Done", "The app finds your new programmer. Next: wire it to the HDMI board." } };
        for (int i = 0; i < 4; i++)
        {
            var box = Box(p, 32, 20 + i * 78, 896, 66, Edge);
            var num = new Panel { Bounds = new Rectangle(P(18), P(16), P(34), P(34)), BackColor = Color.Transparent };
            string t = (i + 1).ToString();
            num.Paint += (o, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.FillEllipse(new SolidBrush(Green), 0, 0, num.Width - 1, num.Height - 1);
                var c = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                e.Graphics.DrawString(t, F(16, true), new SolidBrush(Color.FromArgb(14, 26, 7)), num.ClientRectangle, c);
            };
            box.Controls.Add(num);
            Text_(box, s[i, 0], 68, 10, 800, 24, 16, true, Color.White);
            Text_(box, s[i, 1], 68, 36, 800, 22, 14, false, Grey);
        }
        actions.Add(Btn(p, "Make programmer", 32, 338, 220, 52, true, MakeProgrammer));
        makeResult = Text_(p, "", 270, 353, 510, 24, 14, true, Amber);
        Btn(p, "Fix driver", 808, 340, 120, 48, false, FixDriver);
        Text_(p, "Everything needed is inside the app, so it works offline. Windows 11 should not need a driver.", 32, 408, 896, 24, 14, false, Grey);
    }

    void WireTab(Panel p)
    {
        var d = new Panel { Bounds = new Rectangle(P(32), P(14), P(896), P(320)) };
        d.Paint += DrawWiring;
        p.Controls.Add(d);
        var w = Box(p, 32, 348, 896, 62, Red);
        Text_(w, "Check Vout reads about 5V before connecting it.\nNever power the board from the programmer while the Xbox is powering it too.", 16, 9, 864, 46, 14, false, Color.White);
        actions.Add(Btn(p, "Test connection", 32, 426, 220, 52, true, (s, e) => Check()));
        wireResult = Text_(p, "", 270, 442, 658, 24, 14, true, Amber);
        wireResult.TextAlign = ContentAlignment.TopRight;
    }

    void DrawWiring(object sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.ScaleTransform(S, S);
        var big = new Font("Segoe UI", 18, FontStyle.Bold, GraphicsUnit.Pixel);
        var mid = new Font("Segoe UI", 15, FontStyle.Bold, GraphicsUnit.Pixel);
        var small = new Font("Segoe UI", 13, FontStyle.Regular, GraphicsUnit.Pixel);
        var right = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center };
        var left = new StringFormat { LineAlignment = StringAlignment.Center };
        var centre = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        foreach (int x in new[] { 0, 440 })
        {
            g.FillRectangle(new SolidBrush(Card), x, 0, 180, 318);
            g.DrawRectangle(new Pen(Edge), x, 0, 180, 318);
        }
        g.DrawString("RP2040 board", mid, Brushes.White, 16, 12);
        g.DrawString("HDMI board", mid, Brushes.White, 456, 12);
        string[] a = { "GND", "GP2", "GP3", "GND", "Vout" }, b = { "PROG 6", "PROG 7", "PROG 8", "GND pad", "5V pad" }, c = { "GND", "clock", "data", "GND", "5V power" };
        Color gnd = Color.FromArgb(201, 201, 201);
        Color[] col = { gnd, Amber, Color.FromArgb(86, 168, 255), gnd, Red };
        for (int i = 0; i < 5; i++)
        {
            int y = 68 + i * 54;
            var br = new SolidBrush(col[i]);
            g.DrawLine(new Pen(col[i], 5), 180, y, 440, y);
            g.FillEllipse(br, 172, y - 8, 16, 16);
            g.FillEllipse(br, 432, y - 8, 16, 16);
            g.DrawString(a[i], big, Brushes.White, 162, y, right);
            g.DrawString(b[i], big, Brushes.White, 460, y, left);
            g.DrawString(c[i], small, br, 310, y - 15, centre);
        }
        g.DrawString("PROG pins", mid, Brushes.White, 648, 12);
        g.DrawString("HDMI socket at the top,\nchips facing you", small, new SolidBrush(Grey), 648, 38);
        int[] n = { 8, 6, 4, 2, 7, 5, 3, 1 };
        for (int k = 0; k < 8; k++)
        {
            var r = new Rectangle(650 + (k % 4) * 58, 90 + (k / 4) * 58, 44, 44);
            Color fill = n[k] == 6 ? gnd : n[k] == 7 ? Amber : n[k] == 8 ? col[2] : BtnBg;
            if (n[k] == 1) g.FillRectangle(new SolidBrush(fill), r); else g.FillEllipse(new SolidBrush(fill), r);
            if (n[k] == 1) g.DrawRectangle(Pens.Gray, r); else g.DrawEllipse(Pens.Gray, r);
            g.DrawString(n[k].ToString(), mid, n[k] >= 6 ? Brushes.Black : Brushes.White, r, centre);
        }
        g.DrawString("Pin 1 is the square one.\nLeave pin 2 (3.3V) empty.", small, new SolidBrush(Grey), 648, 210);
    }

    void FlashTab(Panel p)
    {
        var a = Box(p, 32, 18, 440, 96, Edge);
        Text_(a, "On the board now", 20, 10, 400, 20, 13, false, Grey);
        onBoard = Text_(a, "Not checked yet", 20, 32, 400, 34, 24, true, Color.White);
        onBoardSub = Text_(a, "Wire it up, then press Flash or Back up", 20, 68, 400, 22, 14, false, Grey);
        var b = Box(p, 488, 18, 440, 96, Edge);
        Text_(b, "File to flash", 20, 10, 250, 20, 13, false, Grey);
        fileName = Text_(b, "XB-HDMI " + BuiltIn, 20, 32, 250, 34, 24, true, Color.White);
        fileSub = Text_(b, "Built in", 20, 68, 260, 22, 14, false, Grey);
        actions.Add(Btn(b, "Use another file", 284, 52, 138, 32, false, ChooseFile));
        actions.Add(Btn(p, "Flash", 32, 128, 440, 52, true, (s, e) => Write(false)));
        actions.Add(Btn(p, "Back up", 488, 128, 214, 52, false, (s, e) => Backup()));
        actions.Add(Btn(p, "Restore", 714, 128, 214, 52, false, (s, e) => Write(true)));
        stepText = Text_(p, "Ready", 32, 196, 800, 22, 14, true, Color.White);
        stepPct = Text_(p, "", 828, 196, 100, 22, 14, true, Color.White);
        stepPct.TextAlign = ContentAlignment.TopRight;
        bar = new Panel { Bounds = new Rectangle(P(32), P(224), P(896), P(10)), BackColor = BtnBg };
        bar.Paint += (s, e) => e.Graphics.FillRectangle(new SolidBrush(Green), 0, 0, bar.Width * pct / 100, bar.Height);
        p.Controls.Add(bar);
        log = new TextBox { Bounds = new Rectangle(P(32), P(248), P(896), P(208)), Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
            BackColor = Color.FromArgb(12, 12, 12), ForeColor = Color.FromArgb(207, 207, 207), BorderStyle = BorderStyle.FixedSingle, Font = new Font("Consolas", 14 * S, GraphicsUnit.Pixel) };
        p.Controls.Add(log);
        Text_(p, "Keep the board powered while flashing. A backup is made before every write. Lock settings are never changed.", 32, 468, 896, 24, 14, false, Grey);
    }

    // ---------- what is plugged in ----------
    static bool ProbePresent()
    {
        try
        {
            using (var q = new ManagementObjectSearcher("SELECT DeviceID FROM Win32_PnPEntity WHERE DeviceID LIKE 'USB%VID_2E8A&PID_000C%'"))
                return q.Get().Count > 0;
        }
        catch { return false; }
    }
    static string PicoDrive()
    {
        foreach (var d in DriveInfo.GetDrives())
        {
            try { if (d.DriveType == DriveType.Removable && d.IsReady && d.VolumeLabel == "RPI-RP2") return d.RootDirectory.FullName; }
            catch { }
        }
        return null;
    }
    bool polling;
    void Poll()
    {
        if (polling || busy) return;
        polling = true;
        ThreadPool.QueueUserWorkItem(o =>
        {
            bool p = ProbePresent();
            Ui(() => { if (!p) board = null; probe = p; Dots(); polling = false; });
        });
    }
    void Dots()
    {
        dotProbe.Text = probe ? "\u25CF Programmer connected" : "\u25CF No programmer";
        dotProbe.ForeColor = probe ? Lime : Amber;
        dotBoard.Text = board == true ? "\u25CF Board connected" : board == false ? "\u25CF No board" : "\u25CF Board not checked";
        dotBoard.ForeColor = board == true ? Lime : board == false ? Amber : Grey;
    }
    void Ui(Action a) { try { if (IsHandleCreated && !IsDisposed) BeginInvoke(a); } catch { } }

    // ---------- programmer ----------
    void MakeProgrammer(object sender, EventArgs e)
    {
        string d = PicoDrive();
        if (d == null) { Say(makeResult, "No RPI-RP2 drive yet. Hold BOOT while you plug it in.", Amber); return; }
        SetBusy(true);
        Say(makeResult, "Copying the programmer file...", Color.White);
        ThreadPool.QueueUserWorkItem(o =>
        {
            string err = null;
            try { File.WriteAllBytes(Path.Combine(d, "debugprobe_on_pico.uf2"), Res("debugprobe_on_pico.uf2")); }
            catch (Exception x) { err = x.Message; }
            bool found = false;
            for (int i = 0; i < 30 && !found; i++) { Thread.Sleep(500); found = ProbePresent(); }
            Ui(() =>
            {
                SetBusy(false);
                probe = found; Dots();
                if (found) Say(makeResult, "Done: your programmer is ready.", Lime);
                else Say(makeResult, err != null ? "Could not copy: " + err : "Copied, but not seen yet. Unplug and plug it back in.", Red);
            });
        });
    }
    static void Say(Label l, string t, Color c) { l.ForeColor = c; l.Text = t; }

    void FixDriver(object sender, EventArgs e)
    {
        if (MessageBox.Show(this, "Only needed if Windows does not recognise the programmer.\n\nThis opens Zadig, a free driver tool (Windows will ask for permission).\n\n1. Options, List All Devices\n2. Pick CMSIS-DAP v2 Interface. Pick nothing else.\n3. Choose WinUSB and press Install.\n\nOpen it now?",
            "Fix driver", MessageBoxButtons.OKCancel, MessageBoxIcon.Information) != DialogResult.OK) return;
        try
        {
            Directory.CreateDirectory(work);
            string z = Path.Combine(work, "zadig.exe");
            File.WriteAllBytes(z, Res("zadig.exe"));
            Process.Start(new ProcessStartInfo(z) { UseShellExecute = true });
        }
        catch (Exception x) { MessageBox.Show(this, "Zadig did not open: " + x.Message, "Fix driver"); }
    }

    void SaveGuide(object sender, EventArgs e)
    {
        using (var d = new SaveFileDialog { FileName = "XB-HDMI Flasher - printable guide.html", Filter = "Web page|*.html" })
        {
            if (d.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                File.WriteAllBytes(d.FileName, Res("guide.html"));
                File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(d.FileName), "debugprobe_on_pico.uf2"), Res("debugprobe_on_pico.uf2"));
                Process.Start(new ProcessStartInfo(d.FileName) { UseShellExecute = true });
            }
            catch (Exception x) { MessageBox.Show(this, "Could not save the guide: " + x.Message, "XB-HDMI Flasher"); }
        }
    }

    // Everything needed to build this app again, written back out of the exe
    void SaveSource(object sender, EventArgs e)
    {
        using (var d = new FolderBrowserDialog { Description = "Where should the source folder go?" })
        {
            if (d.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                string dir = Path.Combine(d.SelectedPath, "XB-HDMI Flasher source");
                Directory.CreateDirectory(dir);
                foreach (var n in Assembly.GetExecutingAssembly().GetManifestResourceNames())
                    File.WriteAllBytes(Path.Combine(dir, n), Res(n));
                MessageBox.Show(this, "Saved to:\n" + dir, "Save source files");
            }
            catch (Exception x) { MessageBox.Show(this, "Could not save the source: " + x.Message, "Save source files"); }
        }
    }

    // ---------- the board ----------
    void Unpack()
    {
        Directory.CreateDirectory(work);
        string root = Path.Combine(work, "openocd");
        string done = Path.Combine(root, "unpacked.txt");
        if (!File.Exists(done))
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
            Directory.CreateDirectory(root);
            string zip = Path.Combine(work, "openocd.zip");
            File.WriteAllBytes(zip, Res("openocd.zip"));
            ZipFile.ExtractToDirectory(zip, root);
            File.Delete(zip);
            File.WriteAllText(done, "ok");
        }
        ocd = Path.Combine(root, "xpack-openocd-0.12.0-7");
        File.WriteAllBytes(Path.Combine(work, "job.tcl"), Res("job.tcl"));
    }

    class Result { public bool done, saved, board; public string stop, chip; public int ver = -1; public StringBuilder all = new StringBuilder(); }

    static string Tcl(string path)
    {
        if (path.IndexOfAny(new[] { '{', '}', '"' }) >= 0) throw new Exception("That folder name has a character the programmer cannot use: " + path);
        return "{" + path.Replace('\\', '/') + "}";
    }

    // Runs one job from job.tcl and reports what it said
    void Run(string call, Action<Result> after)
    {
        SetBusy(true);
        ThreadPool.QueueUserWorkItem(o =>
        {
            var r = new Result();
            try
            {
                Unpack();
                // the command goes in a file, so that spaces in folder names never matter
                File.WriteAllText(Path.Combine(work, "run.tcl"), "source job.tcl\nif {[catch { " + call + " } why]} { echo \"APP:STOP error $why\"; shutdown error }\nshutdown\n", new UTF8Encoding(false));
                var si = new ProcessStartInfo(Path.Combine(ocd, "bin\\openocd.exe"), "-s \"" + Path.Combine(ocd, "openocd\\scripts") + "\" -f run.tcl")
                { WorkingDirectory = work, UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true };
                using (var p = new Process { StartInfo = si })
                {
                    DataReceivedEventHandler h = (s, e) => { if (e.Data != null) lock (r) Line(r, e.Data); };
                    p.OutputDataReceived += h; p.ErrorDataReceived += h;
                    p.Start(); p.BeginOutputReadLine(); p.BeginErrorReadLine();
                    if (!p.WaitForExit(180000)) { p.Kill(); r.stop = "error timed out"; }
                    else p.WaitForExit();
                }
                File.WriteAllText(Path.Combine(work, "last-log.txt"), r.all.ToString());
            }
            catch (Exception x) { r.stop = "error " + x.Message; r.all.AppendLine(x.Message); }
            Ui(() => { SetBusy(false); Show(r); after(r); });
        });
    }

    void Line(Result r, string s)
    {
        r.all.AppendLine(s);
        if (!s.StartsWith("APP:")) return;
        var w = s.Substring(4).Split(new[] { ' ' }, 3);
        if (w[0] == "BOARD") { r.board = true; r.chip = s.Substring(10); }
        else if (w[0] == "VER") int.TryParse(w[1], out r.ver);
        else if (w[0] == "STOP") r.stop = s.Substring(9);
        else if (w[0] == "SAVED") { r.saved = true; Ui(() => Log("Backup saved")); }
        else if (w[0] == "DONE") r.done = true;
        else if (w[0] == "STEP") { int n = int.Parse(w[1]); string t = w[2]; Ui(() => { Step(t, n); Log(t); }); }
    }

    static string Version(int v) { return (v >> 16) + "." + ((v >> 8) & 255) + "." + (v & 255); }

    // Plain words for whatever went wrong
    string Problem(Result r)
    {
        string a = r.all.ToString();
        if (r.stop == "locked") return "The board is locked. Nothing was changed.";
        if (r.stop == "notboard") return "That is not the chip this firmware is for. Nothing was changed.";
        if (r.stop == "nobackup") return "A backup could not be made, so nothing was written.";
        if (r.stop == "restored") return "Writing failed. The old contents were put back.";
        if (r.stop == "broken") return "Writing failed. Keep it powered, check the wires and press Restore.";
        if (a.Contains("unable to find a matching CMSIS-DAP") || a.Contains("unable to open CMSIS-DAP"))
            return probe ? "Programmer is busy: close other flashing or test windows" : "No programmer found: check the USB cable";
        if (!r.board) return "Programmer found, board not detected: check power and wires";
        return "Something went wrong. Details are in the log on the Flash tab.";
    }

    void Show(Result r)
    {
        board = r.board;
        if (r.board) probe = true;
        Dots();
        if (r.board && r.ver >= 0)
        {
            onBoard.Text = r.ver > 0 ? "XB-HDMI " + Version(r.ver) : "Not XB-HDMI";
            onBoardSub.Text = "STM32F030, 64 KB, not locked";
        }
        else { onBoard.Text = "Not read"; onBoardSub.Text = "See the message below"; }
    }

    void Failed(Result r)
    {
        string why = Problem(r);
        Step(why, 0);
        Log(why);
        foreach (var l in r.all.ToString().Split('\n'))
            if (l.Contains("Error") || l.StartsWith("APP:STOP")) Log("  " + l.Trim());
    }

    void Check()
    {
        Say(wireResult, "Checking...", Color.White);
        Run("job_check", r =>
        {
            if (r.done && r.stop == null) Say(wireResult, "Board found" + (r.ver > 0 ? ": XB-HDMI " + Version(r.ver) : ""), Lime);
            else Say(wireResult, Problem(r), Red);
        });
    }

    static string BackupName()
    {
        string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "RetroModz\\XB-HDMI backups");
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, "board " + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss") + ".bin");
    }

    void Backup()
    {
        string f;
        try { f = BackupName(); Tcl(f); } catch (Exception x) { Log(x.Message); return; }
        log.Clear(); Step("Backing up", 10);
        Run("job_backup " + Tcl(f), r =>
        {
            if (r.done && r.saved) { Step("Backup finished", 100); Log("Saved: " + f); }
            else Failed(r);
        });
    }

    void ChooseFile(object sender, EventArgs e)
    {
        using (var d = new OpenFileDialog { Title = "Pick xb-hdmi-board.bin (Cancel goes back to the built-in one)", Filter = "XB-HDMI board file|*.bin" })
        {
            if (d.ShowDialog(this) != DialogResult.OK) { chosen = null; fileName.Text = "XB-HDMI " + BuiltIn; fileSub.Text = "Built in"; return; }
            var data = File.ReadAllBytes(d.FileName);
            // a whole-board file is 61440 bytes with an XB-HDMI label at 4096; anything else is refused
            if (data.Length != 61440 || BitConverter.ToUInt32(data, 0x1000) != 0x31484258)
            {
                MessageBox.Show(this, "That is not an XB-HDMI board file.\n\nUse xb-hdmi-board.bin. To put a backup back, use Restore.", "XB-HDMI Flasher");
                return;
            }
            chosen = d.FileName;
            fileName.Text = "XB-HDMI " + Version((int)BitConverter.ToUInt32(data, 0x1004));
            fileSub.Text = Path.GetFileName(d.FileName);
        }
    }

    void Write(bool restore)
    {
        string image = null;
        if (restore)
        {
            using (var d = new OpenFileDialog { Title = "Pick a backup to put back", Filter = "Board backup|*.bin" })
            {
                try { d.InitialDirectory = Path.GetDirectoryName(BackupName()); } catch { }
                if (d.ShowDialog(this) != DialogResult.OK) return;
                if (new FileInfo(d.FileName).Length != 65536) { MessageBox.Show(this, "A board backup is exactly 64 KB. That file is not.", "Restore"); return; }
                image = d.FileName;
            }
        }
        string what = restore ? "Put this backup back on the board?\n\n" + Path.GetFileName(image) : "Write " + fileName.Text + " to the board?";
        if (MessageBox.Show(this, what + "\n\nThe board is backed up first. Keep it powered until it finishes.", "XB-HDMI Flasher", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
        string copy, call;
        try
        {
            Directory.CreateDirectory(work);
            copy = BackupName();
            string staged = Path.Combine(work, "image.bin");
            File.WriteAllBytes(staged, restore || chosen != null ? File.ReadAllBytes(image ?? chosen) : Res("xb-hdmi-board.bin"));
            call = "job_write " + Tcl(staged) + " " + Tcl(copy);
        }
        catch (Exception x) { Log(x.Message); return; }
        log.Clear(); Step("Connecting", 8);
        Run(call, r =>
        {
            if (r.done && r.stop == null) { Step("Finished: written and checked", 100); Log("Finished. Old contents saved in: " + copy); }
            else Failed(r);
        });
    }

    void Step(string t, int n) { stepText.Text = t; pct = n; stepPct.Text = n > 0 ? n + "%" : ""; bar.Invalidate(); }
    void Log(string t) { log.AppendText(t + "\r\n"); }
    void SetBusy(bool b) { busy = b; foreach (var x in actions) x.Enabled = !b; }
}
