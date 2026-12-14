using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Drawing.Imaging;
class MakeIcon {
    static void Main() {
        int[] sizes={16,24,32,48,64,128,256};
        using (var file=new BinaryWriter(File.Create("Lotus.ico"))) {
            file.Write((short)0); file.Write((short)1); file.Write((short)sizes.Length);
            int offset=6+sizes.Length*16;
            foreach (int size in sizes) {
                using (var image=new Bitmap(size,size))
                using (var gr=Graphics.FromImage(image))
                using (var path=new GraphicsPath())
                using (var gradient=new LinearGradientBrush(new Rectangle(0,0,64,64),Color.FromArgb(45,212,181),Color.FromArgb(1,123,123),65f))
                using (var stream=new MemoryStream()) {
                    gr.SmoothingMode=SmoothingMode.AntiAlias;
                    gr.ScaleTransform(size/64f,size/64f);
                    path.AddArc(1,1,26,26,180,90); path.AddArc(37,1,26,26,270,90);
                    path.AddArc(37,37,26,26,0,90); path.AddArc(1,37,26,26,90,90);
                    path.CloseFigure(); gr.FillPath(gradient,path);
                    gr.FillPolygon(Brushes.White,new Point[]{new Point(12,22),new Point(32,12),new Point(52,22),new Point(32,32)});
                    for (int y=29;y<=39;y+=10)
                        gr.FillPolygon(Brushes.White,new Point[]{new Point(12,y),new Point(32,y+10),new Point(52,y),new Point(52,y+6),new Point(32,y+16),new Point(12,y+6)});
                    image.Save(stream,ImageFormat.Png);
                    file.Write((byte)size); file.Write((byte)size); file.Write((short)0);
                    file.Write((short)1); file.Write((short)32);
                    file.Write((int)stream.Length); file.Write(offset);
                    long pos=file.BaseStream.Position;
                    file.BaseStream.Position=offset; file.Write(stream.ToArray()); offset+=(int)stream.Length;
                    file.BaseStream.Position=pos;
                }
            }
        }
    }
}
