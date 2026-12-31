// Build-time icon generator. The generated icon is embedded in the executable.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

class Artwork
{
    static byte[] Render(int size)
    {
        using (var bmp = new Bitmap(size, size))
        using (var g = Graphics.FromImage(bmp))
        using (var path = new GraphicsPath())
        using (var sky = new LinearGradientBrush(new Rectangle(0,0,64,64),
            Color.FromArgb(25,174,156), Color.FromArgb(1,93,90), 70))
        using (var sun = new SolidBrush(Color.FromArgb(255,222,142)))
        using (var hill = new SolidBrush(Color.FromArgb(140,231,206)))
        using (var data = new MemoryStream())
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.ScaleTransform(size/64f,size/64f);
            path.AddArc(2,2,28,28,180,90);
            path.AddArc(34,2,28,28,270,90);
            path.AddArc(34,34,28,28,0,90);
            path.AddArc(2,34,28,28,90,90);
            path.CloseFigure();
            g.FillPath(sky,path);
            g.FillEllipse(sun,35,11,16,16);
            g.FillPolygon(hill,new Point[]{new Point(15,49),new Point(42,30),new Point(56,46),new Point(53,49)});
            g.FillPolygon(Brushes.White,new Point[]{new Point(8,46),new Point(26,22),new Point(47,49),new Point(11,49)});
            bmp.Save(data,ImageFormat.Png);
            return data.ToArray();
        }
    }

    static void Main()
    {
        int[] sizes = {16,20,24,32,40,48,64,128,256};
        using (var w = new BinaryWriter(File.Create("obj/App.ico")))
        {
            w.Write((short)0);
            w.Write((short)1);
            w.Write((short)sizes.Length);
            var icons = Array.ConvertAll(sizes, Render);
            int offset = 6+16*sizes.Length;
            for(int i=0;i<sizes.Length;i++)
            {
                w.Write((byte)sizes[i]); w.Write((byte)sizes[i]); w.Write((short)0);
                w.Write((short)1); w.Write((short)32);
                w.Write(icons[i].Length); w.Write(offset);
                offset += icons[i].Length;
            }
            foreach(var icon in icons) w.Write(icon);
        }
    }
}
