using SkiaSharp;

namespace Store.Web.Features.Catalog;

public sealed class ProductPhotos(IWebHostEnvironment environment, IConfiguration configuration)
{
    public const string UrlPrefix = "/product-photos/";
    public const string UploadError = "Choose a valid JPEG, PNG, or WebP photo up to 10 MB and 16 megapixels.";
    private readonly string directory = Path.GetFullPath(
        configuration["Store:ProductPhotoDirectory"] ?? "product-photos", environment.ContentRootPath);

    public async Task<string?> SaveAsync(IFormFile file, CancellationToken ct)
    {
        if (file.Length is <= 0 or > 10_000_000)
            return null;

        using var input = file.OpenReadStream();
        using var codec = SKCodec.Create(input);
        if (codec is null || codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png or SKEncodedImageFormat.Webp)
            || codec.Info.Width <= 0 || codec.Info.Height <= 0
            || (long)codec.Info.Width * codec.Info.Height > 16_000_000)
            return null;

        using var bitmap = new SKBitmap(codec.Info.WithColorType(SKColorType.Rgba8888));
        if (codec.GetPixels(bitmap.Info, bitmap.GetPixels()) != SKCodecResult.Success)
            return null;

        using var oriented = Orient(bitmap, codec.EncodedOrigin);
        var source = oriented ?? bitmap;
        const int maxSide = 1120;
        var scale = Math.Min(1d, (double)maxSide / Math.Max(source.Width, source.Height));
        using var resized = scale < 1
            ? source.Resize(new SKImageInfo(Math.Max(1, (int)Math.Round(source.Width * scale)),
                Math.Max(1, (int)Math.Round(source.Height * scale)), source.ColorType, source.AlphaType),
                new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear))
            : null;
        if (scale < 1 && resized is null)
            return null;
        using var encoded = (resized ?? source).Encode(SKEncodedImageFormat.Webp, 83);
        if (encoded is null)
            return null;

        Directory.CreateDirectory(directory);
        var id = Guid.NewGuid();
        var path = FilePath(id);
        var temporary = path + ".tmp";
        try
        {
            await using (var destination = File.Create(temporary))
            using (var data = encoded.AsStream())
                await data.CopyToAsync(destination, ct);
            File.Move(temporary, path);
        }
        finally
        {
            File.Delete(temporary);
        }
        return $"{UrlPrefix}{id:N}.webp";
    }

    public string FilePath(Guid id) => Path.Combine(directory, $"{id:N}.webp");

    public void Discard(string? path)
    {
        if (path is not null && Guid.TryParseExact(Path.GetFileNameWithoutExtension(path), "N", out var id))
            File.Delete(FilePath(id));
    }

    public static bool IsUpload(ProductImage image) => image.Path.StartsWith(UrlPrefix, StringComparison.Ordinal);

    public static string? Thumbnail(ProductVariant variant) =>
        variant.Product.Images.FirstOrDefault(IsUpload)?.Path
        ?? (LyneCollection.Choice(variant.Sku) is { } choice
            ? $"/images/lyne-{choice.Photo}-transparent.webp"
            : variant.Product.Images.OrderBy(image => image.SortOrder).FirstOrDefault()?.Path);

    private static SKBitmap? Orient(SKBitmap bitmap, SKEncodedOrigin origin)
    {
        if (origin == SKEncodedOrigin.TopLeft)
            return null;
        var width = bitmap.Width;
        var height = bitmap.Height;
        var swapAxes = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop
            or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var result = new SKBitmap(swapAxes ? height : width, swapAxes ? width : height);
        using var canvas = new SKCanvas(result);
        canvas.Clear(SKColors.Transparent);
        var matrix = origin switch
        {
            SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, width, 0, 1, 0, 0, 0, 1),
            SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, width, 0, -1, height, 0, 0, 1),
            SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, height, 0, 0, 1),
            SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightTop => new SKMatrix(0, -1, height, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, height, -1, 0, width, 0, 0, 1),
            SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, width, 0, 0, 1),
            _ => SKMatrix.Identity
        };
        canvas.SetMatrix(matrix);
        canvas.DrawBitmap(bitmap, 0, 0);
        return result;
    }
}
