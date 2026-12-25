using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace FocusMode
{
    internal partial class Desktop : Form
    {
        readonly JavaScriptSerializer json = new JavaScriptSerializer();
#if TEST
        Session session { get { return engine.session; } }
#endif
        readonly Timer monitor = new Timer { Interval = 125 };
        readonly string file;
        CoreWebView2Controller browser;
        bool scanning;
        bool opening;
        bool reloading;
#if !TEST
        int loadingTicks;
#endif
        int ticks;
        CoreWebView2 Web { get { return browser.CoreWebView2; } }

        internal Desktop(string root)
        {
            file = Path.Combine(root, "preferences.json");
            SetupTray();
            Text = "Lock TF in - Focus Mode & App Blocker";
            FormBorderStyle = FormBorderStyle.None;
            BackColor = Color.FromArgb(245, 244, 237);
            StartPosition = FormStartPosition.CenterScreen;
            var area = Screen.PrimaryScreen.WorkingArea;
            using (var g = Graphics.FromHwnd(IntPtr.Zero))
            {
                double scale = g.DpiX / 96d;
                MinimumSize = new Size((int)(360 * scale), (int)(320 * scale));
                Size = new Size(Math.Min(area.Width - 40, (int)(1240 * scale)),
                    Math.Min(area.Height - 80, (int)(900 * scale)));
            }
            Shown += async delegate
            {
                try
                {
                    var environment = await CoreWebView2Environment.CreateAsync(null, Path.Combine(root, "WebView"));
                    if (IsDisposed) return;
                    var controller = await environment.CreateCoreWebView2ControllerAsync(Handle);
                    if (IsDisposed) { controller.Close(); return; }
                    browser = controller;
                    // Windows restores focus itself. Forcing WebView2.MoveFocus during
                    // WM_ACTIVATE can run before its child window is visible again.
                    UpdateBrowserBounds();
                    Resize += BrowserResized;
                    Move += BrowserMoved;
                    Web.Settings.AreBrowserAcceleratorKeysEnabled = false;
                    Web.Settings.AreDefaultContextMenusEnabled = false;
                    Web.Settings.AreDevToolsEnabled = false;
                    Web.Settings.AreHostObjectsAllowed = false;
                    Web.Settings.IsStatusBarEnabled = false;
                    Web.Settings.IsZoomControlEnabled = false;
                    Web.NavigationStarting += (s, e) => {
                        e.Cancel = !opening || !e.Uri.StartsWith("data:text/html", StringComparison.OrdinalIgnoreCase);
                        opening = false;
                    };
                    Web.NewWindowRequested += (s, e) => { e.Handled = true; };
                    Web.WebMessageReceived += Receive;
                    Web.ProcessFailed += (s, e) => {
                        if (e.ProcessFailedKind != CoreWebView2ProcessFailedKind.RenderProcessExited &&
                            e.ProcessFailedKind != CoreWebView2ProcessFailedKind.BrowserProcessExited) return;
                        // Keep the native deadline and tray alive through one renderer restart.
                        if (ready && !reloading && e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited)
                        {
                            ready = false;
                            reloading = true;
                            BeginInvoke(new Action(() => {
                                try { OpenPage(Page()); }
                                catch (Exception ex) { Abort(ex); }
                            }));
                            return;
                        }
                        Abort(new Exception("The Windows WebView2 process stopped. Please reopen FocusMode."));
                    };
                    monitor.Tick += delegate {
                        engine.Poll();
                        if (reopen.WaitOne(0)) Reveal(false);
                        if (ready && ++ticks % 16 == 0) Send(new { type = "wake" });
#if !TEST
                        if (!ready && ++loadingTicks > 160)
                            Abort(new Exception("FocusMode could not load the interface. Please reopen the app."));
#endif
                    };
                    monitor.Start();
#if TEST
                    await RunTests();
                    Close();
#else
                    OpenPage(Page());
#endif
                }
                catch (Exception ex) { Abort(ex); }
            };
            FormClosed += delegate {
                Resize -= BrowserResized;
                Move -= BrowserMoved;
                monitor.Dispose();
                if (browser != null) browser.Close();
            };
        }

        void UpdateBrowserBounds()
        {
            if (!Visible || WindowState == FormWindowState.Minimized || ClientSize.Width < 1 || ClientSize.Height < 1)
            {
                browser.IsVisible = false;
                return;
            }
            browser.Bounds = ClientRectangle;
            browser.IsVisible = true;
        }

        void BrowserResized(object sender, EventArgs args)
        {
            UpdateBrowserBounds();
            if (browser.IsVisible && !opening) ReportFrame();
        }

        void BrowserMoved(object sender, EventArgs args)
        {
            if (WindowState != FormWindowState.Minimized && browser.IsVisible)
                browser.NotifyParentWindowPositionChanged();
        }

        void OpenPage(string page)
        {
#if !TEST
            loadingTicks = 0;
#endif
            opening = true;
            Web.NavigateToString(page);
        }

        void Abort(Exception ex)
        {
            failed = true;
            monitor.Stop();
            Bootstrap.Fail(ex);
            Close();
        }

        object Legacy()
        {
            var path = Path.Combine(Path.GetDirectoryName(file), "apps.txt");
            if (!File.Exists(path)) return null;
            var apps = new List<object>();
            foreach (string line in File.ReadAllLines(path))
            {
                if (line.Length < 2 || (line[0] != '+' && line[0] != '-') || !Session.Allowed(line.Substring(1))) continue;
                var entry = Catalog.Describe(Catalog.MainExe(line.Substring(1)));
                apps.Add(new { id = "import-" + apps.Count, name = entry.Name, exe = entry.Exe,
                    category = Category(entry), detail = entry.Exe, blocked = line[0] == '+', custom = entry.Category == "Custom" });
            }
            return new { apps };
        }

        string Page()
        {
            object saved = File.Exists(file) ? json.DeserializeObject(File.ReadAllText(file)) : Legacy();
            var data = Convert.ToBase64String(Encoding.UTF8.GetBytes(json.Serialize(new { saved, startup })));
            return HideScrollbars(Encoding.UTF8.GetString(Bootstrap.Resource("desktop.html")).Replace("__BOOT_DATA__", data));
        }

        void Send(object message) { Web.PostWebMessageAsJson(json.Serialize(message)); }
        void ReportFrame() { Send(new { type = "frame", maximized = WindowState == FormWindowState.Maximized, fullscreen }); }

        public class Command
        {
            public string type { get; set; }
            public string name { get; set; }
            public int edge { get; set; }
            public string json { get; set; }
            public long until { get; set; }
            public bool hard { get; set; }
            public string exception { get; set; }
            public long expires { get; set; }
            public string[] enabled { get; set; }
        }

        void Receive(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            if (e.Source != "about:blank" || IsDisposed) return;
            try
            {
                var cmd = json.Deserialize<Command>(e.WebMessageAsJson);
                switch (cmd.type)
                {
                    case "frame": BeginInvoke(new Action(() => FrameAction(cmd.name, cmd.edge))); break;
                    case "ready":
                        ready = true;
                        if (!reloading && Environment.GetCommandLineArgs().Contains("--tray") && Visible) ToTray();
                        reloading = false;
                        break;
                    case "startup": SetStartup(cmd.name == "on"); break;
                    case "newKey": if (!engine.Running) NewKey(); break;
                    case "digest": Send(new {type="digest", hash=Digest(cmd.name)}); break;
                    case "release": engine.Release(); break;
                    case "scan": ReportFrame(); Scan(); break;
                    case "resolve": BeginInvoke(new Action(() => Resolve(cmd.name))); break;
                    case "session":
#if TEST
                        cmd.enabled = cmd.enabled.Where(n => n == "WindowFixture.exe").ToArray();
#endif
                        engine.Configure(cmd);
                        tray.Visible = engine.Running || !Visible;
                        tray.Text = engine.Running ? (engine.hard ? "FocusMode | Hardcore" : "FocusMode | Focusing") : "FocusMode";
                        break;
                    case "save":
                        string temp = file + ".tmp";
                        File.WriteAllText(temp, cmd.json);
                        if (File.Exists(file)) File.Replace(temp, file, null);
                        else File.Move(temp, file);
                        break;
                }
            }
            catch (Exception ex) { BeginInvoke(new Action(() => Abort(ex))); }
        }

        // The handoff defines only three categories. Media suggestions use Social.
        static string Category(AppEntry app)
        {
            return app.Category == "Browser" || app.Category == "Gaming" ? app.Category : "Social";
        }

        void Scan()
        {
            if (scanning) return;
            scanning = true;
            var thread = new System.Threading.Thread(new System.Threading.ThreadStart(delegate {
                var result = new Discovery();
                result.Scan();
                var apps = result.Found.Where(Session.Allowed).Select(Catalog.Describe)
                    .OrderBy(a => a.Name).Select(a => new { name = a.Name, exe = a.Exe, category = Category(a) }).ToArray();
                try
                {
                    BeginInvoke(new Action(delegate {
                        scanning = false;
                        if (!IsDisposed) Send(new { type = "found", apps });
                    }));
                }
                catch (InvalidOperationException) { /* The window closed during the scan. */ }
            }));
            thread.IsBackground = true;
            thread.SetApartmentState(System.Threading.ApartmentState.STA);
            thread.Start();
        }

        void Resolve(string name)
        {
            AppEntry app;
            string exe = name;
            if (Catalog.ByLabel.TryGetValue(name, out app)) exe = app.Exe;
            else if (!Session.Allowed(exe))
            {
                using (var dialog = new OpenFileDialog { Title = "Select the Windows application for " + name,
                    Filter = "Applications (*.exe)|*.exe", RestoreDirectory = true })
                {
                    if (dialog.ShowDialog(this) != DialogResult.OK) return;
                    exe = Path.GetFileName(dialog.FileName);
                }
            }
            if (!Session.Allowed(exe))
            {
                MessageBox.Show(this, "Choose a desktop application instead of a system component.", "FocusMode");
                return;
            }
            Send(new { type = "resolved", exe = Catalog.MainExe(exe) });
        }
    }
}

