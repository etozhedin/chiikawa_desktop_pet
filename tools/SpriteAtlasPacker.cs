using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
public static class PetAtlasPacker {
    public static Rectangle Bounds(Bitmap bitmap, Rectangle cell) {
        int left=cell.Right, right=cell.Left-1, top=cell.Bottom, bottom=cell.Top-1;
        var data=bitmap.LockBits(new Rectangle(0,0,bitmap.Width,bitmap.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        try {
            var bytes=new byte[data.Stride*bitmap.Height]; Marshal.Copy(data.Scan0,bytes,0,bytes.Length);
            for(int y=cell.Top;y<cell.Bottom;y++) for(int x=cell.Left;x<cell.Right;x++) {
                if(bytes[y*data.Stride+x*4+3]<12) continue;
                left=Math.Min(left,x); right=Math.Max(right,x); top=Math.Min(top,y); bottom=Math.Max(bottom,y);
            }
        } finally { bitmap.UnlockBits(data); }
        if(right<left) throw new Exception("Empty source frame");
        return Rectangle.FromLTRB(left,top,right+1,bottom+1);
    }
    public static void PackClimbCycle(Bitmap output, string filename) {
        using (var source = new Bitmap(filename))
        using (var graphics = Graphics.FromImage(output))
        using (var attributes = new ImageAttributes()) {
            var headCenters = new[] { 229, 225, 844, 800 };
            var packedHeadCenters = new[] { 42, 42, 40, 42 };
            var poses = new Rectangle[4];
            var maximumHeight = 0;
            for (int i = 0; i < poses.Length; i++) {
                int column = i % 2, row = i / 2;
                poses[i] = Bounds(source, Rectangle.FromLTRB(column * source.Width / 2, row * source.Height / 2,
                    (column + 1) * source.Width / 2, (row + 1) * source.Height / 2));
                maximumHeight = Math.Max(maximumHeight, poses[i].Height);
            }
            var scale = 110f / maximumHeight;
            graphics.CompositingMode = CompositingMode.SourceCopy;
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            attributes.SetWrapMode(WrapMode.TileFlipXY);
            for (int i = 0; i < poses.Length; i++) {
                var pose = poses[i];
                var width = (int)Math.Round(pose.Width * scale);
                var height = (int)Math.Round(pose.Height * scale);
                var y = packedHeadCenters[i] - (int)Math.Round((headCenters[i] - pose.Top) * scale);
                y = Math.Max(3, Math.Min(y, 121 - height));
                // The rightmost visible paw is the grip. Normalize its edge to x=94 in every cell.
                var destination = new Rectangle(i * 128 + 94 - width, y, width, height);
                graphics.DrawImage(source, destination, pose.X, pose.Y, pose.Width, pose.Height, GraphicsUnit.Pixel, attributes);
            }
        }
    }
    public static string Pack(Bitmap output,string filename,int columns,int rows,int row,int[] frames) {
        return Pack(output, filename, columns, rows, row, frames, 78);
    }

    public static string Pack(Bitmap output,string filename,int columns,int rows,int row,int[] frames,int widthLimit) {
        return Pack(output, filename, columns, rows, row, frames, widthLimit, false);
    }

    public static string Pack(Bitmap output,string filename,int columns,int rows,int row,int[] frames,int widthLimit,bool alignWallImpact) {
        return Pack(output, filename, columns, rows, row, frames, widthLimit, alignWallImpact, null);
    }

    public static string Pack(Bitmap output,string filename,int columns,int rows,int row,int[] frames,int widthLimit,bool alignWallImpact,int[] columnEdges) {
        return Pack(output, filename, columns, rows, row, frames, widthLimit, alignWallImpact, columnEdges, false);
    }

    public static string Pack(Bitmap output,string filename,int columns,int rows,int row,int[] frames,int widthLimit,bool alignWallImpact,int[] columnEdges,bool alignClimbFoot) {
        using(var source=new Bitmap(filename)) using(var graphics=Graphics.FromImage(output)) {
            var bounds=new Rectangle[columns*rows]; int maxWidth=0,maxHeight=0;
            for(int i=0;i<bounds.Length;i++) {
                var column = i % columns;
                var left = columnEdges == null ? column * source.Width / columns : columnEdges[column];
                var right = columnEdges == null ? (column + 1) * source.Width / columns : columnEdges[column + 1];
                var cell=Rectangle.FromLTRB(left,i/columns*source.Height/rows,right,(i/columns+1)*source.Height/rows);
                bounds[i]=Bounds(source,cell); maxWidth=Math.Max(maxWidth,bounds[i].Width); maxHeight=Math.Max(maxHeight,bounds[i].Height);
            }
            float scale=Math.Min((float)widthLimit/maxWidth,110f/maxHeight);
            graphics.CompositingMode=CompositingMode.SourceCopy;
            graphics.InterpolationMode=InterpolationMode.HighQualityBicubic;
            graphics.PixelOffsetMode=PixelOffsetMode.HighQuality;
            using(var attributes=new ImageAttributes()) {
                attributes.SetWrapMode(WrapMode.TileFlipXY);
                for(int i=0;i<frames.Length;i++) {
                    var bound=bounds[frames[i]];
                    int width=(int)Math.Round(bound.Width*scale),height=(int)Math.Round(bound.Height*scale);
                    var x = 64 - width / 2;
                    // The body reaches x=93.44 in a 128px right-facing cell; the rebound creates room for later poses.
                    if (alignWallImpact) x = i < 2 ? 94 - width : Math.Min(x, 98 - width);
                    if (alignClimbFoot) {
                        // The bottom of each pose isolates its lowest foot from the raised leg and paw.
                        var footHeight = Math.Max(1, (int)Math.Round(bound.Height * .085));
                        var foot = Bounds(source, new Rectangle(bound.Left, bound.Bottom - footHeight, bound.Width, footHeight));
                        x = 94 - (int)Math.Round((foot.Right - bound.Left) * scale);
                    }
                    var destination=new Rectangle(i*128+x,row*128+120-height,width,height);
                    graphics.DrawImage(source,destination,bound.X,bound.Y,bound.Width,bound.Height,GraphicsUnit.Pixel,attributes);
                }
            }
            return System.IO.Path.GetFileName(filename)+": "+source.Width+"x"+source.Height+", "+bounds.Length+" source frames, scale "+scale.ToString("0.0000",System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
