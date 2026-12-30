using SkiaSharp;

namespace ArkaPro.Sales.Api.Demo;

/// <summary>
/// Fotos de demonstração desenhadas por código (fundo claro de estúdio, objeto centralizado),
/// para a loja fictícia não depender de banco de imagens.
/// </summary>
internal static class ProductArt
{
    public static byte[] Product(string kind, string hex, int seed = 0)
    {
        const int size = 1200;
        using var surface = SKSurface.Create(new SKImageInfo(size, size));
        var c = surface.Canvas;
        var color = SKColor.Parse(hex);
        c.Clear(SKColor.Parse(seed % 2 == 0 ? "#f3f1ec" : "#eef1f4"));
        using var shadow = new SKPaint { Color = new SKColor(0, 0, 0, 28), IsAntialias = true, MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 28) };
        c.DrawOval(new SKRect(300, 930, 900, 1010), shadow);
        using var fill = new SKPaint { Color = color, IsAntialias = true };
        using var dark = new SKPaint { Color = Shade(color, 0.72f), IsAntialias = true };
        using var light = new SKPaint { Color = Shade(color, 1.25f), IsAntialias = true };
        using var white = new SKPaint { Color = SKColors.White, IsAntialias = true };
        using var line = new SKPaint { Color = new SKColor(0, 0, 0, 40), IsAntialias = true, StrokeWidth = 6, Style = SKPaintStyle.Stroke };

        switch (kind)
        {
            case "notebook":
                c.DrawRoundRect(new SKRect(330, 200, 870, 960), 26, 26, dark);
                c.DrawRoundRect(new SKRect(345, 190, 885, 950), 26, 26, fill);
                using (var ring = new SKPaint { Color = SKColor.Parse("#9aa0a6"), IsAntialias = true, StrokeWidth = 12, Style = SKPaintStyle.Stroke })
                    for (var y = 240; y < 920; y += 52) c.DrawArc(new SKRect(318, y, 378, y + 34), 90, 270, false, ring);
                c.DrawRoundRect(new SKRect(470, 330, 790, 470), 14, 14, white);
                c.DrawLine(510, 380, 750, 380, line); c.DrawLine(510, 420, 700, 420, line);
                c.DrawRect(new SKRect(800, 190, 830, 950), light);
                break;
            case "planner":
                c.DrawRoundRect(new SKRect(340, 200, 880, 960), 36, 36, fill);
                c.DrawRoundRect(new SKRect(340, 200, 420, 960), 36, 36, dark);
                c.DrawRect(new SKRect(390, 200, 420, 960), dark);
                c.DrawRoundRect(new SKRect(840, 520, 930, 640), 20, 20, dark);
                c.DrawCircle(870, 580, 16, light);
                c.DrawRoundRect(new SKRect(510, 320, 780, 400), 10, 10, white);
                break;
            case "pencils":
                for (var i = 0; i < 6; i++)
                {
                    var x = 330 + i * 95;
                    var hue = Shade(color, 0.7f + i * 0.12f);
                    using var p = new SKPaint { Color = hue, IsAntialias = true };
                    c.DrawRect(new SKRect(x, 300, x + 70, 860), p);
                    using var tip = new SKPath(); tip.MoveTo(x, 300); tip.LineTo(x + 35, 170); tip.LineTo(x + 70, 300); tip.Close();
                    using var wood = new SKPaint { Color = SKColor.Parse("#e8c39e"), IsAntialias = true };
                    c.DrawPath(tip, wood);
                    using var lead = new SKPath(); lead.MoveTo(x + 22, 215); lead.LineTo(x + 35, 170); lead.LineTo(x + 48, 215); lead.Close();
                    c.DrawPath(lead, new SKPaint { Color = hue, IsAntialias = true });
                    c.DrawRect(new SKRect(x, 860, x + 70, 900), new SKPaint { Color = SKColor.Parse("#c0c4c8"), IsAntialias = true });
                }
                break;
            case "pen":
                c.Save(); c.RotateDegrees(-35, 600, 600);
                c.DrawRoundRect(new SKRect(560, 160, 640, 980), 40, 40, fill);
                c.DrawRoundRect(new SKRect(560, 160, 640, 420), 40, 40, dark);
                c.DrawRoundRect(new SKRect(625, 190, 660, 450), 14, 14, light);
                using (var tip = new SKPath()) { tip.MoveTo(565, 960); tip.LineTo(600, 1060); tip.LineTo(635, 960); tip.Close(); c.DrawPath(tip, new SKPaint { Color = SKColor.Parse("#c9ccd0"), IsAntialias = true }); }
                c.Restore();
                break;
            case "markers":
                for (var i = 0; i < 4; i++)
                {
                    var x = 330 + i * 140;
                    var hue = SKColor.Parse(new[] { hex, "#f4d03f", "#58d68d", "#f1948a" }[i]);
                    using var p = new SKPaint { Color = hue, IsAntialias = true };
                    c.DrawRoundRect(new SKRect(x, 260, x + 110, 900), 30, 30, new SKPaint { Color = SKColor.Parse("#fafafa"), IsAntialias = true });
                    c.DrawRoundRect(new SKRect(x, 200, x + 110, 380), 30, 30, p);
                    c.DrawRect(new SKRect(x, 560, x + 110, 640), p);
                }
                break;
            case "backpack":
                c.DrawRoundRect(new SKRect(330, 260, 870, 980), 120, 120, fill);
                c.DrawRoundRect(new SKRect(460, 150, 740, 320), 60, 60, line);
                c.DrawRoundRect(new SKRect(400, 600, 800, 900), 50, 50, dark);
                c.DrawRoundRect(new SKRect(400, 600, 800, 640), 16, 16, light);
                c.DrawCircle(600, 450, 26, light);
                break;
            case "case":
                c.DrawRoundRect(new SKRect(240, 430, 960, 800), 150, 150, fill);
                c.DrawRoundRect(new SKRect(240, 430, 960, 520), 44, 44, dark);
                c.DrawRoundRect(new SKRect(560, 470, 640, 560), 18, 18, light);
                break;
            case "sticky":
                for (var i = 2; i >= 0; i--)
                {
                    c.Save(); c.RotateDegrees(-8 + i * 7, 600, 600);
                    c.DrawRect(new SKRect(330, 330, 870, 870), new SKPaint { Color = Shade(color, 0.85f + i * 0.15f), IsAntialias = true });
                    c.Restore();
                }
                c.DrawLine(420, 520, 780, 520, line); c.DrawLine(420, 590, 720, 590, line); c.DrawLine(420, 660, 760, 660, line);
                break;
            case "paints":
                c.DrawRoundRect(new SKRect(230, 360, 970, 840), 40, 40, new SKPaint { Color = SKColor.Parse("#2b2d31"), IsAntialias = true });
                var colors = new[] { "#e74c3c", "#f39c12", "#f1c40f", "#27ae60", "#2e86de", "#8e44ad", "#16a085", "#d35400", "#c0392b", "#1abc9c", "#34495e", "#e84393" };
                for (var i = 0; i < 12; i++)
                {
                    var x = 300 + (i % 6) * 105; var y = 430 + (i / 6) * 190;
                    c.DrawRoundRect(new SKRect(x, y, x + 85, y + 150), 16, 16, new SKPaint { Color = SKColor.Parse(colors[i]), IsAntialias = true });
                }
                break;
            case "scissors":
                using (var blade = new SKPaint { Color = SKColor.Parse("#c9ccd0"), IsAntialias = true })
                {
                    c.Save(); c.RotateDegrees(-20, 600, 600); c.DrawRoundRect(new SKRect(575, 150, 640, 640), 30, 30, blade); c.Restore();
                    c.Save(); c.RotateDegrees(20, 600, 600); c.DrawRoundRect(new SKRect(560, 150, 625, 640), 30, 30, blade); c.Restore();
                }
                using (var handle = new SKPaint { Color = color, IsAntialias = true, StrokeWidth = 46, Style = SKPaintStyle.Stroke })
                {
                    c.DrawOval(new SKRect(370, 640, 560, 900), handle);
                    c.DrawOval(new SKRect(640, 640, 830, 900), handle);
                }
                c.DrawCircle(600, 600, 22, dark);
                break;
            default: // kit / caixa
                c.DrawRoundRect(new SKRect(280, 330, 920, 930), 30, 30, fill);
                c.DrawRoundRect(new SKRect(260, 300, 940, 420), 24, 24, dark);
                c.DrawRoundRect(new SKRect(470, 560, 730, 700), 16, 16, white);
                break;
        }
        return Encode(surface);
    }

    /// <summary>Banner largo (1920×800) com formas soltas e espaço para o texto à esquerda.</summary>
    public static byte[] Banner(string background, string[] accents, int seed)
    {
        using var surface = SKSurface.Create(new SKImageInfo(1920, 800));
        var c = surface.Canvas;
        c.Clear(SKColor.Parse(background));
        var rnd = new Random(seed);
        for (var i = 0; i < 9; i++)
        {
            using var p = new SKPaint { Color = SKColor.Parse(accents[i % accents.Length]).WithAlpha((byte)rnd.Next(170, 255)), IsAntialias = true };
            var x = 1000 + rnd.Next(0, 820); var y = rnd.Next(40, 760); var r = rnd.Next(60, 190);
            c.Save(); c.RotateDegrees(rnd.Next(-30, 30), x, y);
            switch (i % 3)
            {
                case 0: c.DrawRoundRect(new SKRect(x - r, y - r * 1.3f, x + r, y + r * 1.3f), 24, 24, p); break;
                case 1: c.DrawCircle(x, y, r * 0.8f, p); break;
                default: c.DrawRoundRect(new SKRect(x - r * 1.6f, y - 22, x + r * 1.6f, y + 22), 22, 22, p); break;
            }
            c.Restore();
        }
        return Encode(surface);
    }

    private static SKColor Shade(SKColor c, float f) =>
        new((byte)Math.Clamp(c.Red * f, 0, 255), (byte)Math.Clamp(c.Green * f, 0, 255), (byte)Math.Clamp(c.Blue * f, 0, 255));

    private static byte[] Encode(SKSurface surface)
    {
        using var image = surface.Snapshot();
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }
}
