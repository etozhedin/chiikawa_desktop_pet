$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$artist = @'
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

public static class SleepZzzArt
{
    public static void Save(string path)
    {
        const int width = 72, height = 32, count = 24;
        using (var sheet = new Bitmap(width * count, height, PixelFormat.Format32bppArgb))
        using (var graphics = Graphics.FromImage(sheet))
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            for (int frame = 0; frame < count; frame++)
            for (int letter = 0; letter < 3; letter++)
            {
                float phase = (frame + letter * 8) % count / (float)count;
                float fade = Math.Min(1, Math.Min(phase * 10, (1 - phase) * 4.5f));
                int alpha = (int)Math.Round(fade * 255);
                if (alpha == 0) continue;
                float x = frame * width + 15 + phase * 35;
                float y = 23 - phase * 15;
                float size = 5.8f + phase * 8;
                var pathPoints = new[] {
                    new PointF(x, y - size / 2), new PointF(x + size * .8f, y - size / 2),
                    new PointF(x + .35f, y + size / 2), new PointF(x + size * .8f, y + size / 2)
                };
                using (var outline = new Pen(Color.FromArgb(alpha, 98, 73, 145), 2.9f))
                using (var light = new Pen(Color.FromArgb(alpha, 204, 184, 242), 1.35f))
                {
                    outline.StartCap = outline.EndCap = light.StartCap = light.EndCap = LineCap.Round;
                    outline.LineJoin = light.LineJoin = LineJoin.Round;
                    graphics.DrawLines(outline, pathPoints);
                    graphics.DrawLines(light, pathPoints);
                }
            }
            sheet.Save(path, ImageFormat.Png);
        }
    }
}
'@
Add-Type -TypeDefinition $artist -ReferencedAssemblies System.Drawing
[SleepZzzArt]::Save((Join-Path $PSScriptRoot '..\assets\effects\sleep-zzz.clip.png'))
