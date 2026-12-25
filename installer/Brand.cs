using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

// Package the same transparent artwork used by the desktop page and the site.
class Brand
{
    static byte[] Frame(int size)
    {
        using (var b = new Bitmap(size,size))
        using (var g = Graphics.FromImage(b))
        using (var source = new Bitmap("LockTFIn.png"))
        using (var stream = new MemoryStream())
        using (var attributes = new ImageAttributes())
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.CompositingMode = CompositingMode.SourceCopy;
            attributes.SetWrapMode(WrapMode.TileFlipXY);
            g.DrawImage(source, new Rectangle(0,0,size,size),0,0,source.Width,source.Height,
                GraphicsUnit.Pixel,attributes);
            b.Save(stream,ImageFormat.Png);
            return stream.ToArray();
        }
    }
    static void Main()
    {
        var sizes = new[] {16,20,24,32,40,48,64,96,128,256};
        var images = Array.ConvertAll(sizes,Frame);
        using (var output = new BinaryWriter(File.Create("bin/LockTFIn.ico"))) {
            output.Write((short)0);
            output.Write((short)1);
            output.Write((short)sizes.Length);
            int offset = 6+16*sizes.Length;
            for (int i=0;i<sizes.Length;i++) {
                output.Write((byte)sizes[i]); output.Write((byte)sizes[i]);
                output.Write((short)0);
                output.Write((short)1); output.Write((short)32);
                output.Write(images[i].Length); output.Write(offset);
                offset += images[i].Length;
            }
            foreach (var image in images) output.Write(image);
        }
    }
}
