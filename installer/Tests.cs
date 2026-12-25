#if SETUP_TEST
using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace LockSetup
{
    static class SetupTests
    {
        static void Check(bool result, string name) {
            if (!result) throw new Exception(name);
            Console.WriteLine("PASS "+name);
        }
        static void Refuses(Action action, string name) {
            try { action(); } catch(IOException) { Check(true,name); return; }
            throw new Exception(name);
        }
        static void Show(string name) {
            using (var form = new Setup()) {
                form.Show();
                Application.DoEvents();
                Check(form.Controls.OfType<Button>().Any(b=>b.Text==name && b.Visible),"shows "+name);
                using (var shot = new Bitmap(form.Width,form.Height)) {
                    form.DrawToBitmap(shot,new Rectangle(0,0,shot.Width,shot.Height));
                    shot.Save("bin/setup/"+name+".png");
                }
            }
        }
        internal static int Run() {
            string root=Path.GetFullPath("bin/setup/test-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            Install.Shortcut=Path.Combine(root,"Lock TF in.lnk");
            string dir=Path.Combine(root,"Folder with spaces – café");
            string exe=Path.Combine(dir,Install.App);
            string unrelated=Path.Combine(dir,"notes.txt");
            string occupied=Path.Combine(root,"occupied");
            File.WriteAllText(occupied,"keep");
            Show("Install");
            var release=System.Reflection.Assembly.Load(File.ReadAllBytes("bin/setup/LockTFIn-Setup.exe"));
            foreach (var file in new[]{Install.App,Install.Manager}) {
                using (var stream=release.GetManifestResourceStream(file))
                using (var bytes=new MemoryStream()) {
                    stream.CopyTo(bytes);
                    Check(bytes.ToArray().SequenceEqual(File.ReadAllBytes((file==Install.App?"bin/":"bin/setup/")+file)),
                        "release setup embeds exact "+file);
                }
            }
            Refuses(()=>Install.Add(root),"nonempty folder protected");
            Refuses(()=>Install.Add(@"C:\"),"drive root protected");
            Refuses(()=>Install.Add("relative"),"relative folder refused");
            File.WriteAllText(Install.Shortcut,"unrelated shortcut");
            Refuses(()=>Install.Add(dir),"shortcut collision triggers rollback");
            Check(!Directory.Exists(dir) && File.ReadAllText(Install.Shortcut)=="unrelated shortcut","rollback preserves existing files");
            File.Delete(Install.Shortcut);
            Install.Add(dir);
            Check(File.ReadAllBytes(exe).SequenceEqual(File.ReadAllBytes("bin/FocusMode.exe")),"embedded app matches build");
            Check(File.Exists(Install.Shortcut) && File.Exists(Path.Combine(dir,Install.Manager)),"shortcut and maintenance program");
            Check(Install.Location==dir && (string)Install.TestKey["UninstallString"]=="\""+Path.Combine(dir,Install.Manager)+"\"","registered path and quoted uninstall command");
            Show("Uninstall");
            Refuses(()=>Install.Add(Path.Combine(root,"other")),"second install refused");
            File.WriteAllText(unrelated,"mine");
            File.AppendAllText(exe,"modified");
            Refuses(()=>Install.Remove(dir),"replaced executable protected");
            File.Copy("bin/FocusMode.exe",exe,true);
            Install.TestRun="\""+exe+"\" --tray";
            Install.Remove(dir);
            Check(!File.Exists(exe) && !File.Exists(Install.Shortcut) && Install.TestRun==null && Install.Location==null,"unregister and remove");
            Check(File.ReadAllText(unrelated)=="mine" && File.ReadAllText(occupied)=="keep","unrelated files preserved");
            File.Delete(unrelated);
            Directory.Delete(dir);
            Install.Add(dir);
            Install.TestRun="other installation";
            File.Delete(exe);
            Install.Remove(dir);
            Check(!Directory.Exists(dir) && Install.TestRun=="other installation","remove partial installation and preserve other startup entries");
            Directory.CreateDirectory(dir);
            Install.Add(dir);
            Install.Remove(dir);
            Check(Directory.Exists(dir),"pre-existing empty folder kept");
            Directory.Delete(dir);
            File.Delete(occupied);
            Directory.Delete(root);
            return 0;
        }
    }
}
#endif
