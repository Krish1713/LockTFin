#if FIXTURE
using System;
using System.Drawing;
using System.Windows.Forms;
class WindowFixture : Form
{
    protected override bool ShowWithoutActivation { get { return true; } }
    [STAThread] static int Main()
    {
        var w = new WindowFixture { Text = "Window fixture", ShowInTaskbar = true,
            StartPosition = FormStartPosition.Manual, Location = new Point(-20000,-20000) };
        var timeout = new Timer { Interval = 18000 };
        timeout.Tick += delegate { Environment.Exit(2); };
        timeout.Start();
        Application.Run(w);
        return 0;
    }
}
#endif

