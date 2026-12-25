using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Windows.Forms;

namespace FocusMode
{
    internal static class Bootstrap
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr LoadLibrary(string path);
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
        [DllImport("kernel32.dll")] static extern void GetSystemInfo([Out] byte[] info);

        internal static byte[] Resource(string name)
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            using (var copy = new MemoryStream())
            {
                stream.CopyTo(copy);
                return copy.ToArray();
            }
        }

        // Keep the native loader separate from the writable browser profile.
        private static void Loader(string root)
        {
            byte[] info = new byte[64];
            GetSystemInfo(info);
            string platform = !Environment.Is64BitProcess ? "x86" :
                BitConverter.ToUInt16(info, 0) == 12 ? "arm64" : "x64";
            byte[] bytes = Resource(platform + ".dll");
            using (var hash = SHA256.Create())
            {
                var digest = Convert.ToBase64String(hash.ComputeHash(bytes));
                var dir = Path.Combine(root, "runtime", digest.Substring(0, 12).Replace('/','_').Replace('+','-'));
                Directory.CreateDirectory(dir);
                var path = Path.Combine(dir, "WebView2Loader.dll");
                if (!File.Exists(path)) File.WriteAllBytes(path, bytes);
                using (var f = File.OpenRead(path))
                {
                    if (digest != Convert.ToBase64String(hash.ComputeHash(f)) || LoadLibrary(path) == IntPtr.Zero)
                        throw new IOException("Could not load the Windows WebView2 loader.");
                }
            }
        }

        internal const string Reopen = @"Local\FocusMode.Reopen.69f541" +
#if TEST
            ".tests" +
#endif
            "";

        [STAThread]
        public static int Main(string[] options)
        {
            SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            AppDomain.CurrentDomain.AssemblyResolve += delegate(object sender, ResolveEventArgs args)
            {
                var name = new AssemblyName(args.Name).Name;
                if (name != "Microsoft.Web.WebView2.Core") return null;
                return Assembly.Load(Resource(name + ".dll"));
            };
            string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FocusMode");
            if (Array.IndexOf(options, "--portable") >= 0)
                root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "FocusModeData");
#if TEST
            root = Path.GetFullPath("bin/check/profile");
#endif
            try
            {
                bool first;
                using (var mutex = new System.Threading.Mutex(true, @"Local\FocusMode.Desktop.69f541" +
#if TEST
                    ".tests" +
#endif
                    "", out first))
                {
                    if (!first) {
                        using (var signal = System.Threading.EventWaitHandle.OpenExisting(Reopen)) signal.Set();
                        return 0;
                    }
                    Loader(root);
                    Run(root);
                }
                return Environment.ExitCode;
            }
            catch (Exception ex) { Fail(ex); return 1; }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static void Run(string root) { Application.Run(new Desktop(root)); }

        internal static void Fail(Exception ex)
        {
            Environment.ExitCode = 1;
#if TEST
            Console.Error.WriteLine(ex);
#else
            MessageBox.Show(ex.Message, "FocusMode", MessageBoxButtons.OK, MessageBoxIcon.Error);
#endif
        }
    }
}



