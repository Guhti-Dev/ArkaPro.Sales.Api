using ArkaPro.Sales.Application.Interfaces;
using ArkaPro.Sales.Domain.Exceptions;
using SkiaSharp;

namespace ArkaPro.Sales.Infrastructure.Images;

/// <summary>
/// Foto enviada → WebP em 3 tamanhos (lado maior): thumb 400, medium 800, large 1600. Nunca
/// aumenta a imagem. Aplica a rotação do celular (EXIF) e tira os metadados (GPS etc.).
/// </summary>
public sealed class SkiaImageProcessor : IImageProcessor
{
    private static readonly (string Name, int Size, int Quality)[] Sizes = [("thumb", 400, 78), ("medium", 800, 80), ("large", 1600, 82)];
    private const int MaxPixels = 40_000_000;

    public ProcessedImage Process(Stream input)
    {
        using var data = SKData.Create(input) ?? throw new DomainException("Arquivo de imagem inválido.");
        using var codec = SKCodec.Create(data) ?? throw new DomainException("Formato de imagem não suportado. Use JPG, PNG ou WebP.");
        if ((long)codec.Info.Width * codec.Info.Height > MaxPixels) throw new DomainException("Imagem grande demais (máximo 40 megapixels).");

        using var decoded = SKBitmap.Decode(codec) ?? throw new DomainException("Não foi possível ler a imagem.");
        using var oriented = Orient(decoded, codec.EncodedOrigin);

        var variants = new Dictionary<string, byte[]>();
        foreach (var (name, size, quality) in Sizes)
        {
            var scale = Math.Min(1f, (float)size / Math.Max(oriented.Width, oriented.Height));
            var w = Math.Max(1, (int)Math.Round(oriented.Width * scale));
            var h = Math.Max(1, (int)Math.Round(oriented.Height * scale));
            using var resized = scale < 1f ? oriented.Resize(new SKImageInfo(w, h), new SKSamplingOptions(SKCubicResampler.Mitchell)) : oriented.Copy();
            using var image = SKImage.FromBitmap(resized);
            using var webp = image.Encode(SKEncodedImageFormat.Webp, quality) ?? throw new DomainException("Não foi possível converter a imagem.");
            variants[name] = webp.ToArray();
        }
        return new ProcessedImage(oriented.Width, oriented.Height, variants);
    }

    private static SKBitmap Orient(SKBitmap source, SKEncodedOrigin origin)
    {
        if (origin is SKEncodedOrigin.TopLeft or SKEncodedOrigin.Default) return source.Copy();
        var swap = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var result = new SKBitmap(swap ? source.Height : source.Width, swap ? source.Width : source.Height);
        using var canvas = new SKCanvas(result);
        var w = result.Width; var h = result.Height;
        switch (origin)
        {
            case SKEncodedOrigin.TopRight:    canvas.Scale(-1, 1, w / 2f, 0); break;
            case SKEncodedOrigin.BottomRight: canvas.RotateDegrees(180, w / 2f, h / 2f); break;
            case SKEncodedOrigin.BottomLeft:  canvas.Scale(1, -1, 0, h / 2f); break;
            case SKEncodedOrigin.RightTop or SKEncodedOrigin.LeftTop:       canvas.Translate(w, 0); canvas.RotateDegrees(90); break;   // LeftTop (espelhado) é raro: só gira
            case SKEncodedOrigin.LeftBottom or SKEncodedOrigin.RightBottom: canvas.Translate(0, h); canvas.RotateDegrees(-90); break;
        }
        canvas.DrawBitmap(source, 0, 0);
        return result;
    }
}
