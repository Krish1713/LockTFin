using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace LockSetup
{
    internal sealed class Setup : Form
    {
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
        static readonly Color Ink = Color.FromArgb(20,20,19), Teal = Color.FromArgb(19,93,110);
        readonly Label headline, summary, caption, detail;
        readonly Button primary, cancel, browse;
        readonly TextBox path;
        readonly string installed;
        string launch;
        bool finished;

        Label Copy(string text,int x,int y,int width,int height,Font font,Color color)
        {
            var label = new Label { Text=text, Bounds=new Rectangle(x,y,width,height), Font=font, ForeColor=color,
                UseMnemonic=false, BackColor=Color.Transparent, TextAlign=ContentAlignment.MiddleLeft };
            Controls.Add(label);
            return label;
        }
        Button ActionButton(string label,int x,int y,int width,int height,bool main,EventHandler handler)
        {
            var button = new Button { Text=label,Bounds=new Rectangle(x,y,width,height), FlatStyle=FlatStyle.Flat,
                BackColor=main?Teal:Color.FromArgb(232,230,220), ForeColor=main?Color.White:Ink, Cursor=Cursors.Hand };
            button.FlatAppearance.BorderSize=0;
            button.Click+=handler;
            Controls.Add(button);
            return button;
        }
        internal Setup()
        {
            installed = Install.Location;
            bool remove = installed!=null;
            SuspendLayout();
            Text = "Lock TF in Setup";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            FormBorderStyle=FormBorderStyle.FixedDialog;
            StartPosition=FormStartPosition.CenterScreen;
            MaximizeBox=false;
            MinimizeBox=false;
            BackColor=Color.FromArgb(250,249,245);
            ForeColor=Ink;
            Font=new Font("Segoe UI",10);
            AutoScaleDimensions=new SizeF(96,96);
            AutoScaleMode=AutoScaleMode.Dpi;
            ClientSize=new Size(560,398);
            Controls.Add(new PictureBox { Bounds=new Rectangle(32,23,34,34), Image=Icon.ToBitmap(), SizeMode=PictureBoxSizeMode.Zoom });
            Copy(Install.Name,76,20,220,38,new Font("Georgia",15,FontStyle.Bold),Ink);
            var ver = Copy("WINDOWS    /    "+(remove?Install.InstalledVersion:Install.Version),300,23,226,34,new Font("Segoe UI",9,FontStyle.Bold),Teal);
            ver.TextAlign=ContentAlignment.MiddleRight;
            Controls.Add(new Panel{Bounds=new Rectangle(0,77,560,1), BackColor=Color.FromArgb(224,221,209)});
            headline=Copy(remove?"Manage your installation":"Install Lock TF in",30,95,500,44,new Font("Georgia",20),Ink);
            summary=Copy(remove?"Lock TF in is installed for this Windows account.":"Choose a folder for this Windows account. Setup adds a Start menu shortcut.",32,142,492,47,Font,Color.FromArgb(61,61,58));
            caption=Copy(remove?"Installed in":"Installation folder",32,198,495,25,new Font("Segoe UI",10,FontStyle.Bold),Ink);
            path=new TextBox {Text=installed??Install.DefaultDir, ReadOnly=remove,Bounds=new Rectangle(34,231,remove?490:386,30),AccessibleName=caption.Text,TabIndex=0};
            Controls.Add(path);
            browse=ActionButton("Browse...",430,226,96,34,false,Choose);
            browse.Visible=!remove;
            browse.TabIndex=1;
            detail=Copy(remove?"Your settings, focus history and recovery information will stay on this PC.":"Choose a new or empty folder. Requires .NET Framework 4.8 and Microsoft Edge WebView2.",32,266,494,46,Font,Color.FromArgb(94,93,89));
            Controls.Add(new Panel {Bounds=new Rectangle(0,321,560,1),BackColor=Color.FromArgb(224,221,209)});
            cancel=ActionButton("Cancel",262,339,106,40,false,delegate{Close();});
            cancel.TabIndex=3;
            primary=ActionButton(remove?"Uninstall":"Install",380,339,146,40,true,Run);
            primary.TabIndex=2;
            CancelButton=cancel;
            AcceptButton=remove?cancel:primary;
            ResumeLayout(true);
            Shown+=delegate { path.SelectionStart=path.TextLength; path.ScrollToCaret(); };
            if (remove) ActiveControl=cancel;
        }

        void Choose(object sender,EventArgs e)
        {
            using (var picker = new FolderBrowserDialog {Description="Choose an installation folder. A Lock TF in subfolder will be suggested for a nonempty folder.",ShowNewFolderButton=true})
            {
                if (picker.ShowDialog(this)!=DialogResult.OK) return;
                string selected=picker.SelectedPath;
                try {
                    if (Directory.GetFileSystemEntries(selected).Length!=0)
                        selected=Path.Combine(selected,Install.Name);
                } catch (Exception ex) { Error(ex); return; }
                path.Text=selected;
                path.SelectionStart=path.TextLength;
                path.ScrollToCaret();
            }
        }
        void Error(Exception ex) { MessageBox.Show(this,ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning); }
        void Run(object sender,EventArgs args)
        {
            if (finished) {
                if (launch!=null) {
                    try { Process.Start(new ProcessStartInfo(launch){WorkingDirectory=Path.GetDirectoryName(launch),UseShellExecute=false}); }
                    catch (Exception ex) { Error(ex); return; }
                }
                Close();
                return;
            }
            if (installed!=null && MessageBox.Show(this,"Remove Lock TF in and its Start menu shortcut? Your local settings and history will be kept.",
                "Uninstall Lock TF in",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
            try {
                UseWaitCursor=true;
                if (installed!=null) Install.Remove(installed);
                else launch=Path.Combine(Install.Add(path.Text),Install.App);
            } catch (Exception ex) { Error(ex); return; }
            finally { UseWaitCursor=false; }
            finished=true;
            headline.Text=launch==null?"Uninstalled":"Ready to focus";
            summary.Text=launch==null?"Lock TF in has been removed from this account.":"Open Lock TF in now or find it in the Windows Start menu.";
            detail.Text=launch==null?"Your local settings and history were kept.":"To uninstall, run this setup again or use Windows Settings > Apps.";
            caption.Text=launch==null?"Data kept in":"Installed in";
            path.Text=launch==null?Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FocusMode"):Path.GetDirectoryName(launch);
            path.ReadOnly=true;
            path.Width=detail.Width;
            browse.Visible=false;
            cancel.Text="Close";
            cancel.Visible=launch!=null;
            primary.Text=launch==null?"Done":"Open app";
            AcceptButton=primary;
            primary.Focus();
        }

        [STAThread]
        static int Main()
        {
            SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try {
#if SETUP_TEST
                return SetupTests.Run();
#else
#if MAINTENANCE
                var dir=Install.Location;
                if (dir==null) return 0;
                // Windows holds the running executable open. Start the removal UI from
                // a temporary copy so Windows Settings can remove the installed copy.
                if (Install.Same(Application.ExecutablePath,Path.Combine(dir,Install.Manager))) {
                    string copy=Path.Combine(Path.GetTempPath(),"LockTFIn-Remove-"+Guid.NewGuid().ToString("N")+".exe");
                    File.Copy(Application.ExecutablePath,copy,false);
                    Process.Start(new ProcessStartInfo(copy){UseShellExecute=false,WorkingDirectory=Path.GetTempPath()});
                    return 0;
                }
#endif
                bool first;
                using (var mutex=new Mutex(true,@"Local\LockTFIn.Setup.69f541",out first)) {
                    if (!first) throw new IOException("Setup is already open. Finish the other setup window first.");
                    Application.Run(new Setup());
                }
                return 0;
#endif
            } catch(Exception ex) {
#if SETUP_TEST
                Console.Error.WriteLine(ex);
#else
                MessageBox.Show(ex.Message,"Lock TF in Setup",MessageBoxButtons.OK,MessageBoxIcon.Error);
#endif
                return 1;
            }
        }
    }
}
