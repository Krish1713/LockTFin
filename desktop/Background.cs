using System;
using System.Drawing;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace FocusMode
{
    // The native engine keeps the original rules while the WebView is hidden.
    // A timed exception expires here even if the renderer's timers are suspended.
    internal sealed class BackgroundEngine
    {
        internal readonly Session session = new Session();
        internal long until;
        string[] rules = new string[0];
        string exception;
        long expires;
        internal bool hard;
        internal static long Now { get { return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(); } }
        internal bool Running { get { return Now < until; } }

        internal void Configure(Desktop.Command cmd)
        {
            if (!hard || !Running)
            {
                until = cmd.until;
                if (until <= Now || until > Now + 26 * 3600000L) until = 0;
                rules = cmd.enabled ?? new string[0];
                hard = cmd.hard && Running;
            }
            exception = hard && cmd.expires > Now ?
                cmd.exception : null;
            expires = Math.Min(cmd.expires, Now + 300000);
            Apply();
        }

        internal void Release()
        {
            hard = false;
            until = 0;
            exception = null;
            Apply();
        }

        void Apply()
        {
            session.Apply(until, rules.Where(x => !Catalog.Compare.Equals(x, exception)).ToArray());
            session.Poll(true);
        }

        internal void Poll()
        {
            if (exception != null && Now >= expires) { exception = null; Apply(); }
            else session.Poll(false);
        }
    }

    internal partial class Desktop
    {
        readonly BackgroundEngine engine = new BackgroundEngine();
        readonly NotifyIcon tray = new NotifyIcon { Text = "FocusMode", Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) };
        readonly ContextMenuStrip menu = new ContextMenuStrip();
        readonly EventWaitHandle reopen = new EventWaitHandle(false, EventResetMode.AutoReset, Bootstrap.Reopen);
        bool failed;
        bool ready;
        bool startup;
        const string RunPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        static string StartupCommand {
            get { return "\"" + Application.ExecutablePath + "\" --tray" +
                (Environment.GetCommandLineArgs().Contains("--portable") ? " --portable" : ""); }
        }

        void SetupTray()
        {
#if !TEST
            try { startup = (string)Registry.GetValue(@"HKEY_CURRENT_USER\" + RunPath, "FocusMode", "") == StartupCommand; }
            catch (Exception) { startup = false; }
#else
            startup = false;
#endif
            Icon = tray.Icon;
            menu.Items.Add("Open FocusMode", null, (s,e) => Reveal(false));
            var recover = menu.Items.Add("Emergency unlock", null, (s,e) => Reveal(true));
            var quit = menu.Items.Add("Quit", null, (s,e) => {
                if (engine.Running) Reveal(engine.hard);
                else Close();
            });
            menu.Opening += (s,e) => {
                recover.Available = engine.Running && engine.hard;
                quit.Text = engine.Running ? "End session to quit…" : "Quit";
            };
            tray.ContextMenuStrip = menu;
            tray.DoubleClick += (s,e) => Reveal(false);
            FormClosing += (s,e) => {
                if (failed || e.CloseReason != CloseReason.UserClosing) return;
                if (!ready || engine.Running) {
                    e.Cancel = true;
                    ToTray();
                }
            };
            FormClosed += (s,e) => { tray.Dispose(); menu.Dispose(); reopen.Dispose(); };
        }

        void SetStartup(bool on)
        {
            string error = "";
            try
            {
#if !TEST
                using (var key = Registry.CurrentUser.CreateSubKey(RunPath)) {
                    if (on) key.SetValue("FocusMode", StartupCommand);
                    else if ((string)key.GetValue("FocusMode") == StartupCommand) key.DeleteValue("FocusMode", false);
                }
#endif
                startup = on;
            }
            catch (Exception) { error = "Windows could not change the sign-in setting."; }
            Send(new {type="startup", startup, error});
        }

        void ToTray()
        {
            tray.Visible = true;
            Hide();
            if (browser != null) browser.IsVisible = false;
            tray.ShowBalloonTip(2500, "FocusMode", engine.Running ?
                "Focus continues. Open FocusMode from the tray to manage your session." :
                "FocusMode is running in the tray.", ToolTipIcon.Info);
        }

        void Reveal(bool emergency)
        {
            if (!Visible) Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            UpdateBrowserBounds();
            Activate();
            if (ready) Send(new { type= emergency ? "emergency" : "showFocus" });
        }

        static string Digest(string code)
        {
            string value = (code ?? "").Replace("-", "").Replace(" ", "").ToUpperInvariant();
            using (var sha = SHA256.Create())
                return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(value)));
        }

        void NewKey()
        {
            var bytes = new byte[12];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
            var text = BitConverter.ToString(bytes).Replace("-", "");
            var code = String.Join("-", Enumerable.Range(0, 6).Select(i => text.Substring(i*4,4)));
            Send(new {type="newKey", code, hash=Digest(code)});
        }
    }
}
