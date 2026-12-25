#if PIXEL_CHECK
using System;
using System.Drawing;
using System.IO;
using System.Linq;

namespace FocusMode
{
    // WebView can round an antialiased edge differently on separate draws.
    // Permit one color step, and only on at most 0.01 percent of the frame.
    internal static class PixelCheck
    {
        static int Compare(string source, string candidate)
        {
            if (File.ReadAllBytes(source).SequenceEqual(File.ReadAllBytes(candidate))) return 0;
            using (var a = new Bitmap(source))
            using (var b = new Bitmap(candidate))
            {
                if (a.Size != b.Size) return -1;
                int changed = 0;
                for (int y=0; y<a.Height; y++)
                    for (int x=0; x<a.Width; x++)
                    {
                        var c = a.GetPixel(x,y);
                        var d = b.GetPixel(x,y);
                        if (c == d) continue;
                        if (++changed > a.Width*a.Height/10000 || c.A != d.A ||
                            Math.Abs(c.R-d.R)>1 || Math.Abs(c.G-d.G)>1 || Math.Abs(c.B-d.B)>1)
                            return -1;
                    }
                return changed;
            }
        }

        public static int Main()
        {
            string[] sources = Directory.GetFiles("bin/check", "design-*.png");
            int rounded = 0;
            if (sources.Length != 36) { Console.Error.WriteLine("Missing reference captures"); return 1; }
            foreach (string source in sources)
            {
                int count = Compare(source,source.Replace("design-","app-"));
                if (count < 0) { Console.Error.WriteLine("Review screenshots for " + source); return 1; }
                if (count == 0) continue;
                rounded++;
                Console.WriteLine("{0} has {1} pixels with one-step rounding",source,count);
            }
            Console.WriteLine("PASS {0} screenshot pairs, {1} exact and {2} with rounding",
                sources.Length, sources.Length-rounded, rounded);
            return 0;
        }
    }
}
#endif
