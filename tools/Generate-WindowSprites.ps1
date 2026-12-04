# Run with Windows PowerShell. Draws temporary, deterministic poses on transparent 128px cells.
# Existing sheets are preserved unless -Force is passed.
param([string]$AssetRoot = (Join-Path $PSScriptRoot '..\assets'), [switch]$Force)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

public static class WindowSpriteArt
{
    private static readonly Color Ink = Color.FromArgb(66, 46, 39);
    private static readonly Color Pink = Color.FromArgb(246, 168, 166);
    private static readonly Color Rabbit = Color.FromArgb(255, 232, 185);
    private static readonly Color Squirrel = Color.FromArgb(255, 252, 245);
    private static readonly Color Blue = Color.FromArgb(175, 200, 222);

    public static void Write(string output, bool rabbit, string action, int count)
    {
        using (var sheet = new Bitmap(128 * count, 128, PixelFormat.Format32bppArgb))
        using (var atlas = Graphics.FromImage(sheet))
        {
            atlas.InterpolationMode = InterpolationMode.HighQualityBicubic;
            atlas.PixelOffsetMode = PixelOffsetMode.HighQuality;
            for (int frame = 0; frame < count; frame++)
            {
                using (var large = new Bitmap(384, 384, PixelFormat.Format32bppArgb))
                using (var g = Graphics.FromImage(large))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.ScaleTransform(3, 3);
                    DrawPose(g, rabbit, action, frame, count);
                    atlas.DrawImage(large, new Rectangle(frame * 128, 0, 128, 128),
                        0, 0, 384, 384, GraphicsUnit.Pixel);
                }
            }
            sheet.Save(output, ImageFormat.Png);
        }
    }

    private static void DrawPose(Graphics g, bool rabbit, string action, int frame, int count)
    {
        bool grabbed = action == "grabbed", climb = action == "climb", hang = action == "hang";
        bool pull = action == "pullup", drop = action == "dropdown", release = action == "release";
        float phase = (float)(2 * Math.PI * frame / count);
        float wave = (float)Math.Sin(phase);
        float opposite = (float)Math.Cos(phase);
        float progress = (float)frame / (count - 1);
        float tilt = grabbed ? wave * (rabbit ? 7 : 5) : pull ? -8 + 8 * progress : drop ? -5 + progress * 8 : 0;
        float bob = grabbed ? opposite * 2 : climb ? opposite : release ? -3 * wave : 0;
        float cy = (rabbit ? 78 : 80) + bob;
        float ears = grabbed ? (rabbit ? 18 : 10) * wave : drop ? -13 + 12 * progress : climb ? -6 + 4 * wave : hang ? -6 : 0;
        Color coat = rabbit ? Rabbit : Squirrel;
        var body = g.Save();
        g.TranslateTransform(64, 88);
        g.RotateTransform(tilt);
        g.TranslateTransform(-64, -88);

        if (rabbit) Oval(g, Squirrel, 30, 97, 19, 19);
        else
        {
            float swing = grabbed ? 16 * opposite : climb ? 7 * wave : 2 * opposite;
            var tail = g.Save();
            g.TranslateTransform(91, 105);
            g.RotateTransform(swing);
            g.TranslateTransform(-91, -105);
            PathShape(g, Blue, new PointF(83, 104), new PointF(72, 95), new PointF(84, 83),
                new PointF(98, 81), new PointF(112, 74), new PointF(123, 99), new PointF(112, 109),
                new PointF(103, 118), new PointF(89, 119), new PointF(83, 104));
            Oval(g, Color.FromArgb(214, 229, 242), 96, 85, 12, 8, false);
            g.Restore(tail);
        }

        float stride = grabbed ? 10 * wave : climb ? 6 * wave : drop ? 7 * (1 - progress) : 0;
        float leftFoot = grabbed ? 12 * (1 + opposite) / 2 : climb ? 10 * (1 + wave) / 2 : drop ? 5 * progress : 0;
        float rightFoot = grabbed ? 12 * (1 - opposite) / 2 : climb ? 10 * (1 - wave) / 2 : pull ? 7 * (1 - progress) : 0;
        Oval(g, coat, 44 - stride * .5f, 104 - leftFoot, 17, 14);
        Oval(g, coat, 67 + stride * .5f, 104 - rightFoot, 17, 14);
        Oval(g, coat, 41, 80 + bob, 46, 32);

        if (rabbit)
        {
            Ear(g, coat, 54, cy - 18, 53, -9 + ears);
            Ear(g, coat, 72, cy - 19, 57, 6 - ears * .9f);
        }
        else
        {
            Ear(g, coat, 43, cy - 18, 28, -35 + ears);
            Ear(g, coat, 84, cy - 18, 28, 34 - ears);
        }

        Oval(g, coat, rabbit ? 35 : 31, cy - 34, rabbit ? 60 : 67, 60);
        float armSwing = grabbed ? wave * (rabbit ? 11 : 8) : climb ? wave * 8 : 0;
        float leftX = 32 - (grabbed ? Math.Abs(opposite) * 6 : 0);
        float leftY = hang ? 60 : climb ? 71 + armSwing : pull ? 59 + progress * 24 :
            drop ? 73 + progress * 13 : grabbed ? 86 + armSwing : 84 + wave * 4;
        float rightX = hang || climb ? 86 : pull ? 85 - progress * 10 : 84 + (grabbed ? Math.Abs(wave) * 8 : 0);
        float rightY = hang ? 53 : climb ? 54 - armSwing : pull ? 55 + progress * 23 :
            drop ? 77 + progress * 10 : grabbed ? 84 - armSwing : 83 - wave * 6;
        RotatedOval(g, coat, leftX + (hang ? 10 : 0), leftY, 18, 12, grabbed ? 16 + wave * 32 : -24);
        RotatedOval(g, coat, rightX, rightY, 19, 12, grabbed ? -22 - wave * 32 : -30);
        Face(g, rabbit, grabbed, release, drop, frame, cy);
        g.Restore(body);
    }

    private static void Ear(Graphics g, Color coat, float x, float y, float size, float angle)
    {
        var old = g.Save();
        g.TranslateTransform(x, y);
        g.RotateTransform(angle);
        float width = size > 40 ? 15 : 20;
        Oval(g, coat, -width / 2, -size + 9, width, size);
        Oval(g, Pink, -width / 4, -size + 15, width / 2, size - 14, false);
        g.Restore(old);
    }

    private static void Face(Graphics g, bool rabbit, bool grabbed, bool release, bool drop, int frame, float cy)
    {
        float eyeY = cy - 12;
        Oval(g, Pink, 39, eyeY + 11, 13, 7, false);
        Oval(g, Pink, 79, eyeY + 11, 13, 7, false);
        bool squint = release && frame == 0;
        if (squint)
        {
            Line(g, 49, eyeY + 4, 53, eyeY + 7, 57, eyeY + 4);
            Line(g, 74, eyeY + 4, 78, eyeY + 7, 82, eyeY + 4);
        }
        else
        {
            float eyeWidth = rabbit ? 7 : 9;
            Oval(g, Ink, 49, eyeY, eyeWidth, 9, false);
            Oval(g, Ink, 74, eyeY, eyeWidth, 9, false);
            Oval(g, Color.White, 51, eyeY + 1, 2, 3, false);
            Oval(g, Color.White, 76, eyeY + 1, 2, 3, false);
        }
        if (grabbed)
        {
            Line(g, 45, eyeY - 7, 55, eyeY - 3);
            Line(g, 75, eyeY - 3, 85, eyeY - 7);
        }
        else
        {
            Line(g, 46, eyeY - 6, 50, eyeY - 8, 55, eyeY - 8);
            Line(g, 75, eyeY - 8, 80, eyeY - 8, 85, eyeY - 6);
        }
        if ((grabbed && rabbit && frame % 3 != 1) || (drop && frame < 2))
        {
            Oval(g, Ink, 61, eyeY + 12, 10, 11, false);
            Oval(g, Pink, 63, eyeY + 18, 6, 3, false);
        }
        else if (grabbed) Line(g, 60, eyeY + 18, 64, eyeY + 14, 69, eyeY + 14, 73, eyeY + 18);
        else Line(g, 59, eyeY + 13, 63, eyeY + 17, 66, eyeY + 14, 70, eyeY + 17, 74, eyeY + 13);
    }

    private static void Oval(Graphics g, Color color, float x, float y, float w, float h, bool outline = true)
    {
        using (var brush = new SolidBrush(color)) g.FillEllipse(brush, x, y, w, h);
        if (outline) using (var pen = new Pen(Ink, 2.6f)) g.DrawEllipse(pen, x, y, w, h);
    }

    private static void RotatedOval(Graphics g, Color color, float x, float y, float w, float h, float angle)
    {
        var old = g.Save();
        g.TranslateTransform(x + w / 2, y + h / 2);
        g.RotateTransform(angle);
        Oval(g, color, -w / 2, -h / 2, w, h);
        g.Restore(old);
    }

    private static void PathShape(Graphics g, Color color, params PointF[] points)
    {
        using (var path = new GraphicsPath())
        using (var brush = new SolidBrush(color))
        using (var pen = new Pen(Ink, 2.6f))
        {
            path.AddBeziers(points);
            path.CloseFigure();
            g.FillPath(brush, path);
            g.DrawPath(pen, path);
        }
    }

    private static void Line(Graphics g, params float[] coordinates)
    {
        var points = new PointF[coordinates.Length / 2];
        for (int i = 0; i < points.Length; i++) points[i] = new PointF(coordinates[i * 2], coordinates[i * 2 + 1]);
        using (var pen = new Pen(Ink, 2.3f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            g.DrawLines(pen, points);
    }
}
'@

$frameCounts = [ordered]@{ climb = 4; hang = 4; pullup = 4; dropdown = 4; grabbed = 6; release = 4 }
foreach ($character in @('usagi', 'momonga')) {
    $directory = Join-Path $AssetRoot $character
    New-Item -ItemType Directory -Path $directory -Force | Out-Null
    foreach ($action in $frameCounts.Keys) {
        $path = Join-Path $directory ($character + '_' + $action + '.png')
        if ((Test-Path -LiteralPath $path) -and !$Force) { continue }
        [WindowSpriteArt]::Write($path, ($character -eq 'usagi'), $action, $frameCounts[$action])
        Write-Host ('Generated ' + $path)
    }
}
