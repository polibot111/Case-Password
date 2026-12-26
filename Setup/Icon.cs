using System;
using System.Collections.Generic;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

class DrawIcon {
 static void Main(string[] args){
  var sizes=new int[]{16,24,32,48,64,128,256};
  var images=new List<byte[]>();
  foreach(int s in sizes){
   using(var image=new Bitmap(s,s,PixelFormat.Format32bppArgb))
   using(var g=Graphics.FromImage(image))
   using(var path=new GraphicsPath())
   using(var green=new SolidBrush(Color.FromArgb(141,227,195)))
   using(var navy=new SolidBrush(Color.FromArgb(17,47,50)))
   using(var p=new Pen(navy,5.8f))
   using(var ms=new MemoryStream()){
    g.SmoothingMode=SmoothingMode.AntiAlias;
    g.ScaleTransform(s/100f,s/100f);
    path.AddArc(2,2,48,48,180,90);path.AddArc(50,2,48,48,270,90);
    path.AddArc(50,50,48,48,0,90);path.AddArc(2,50,48,48,90,90);
    path.CloseFigure();g.FillPath(green,path);
    p.StartCap=p.EndCap=LineCap.Round;
    g.DrawEllipse(p,19,19,62,62);
    g.DrawLine(p,50,50,68,32);
    g.DrawLine(p,50,19,50,26);g.DrawLine(p,50,74,50,81);
    g.DrawLine(p,19,50,26,50);g.DrawLine(p,74,50,81,50);
    g.FillEllipse(navy,41,41,18,18);
    image.Save(ms,ImageFormat.Png);images.Add(ms.ToArray());
   }
  }
  using(var writer=new BinaryWriter(File.Create(args[0]))){
   writer.Write((ushort)0);writer.Write((ushort)1);writer.Write((ushort)sizes.Length);
   int offset=6+sizes.Length*16;
   for(int i=0;i<sizes.Length;i++){
    writer.Write((byte)sizes[i]);writer.Write((byte)sizes[i]);writer.Write((ushort)0);
    writer.Write((ushort)1);writer.Write((ushort)32);writer.Write(images[i].Length);
    writer.Write(offset);offset+=images[i].Length;
   }
   foreach(var bytes in images)writer.Write(bytes);
  }
 }
}
