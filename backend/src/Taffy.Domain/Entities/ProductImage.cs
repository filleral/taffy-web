using Taffy.Domain.Common;

namespace Taffy.Domain.Entities;

/// <summary>Foto de un plato (metadatos). Los bytes viven aparte en <see cref="ProductImageData"/> para no cargarlos al listar el menú.</summary>
public sealed class ProductImage : Entity
{
    public const int MaxPerProduct = 6;
    public const int MaxBytes = 2 * 1024 * 1024;

    private ProductImage() { }

    public ProductImage(Guid productId, string contentType, int sizeBytes, int sortOrder, DateTimeOffset createdAt)
    {
        ProductId = productId;
        ContentType = contentType;
        SizeBytes = sizeBytes;
        SortOrder = sortOrder;
        CreatedAt = createdAt;
    }

    public Guid ProductId { get; private set; }
    public string ContentType { get; private set; } = string.Empty;
    public int SizeBytes { get; private set; }

    /// <summary>0 = foto principal.</summary>
    public int SortOrder { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public void SetSortOrder(int sortOrder) => SortOrder = sortOrder;
}

public sealed class ProductImageData
{
    private ProductImageData() { }

    public ProductImageData(Guid imageId, byte[] data)
    {
        ImageId = imageId;
        Data = data;
    }

    public Guid ImageId { get; private set; }
    public byte[] Data { get; private set; } = [];
}

/// <summary>Reconoce el formato real por los "magic bytes" (no se confía en la extensión ni en el Content-Type del cliente).</summary>
public static class ImageFormat
{
    public static string? Detect(ReadOnlySpan<byte> data)
    {
        if (data.Length >= 3 && data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF)
        {
            return "image/jpeg";
        }

        if (data.Length >= 8 && data[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }))
        {
            return "image/png";
        }

        // RIFF....WEBP
        if (data.Length >= 12 && data[..4].SequenceEqual("RIFF"u8) && data.Slice(8, 4).SequenceEqual("WEBP"u8))
        {
            return "image/webp";
        }

        return null;
    }
}
