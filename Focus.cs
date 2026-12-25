using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace FocusMode
{
    // Only filenames selected in the UI reach this policy. No machine-wide rules are installed.
    internal sealed class Session
    {
        static readonly HashSet<string> Reserved = new HashSet<string>(new[] {
            "explorer.exe", "FocusMode.exe", "dwm.exe", "sihost.exe", "taskmgr.exe",
            "winlogon.exe", "ShellExperienceHost.exe", "StartMenuExperienceHost.exe",
            "ApplicationFrameHost.exe", "SearchHost.exe", "LockApp.exe", "SystemSettings.exe",
            "consent.exe", "RuntimeBroker.exe", "svchost.exe", "msedgewebview2.exe", "conhost.exe",
            "csrss.exe", "lsass.exe", "services.exe", "wininit.exe", "smss.exe", "dllhost.exe"
        }, Catalog.Compare);

        public static bool Allowed(string exe)
        {
            return !String.IsNullOrWhiteSpace(exe) && exe.Length > 4 && exe.Length <= 255 &&
                exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) &&
                exe.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && !Reserved.Contains(exe);
        }

        readonly Dictionary<string, DateTime> selected = new Dictionary<string, DateTime>(Catalog.Compare);
        readonly HashSet<IntPtr> requested = new HashSet<IntPtr>();
        DateTime until;
        internal bool Active { get { return DateTime.UtcNow < until && selected.Count > 0; } }

        internal void Apply(long deadline, string[] names)
        {
            var now = DateTime.UtcNow;
            if (!Active) { selected.Clear(); requested.Clear(); }
            until = DateTimeOffset.FromUnixTimeMilliseconds(Math.Max(0, deadline)).UtcDateTime;
            if (until <= now || until > now.AddHours(26))
            {
                until = DateTime.MinValue;
                selected.Clear();
                requested.Clear();
                return;
            }
            var incoming = new HashSet<string>(names.Where(Allowed).Select(Catalog.MainExe), Catalog.Compare);
            foreach (string removed in selected.Keys.Except(incoming, Catalog.Compare).ToArray()) selected.Remove(removed);
            foreach (string exe in incoming) if (!selected.ContainsKey(exe)) selected[exe] = now;
        }

        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr window, int action);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr window, int cmd);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hwnd, uint message, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder path, ref int length);
        [DllImport("kernel32.dll")] static extern bool GetProcessTimes(IntPtr process, out long created,
            out long exit, out long kernel, out long user);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll")] static extern uint GetCurrentProcessId();
        delegate bool WindowCallback(IntPtr hwnd, IntPtr state);
        [DllImport("user32.dll")] static extern bool EnumWindows(WindowCallback callback, IntPtr state);
        readonly StringBuilder path = new StringBuilder(32768);
        int tick;

        internal void Poll(bool all)
        {
            if (!Active) return;
            if (all || tick++ % 8 == 0)
                EnumWindows(delegate(IntPtr hwnd, IntPtr unused) { Check(hwnd); return true; }, IntPtr.Zero);
            else Check(GetForegroundWindow());
        }

        internal void Check(IntPtr hwnd)
        {
            if (!Active || hwnd == IntPtr.Zero || IsIconic(hwnd) || !IsWindowVisible(hwnd)) return;
            uint pid;
            GetWindowThreadProcessId(hwnd, out pid);
            if (pid == 0 || pid == GetCurrentProcessId()) return;
            IntPtr process = OpenProcess(0x1000, false, pid);
            if (process == IntPtr.Zero) return;
            try
            {
                int length = path.Capacity;
                if (!QueryFullProcessImageName(process, 0, path, ref length)) return;
                string full = path.ToString();
                if (full.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows) + "\\",
                    StringComparison.OrdinalIgnoreCase)) return;
                string exe = Path.GetFileName(full);
                DateTime enabled;
                if (!selected.TryGetValue(Catalog.MainExe(exe), out enabled)) return;
                long created, exit, kernel, user;
                uint verify;
                GetWindowThreadProcessId(hwnd, out verify);
                if (verify != pid) return;
                // Only ask a newly launched main window to close once. Never kill a process
                // or accept save/discard prompts. Older windows and helpers just minimize.
                if (GetWindow(hwnd, 4) == IntPtr.Zero && !Catalog.UiProcesses.ContainsKey(exe) &&
                    GetProcessTimes(process, out created, out exit, out kernel, out user) &&
                    created >= enabled.ToFileTimeUtc() && requested.Add(hwnd))
                    PostMessage(hwnd, 0x0010, IntPtr.Zero, IntPtr.Zero);
                ShowWindowAsync(hwnd, 6);
            }
            finally { CloseHandle(process); }
        }
    }
}
