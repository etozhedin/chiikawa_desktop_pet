$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$artist = @'
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

public static class DizzyStarsArt
{
    public static void Save(string path)
    {
        const int width = 72, height = 32, count = 16;
        using (var sheet = new Bitmap(width * count, height, PixelFormat.Format32bppArgb))
        using (var graphics = Graphics.FromImage(sheet))
        using (var trail = new Pen(Color.FromArgb(157, 160, 107, 146), 1.3f))
        using (var outline = new Pen(Color.FromArgb(145, 87, 66), 1.35f))
        using (var gold = new SolidBrush(Color.FromArgb(255, 213, 102)))
        using (var light = new SolidBrush(Color.FromArgb(255, 236, 161)))
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            trail.StartCap = trail.EndCap = LineCap.Round;
            outline.LineJoin = LineJoin.Round;
            var points = new PointF[10];
            for (int frame = 0; frame < count; frame++)
            {
                float offset = frame * width;
                double orbit = 2 * Math.PI * frame / count;
                graphics.DrawArc(trail, offset + 12, 9, 48, 13, 15, 142);
                graphics.DrawArc(trail, offset + 12, 9, 48, 13, 190, 145);
                for (int i = 0; i < 3; i++)
                {
                    double angle = orbit + i * 2 * Math.PI / 3;
                    var depth = (float)Math.Sin(angle);
                    float x = offset + 36 + 24 * (float)Math.Cos(angle);
                    float y = 15.5f + 6.5f * depth;
                    float radius = (i == 0 ? 7.6f : 6.1f) + 1.35f * depth;
                    for (int j = 0; j < points.Length; j++)
                    {
                        double direction = -Math.PI / 2 + j * Math.PI / 5 + .24 * Math.Cos(angle);
                        float length = j % 2 == 0 ? radius : .49f * radius;
                        points[j] = new PointF(x + length * (float)Math.Cos(direction), y + length * (float)Math.Sin(direction));
                    }
                    graphics.FillPolygon(depth > 0 ? gold : light, points);
                    graphics.DrawPolygon(outline, points);
                }
            }
            sheet.Save(path, ImageFormat.Png);
        }
    }
}
'@
Add-Type -TypeDefinition $artist -ReferencedAssemblies System.Drawing
[DizzyStarsArt]::Save((Join-Path $PSScriptRoot '..\assets\effects\dizzy-stars.clip.png'))
