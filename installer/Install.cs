using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using Microsoft.Win32;

namespace LockSetup
{
    internal static class Install
    {
        internal const string App = "FocusMode.exe";
        internal const string Manager = "Uninstall.exe";
        internal const string Name = "Lock TF in";
        const string Identity = "LockTFIn.69f541";
        const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string Key = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + Identity;
        internal static string Version { get { return Assembly.GetExecutingAssembly().GetName().Version.ToString(3); } }
        internal static string DefaultDir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs",Name); } }
#if SETUP_TEST
        internal static string Shortcut;
        internal static Dictionary<string,object> TestKey;
        internal static string TestRun;
#else
        internal static readonly string Shortcut = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),Name+".lnk");
#endif
        static string Read(string field)
        {
#if SETUP_TEST
            return TestKey != null && TestKey.ContainsKey(field) ? TestKey[field] as string : null;
#else
            using (var key = Registry.CurrentUser.OpenSubKey(Key))
                return key == null ? null : key.GetValue(field) as string;
#endif
        }
        internal static string Location { get { return Read("InstallLocation"); } }
        internal static string InstalledVersion { get { return Read("DisplayVersion"); } }
        internal static bool Same(string a,string b) { return String.Equals(a,b,StringComparison.OrdinalIgnoreCase); }
        static string Quote(string path) { return "\"" + path + "\""; }

        static string Hash(string path)
        {
            using (var hash = SHA256.Create())
            using (var input = File.OpenRead(path))
                return Convert.ToBase64String(hash.ComputeHash(input));
        }

        static void Register(Dictionary<string,object> values)
        {
#if SETUP_TEST
            TestKey = values;
#else
            using (var key = Registry.CurrentUser.CreateSubKey(Key))
                foreach (var item in values) key.SetValue(item.Key,item.Value);
#endif
        }
        static void Unregister()
        {
#if SETUP_TEST
            TestKey = null;
#else
            Registry.CurrentUser.DeleteSubKey(Key,false);
#endif
        }

        static void RemoveStartup(string exe)
        {
            string command = Quote(exe)+" --tray";
#if SETUP_TEST
            if (Same(TestRun,command)) TestRun=null;
#else
            using (var key = Registry.CurrentUser.OpenSubKey(Run,true))
                if (key != null && Same(key.GetValue("FocusMode") as string,command))
                    key.DeleteValue("FocusMode",false);
#endif
        }

        internal static void CheckRunning()
        {
#if !SETUP_TEST
            Mutex running;
            if (Mutex.TryOpenExisting(@"Local\FocusMode.Desktop.69f541",out running))
            {
                running.Dispose();
                throw new IOException("Close Lock TF in first. If a session is running, finish it or use Emergency unlock, then quit from the tray.");
            }
#endif
        }

        static string Link(string target)
        {
            object shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
            try {
                dynamic link = ((dynamic)shell).CreateShortcut(Shortcut);
                try {
                    if (target != null) {
                        link.TargetPath = target;
                        link.WorkingDirectory = Path.GetDirectoryName(target);
                        link.Description = "Focus timer and app blocker";
                        link.IconLocation = target + ",0";
                        link.Save();
                    }
                    return link.TargetPath;
                }
                finally { Marshal.FinalReleaseComObject(link); }
            }
            finally { Marshal.FinalReleaseComObject(shell); }
        }

        internal static string Validate(string input)
        {
            string value = (input ?? "").Trim().Trim('"').Replace('/','\\');
            if (value.Length < 4 || value[1] != ':' || value[2] != '\\' || !Char.IsLetter(value[0]))
                throw new IOException("Choose a folder on a local drive, such as " + DefaultDir + ".");
            string dir = Path.GetFullPath(value).TrimEnd('\\');
            if (dir.Length < 4 || dir.Length > 220 || dir.Substring(2).Contains(":") || File.Exists(dir))
                throw new IOException("Choose a valid folder with a shorter path, below the root of the drive.");
            if (Directory.Exists(dir) && Directory.EnumerateFileSystemEntries(dir).Any())
                throw new IOException("Choose an empty folder or create a new one. Setup will not overwrite existing files.");
            return dir;
        }

        static void Extract(string name,string path)
        {
            using (var source = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            using (var output = new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                source.CopyTo(output);
        }

        static void DeleteEmpty(string dir)
        {
            if (Directory.Exists(dir) && (File.GetAttributes(dir) & FileAttributes.ReparsePoint)==0 &&
                !Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir,false);
        }

        internal static string Add(string input)
        {
            CheckRunning();
            if (Location != null) throw new IOException("This account already has an installation. Reopen Setup to manage it.");
            string dir = Validate(input);
            bool created = !Directory.Exists(dir);
            string exe = Path.Combine(dir,App), manager = Path.Combine(dir,Manager);
            bool linkCreated = false, registering = false;
            var owned = new List<string>();
            try {
                Directory.CreateDirectory(dir);
                foreach (var name in new[]{App,Manager}) {
                    var dest = Path.Combine(dir,name);
                    var temp = Path.Combine(dir,Guid.NewGuid().ToString("N")+".tmp");
                    try { Extract(name,temp); File.Move(temp,dest); owned.Add(dest); }
                    finally { if (File.Exists(temp)) File.Delete(temp); }
                }
                if (File.Exists(Shortcut)) throw new IOException("A Start menu shortcut named Lock TF in already exists. Rename it and try again.");
                Directory.CreateDirectory(Path.GetDirectoryName(Shortcut));
                Link(exe);
                linkCreated = true;
                var fields = new Dictionary<string,object>{
                    {"DisplayName",Name},{"DisplayVersion",Version},{"Publisher",Name},
                    {"InstallLocation",dir},{"DisplayIcon",Quote(exe)+",0"},
                    {"UninstallString",Quote(manager)},{"NoModify",1},{"NoRepair",1},
                    {"EstimatedSize",(int)(owned.Sum(f=>new FileInfo(f).Length)/1024)+1},
                    {"AppHash",Hash(exe)},{"ManagerHash",Hash(manager)},
                    {"CreatedFolder",created ? "yes":"no"}
                };
                registering = true;
                Register(fields);
                return dir;
            }
            catch {
                if (registering) { try { Unregister(); } catch (UnauthorizedAccessException) {} }
                if (linkCreated && File.Exists(Shortcut)) File.Delete(Shortcut);
                foreach (string path in owned) File.Delete(path);
                if (created) DeleteEmpty(dir);
                throw;
            }
        }

        internal static void Remove(string dir)
        {
            CheckRunning();
            if (String.IsNullOrEmpty(dir) || !Same(dir,Location) || !Same(dir,Path.GetFullPath(dir)) || dir.Length<4)
                throw new IOException("The registered installation has changed. Reopen Setup.");
            string exe=Path.Combine(dir,App), manager=Path.Combine(dir,Manager);
            bool created = Read("CreatedFolder")=="yes";
            foreach (var name in new[]{App,Manager}) {
                string file = Path.Combine(dir,name);
                if (!File.Exists(file)) continue;
                if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0 ||
                    Hash(file) != Read(name==App ? "AppHash":"ManagerHash"))
                    throw new IOException(name+" was replaced after installation. Move it out of the install folder before uninstalling.");
            }
            if (File.Exists(Shortcut) && Same(Link(null),exe)) File.Delete(Shortcut);
            RemoveStartup(exe);
            if (File.Exists(exe)) File.Delete(exe);
            if (File.Exists(manager)) File.Delete(manager);
            Unregister();
            // A shell or file browser may still have the empty directory open.
            if (created) {
                try { DeleteEmpty(dir); }
                catch (IOException) {}
                catch (UnauthorizedAccessException) {}
            }
        }
    }
}
