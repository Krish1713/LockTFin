using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace FocusMode
{
    internal sealed class AppEntry
    {
        public readonly string Name, Category, Exe;
        public readonly string[] Labels;

        public AppEntry(string category, string name, string exe, params string[] otherNames)
        {
            Name = name;
            Category = category;
            Exe = exe;
            Labels = new[] { name }.Concat(otherNames).ToArray();
        }
    }

    // One toggle represents one executable name. Labels only help locate installations.
    internal static class Catalog
    {
        public static readonly AppEntry[] Known = {
            new AppEntry("Social", "Discord", "Discord.exe"),
            new AppEntry("Social", "Discord Canary", "DiscordCanary.exe"),
            new AppEntry("Social", "Discord PTB", "DiscordPTB.exe"),
            new AppEntry("Social", "Telegram", "Telegram.exe", "Telegram Desktop"),
            new AppEntry("Social", "WhatsApp", "WhatsApp.exe", "WhatsApp Desktop"),
            new AppEntry("Social", "Signal", "Signal.exe"),
            new AppEntry("Social", "Messenger", "Messenger.exe"),
            new AppEntry("Social", "Slack", "slack.exe"),
            new AppEntry("Social", "WeChat", "WeChat.exe"),
            new AppEntry("Social", "LINE", "LINE.exe"),
            new AppEntry("Gaming", "Steam", "steam.exe"),
            new AppEntry("Gaming", "Epic Games Launcher", "EpicGamesLauncher.exe"),
            new AppEntry("Gaming", "Battle.net", "Battle.net.exe", "Blizzard Battle.net"),
            new AppEntry("Gaming", "Riot Client", "RiotClientServices.exe"),
            new AppEntry("Gaming", "EA app", "EADesktop.exe", "EA"),
            new AppEntry("Gaming", "Ubisoft Connect", "UbisoftConnect.exe"),
            new AppEntry("Gaming", "GOG Galaxy", "GalaxyClient.exe", "GOG Galaxy 2.0"),
            new AppEntry("Gaming", "Xbox", "XboxPcApp.exe"),
            new AppEntry("Gaming", "Roblox", "RobloxPlayerBeta.exe", "Roblox Player"),
            new AppEntry("Gaming", "Minecraft Launcher", "MinecraftLauncher.exe"),
            new AppEntry("Gaming", "Minecraft for Windows", "Minecraft.Windows.exe"),
            new AppEntry("Gaming", "Fortnite", "FortniteClient-Win64-Shipping.exe"),
            new AppEntry("Gaming", "VALORANT", "VALORANT-Win64-Shipping.exe"),
            new AppEntry("Gaming", "League of Legends", "League of Legends.exe"),
            new AppEntry("Gaming", "Counter-Strike 2", "cs2.exe"),
            new AppEntry("Gaming", "Dota 2", "dota2.exe"),
            new AppEntry("Gaming", "Rocket League", "RocketLeague.exe"),
            new AppEntry("Gaming", "Apex Legends", "r5apex.exe"),
            new AppEntry("Gaming", "Grand Theft Auto V", "GTA5.exe"),
            new AppEntry("Media", "Spotify", "Spotify.exe", "Spotify Music"),
            new AppEntry("Media", "Apple Music", "AppleMusic.exe"),
            new AppEntry("Media", "iTunes", "iTunes.exe"),
            new AppEntry("Media", "VLC media player", "vlc.exe", "VLC"),
            new AppEntry("Browser", "Google Chrome", "chrome.exe"),
            new AppEntry("Browser", "Microsoft Edge", "msedge.exe"),
            new AppEntry("Browser", "Mozilla Firefox", "firefox.exe", "Firefox"),
            new AppEntry("Browser", "Brave", "brave.exe", "Brave Browser"),
            new AppEntry("Browser", "Opera", "opera.exe", "Opera GX", "Opera Stable"),
            new AppEntry("Browser", "Vivaldi", "vivaldi.exe"),
            new AppEntry("Browser", "Arc", "Arc.exe")
        };

        public static readonly StringComparer Compare = StringComparer.OrdinalIgnoreCase;
        public static readonly Dictionary<string, AppEntry> ByExe = Known.ToDictionary(a => a.Exe, Compare);
        // Some launchers delegate their foreground windows to their own UI process.
        public static readonly Dictionary<string, string> UiProcesses = new Dictionary<string, string>(Compare)
        {
            { "steamwebhelper.exe", "steam.exe" },
            { "RiotClientUx.exe", "RiotClientServices.exe" }
        };

        public static string MainExe(string exe)
        {
            string main;
            return UiProcesses.TryGetValue(exe, out main) ? main : exe;
        }

        public static string ProcessNames(string exe)
        {
            return String.Join(", ", new[] { exe }.Concat(UiProcesses.Where(p => Compare.Equals(p.Value, exe)).Select(p => p.Key)));
        }
        public static readonly Dictionary<string, AppEntry> ByLabel = Known
            .SelectMany(a => a.Labels.Select(label => new { label, a }))
            .ToDictionary(pair => pair.label, pair => pair.a, Compare);

        public static AppEntry Describe(string exe)
        {
            AppEntry app;
            return ByExe.TryGetValue(exe, out app) ? app :
                new AppEntry("Custom", Path.GetFileNameWithoutExtension(exe), exe);
        }
    }

    internal class Discovery
    {
        public readonly HashSet<string> Found = new HashSet<string>(Catalog.Compare);
        public bool Partial { get; private set; }

        internal void MatchExe(string exe)
        {
            AppEntry app;
            if (exe != null && Catalog.ByExe.TryGetValue(Catalog.MainExe(exe), out app)) Found.Add(app.Exe);
        }

        internal void MatchLabel(string label)
        {
            if (String.IsNullOrWhiteSpace(label)) return;
            label = label.Trim();
            AppEntry app;
            if (Catalog.ByLabel.TryGetValue(label, out app)) Found.Add(app.Exe);
            else if (label.StartsWith("Roblox Player for ", StringComparison.OrdinalIgnoreCase))
                Found.Add("RobloxPlayerBeta.exe");
            else if (label.StartsWith("Mozilla Firefox (", StringComparison.OrdinalIgnoreCase))
                Found.Add("firefox.exe");
        }

        private void RegistryApps(RegistryHive hive, RegistryView view)
        {
            using (var root = RegistryKey.OpenBaseKey(hive, view))
            {
                const string windows = @"SOFTWARE\Microsoft\Windows\CurrentVersion\";
                try
                {
                    using (var paths = root.OpenSubKey(windows + "App Paths"))
                        if (paths != null)
                            foreach (string exe in paths.GetSubKeyNames()) MatchExe(exe);
                }
                catch (UnauthorizedAccessException) { Partial = true; }
                catch (System.Security.SecurityException) { Partial = true; }

                using (var installed = root.OpenSubKey(windows + "Uninstall"))
                {
                    if (installed == null) return;
                    foreach (var key in installed.GetSubKeyNames())
                    {
                        try
                        {
                            using (var item = installed.OpenSubKey(key))
                            {
                                if (item == null) continue;
                                MatchLabel(item.GetValue("DisplayName") as string);
                                var icon = item.GetValue("DisplayIcon") as string;
                                if (String.IsNullOrWhiteSpace(icon)) continue;
                                int comma = icon.LastIndexOf(',');
                                int index;
                                if (comma >= 0 && Int32.TryParse(icon.Substring(comma + 1), out index))
                                    icon = icon.Substring(0, comma);
                                MatchExe(Path.GetFileName(icon.Trim().Trim('"')));
                            }
                        }
                        catch (Exception) { Partial = true; }
                    }
                }
            }
        }

        // AppsFolder includes Store registrations and Start menu shortcuts.
        private void ShellApps()
        {
            dynamic shell = null, folder = null, items = null;
            try
            {
                shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application", true));
                folder = shell.NameSpace("shell:AppsFolder");
                items = folder.Items();
                int count = items.Count;
                for (int i = 0; i < count; i++)
                {
                    dynamic item = null;
                    try
                    {
                        item = items.Item(i);
                        MatchLabel((string)item.Name);
                    }
                    catch (Exception) { Partial = true; }
                    finally { if (item != null) Marshal.ReleaseComObject((object)item); }
                }
            }
            finally
            {
                if (items != null) Marshal.ReleaseComObject((object)items);
                if (folder != null) Marshal.ReleaseComObject((object)folder);
                if (shell != null) Marshal.ReleaseComObject((object)shell);
            }
        }

        public void Scan()
        {
            foreach (var hive in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine })
                foreach (var view in new[] { RegistryView.Registry32, RegistryView.Registry64 })
                {
                    if (view == RegistryView.Registry64 && !Environment.Is64BitOperatingSystem) continue;
                    try { RegistryApps(hive, view); }
                    catch (Exception) { Partial = true; }
                }
            try
            {
                using (var self = Process.GetCurrentProcess())
                    foreach (var process in Process.GetProcesses())
                        using (process)
                            try
                            {
                                if (process.SessionId == self.SessionId) MatchExe(process.ProcessName + ".exe");
                            }
                            catch (Exception) { /* Process ended or cannot be inspected. */ }
            }
            catch (Exception) { Partial = true; }
            try { ShellApps(); }
            catch (Exception) { Partial = true; }
        }
    }
}
