using System.Security.Cryptography;

namespace Postviora.Api.Features.MediaLibrary;

public record DiscoveredFileMetadata(
    string Filename,
    string FilePath,
    long FileSizeBytes,
    string MimeType,
    string? Dimensions,
    string ContentHash
);

public static class LocalMediaScanner
{
    private static readonly HashSet<string> SupportedImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp"
    };

    private static readonly HashSet<string> SupportedVideoExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp4", ".mov"
    };

    public static bool IsSupported(string extension) =>
        SupportedImageExtensions.Contains(extension) || SupportedVideoExtensions.Contains(extension);

    public static string GetMimeType(string extension)
    {
        return extension.ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".webp" => "image/webp",
            ".mp4" => "video/mp4",
            ".mov" => "video/quicktime",
            _ => "application/octet-stream"
        };
    }

    public static async Task<DiscoveredFileMetadata?> AnalyzeFileAsync(string filePath, CancellationToken cancellationToken = default)
    {
        var fileInfo = new FileInfo(filePath);
        if (!fileInfo.Exists) return null;

        var ext = fileInfo.Extension;
        if (!IsSupported(ext)) return null;

        var mimeType = GetMimeType(ext);
        var hash = await ComputeSha256Async(filePath, cancellationToken);
        var dimensions = TryGetImageDimensions(filePath, ext);

        return new DiscoveredFileMetadata(
            Filename: fileInfo.Name,
            FilePath: fileInfo.FullName,
            FileSizeBytes: fileInfo.Length,
            MimeType: mimeType,
            Dimensions: dimensions,
            ContentHash: hash
        );
    }

    public static async Task<string> ComputeSha256Async(string filePath, CancellationToken cancellationToken = default)
    {
        await using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
        var hashBytes = await SHA256.HashDataAsync(stream, cancellationToken);
        return Convert.ToHexString(hashBytes).ToLowerInvariant();
    }

    public static string? TryGetImageDimensions(string filePath, string extension)
    {
        try
        {
            var ext = extension.ToLowerInvariant();
            using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            using var reader = new BinaryReader(stream);

            if (ext == ".png")
            {
                // PNG signature: 8 bytes, IHDR chunk: 4 bytes length, 4 bytes "IHDR", 4 bytes width, 4 bytes height
                if (stream.Length < 24) return null;
                stream.Seek(16, SeekOrigin.Begin);
                var widthBytes = reader.ReadBytes(4);
                var heightBytes = reader.ReadBytes(4);
                if (BitConverter.IsLittleEndian)
                {
                    Array.Reverse(widthBytes);
                    Array.Reverse(heightBytes);
                }
                var width = BitConverter.ToUInt32(widthBytes, 0);
                var height = BitConverter.ToUInt32(heightBytes, 0);
                return $"{width}x{height}";
            }

            if (ext is ".jpg" or ".jpeg")
            {
                // JPEG SOF0/SOF2 marker scan
                if (stream.Length < 4) return null;
                if (reader.ReadByte() != 0xFF || reader.ReadByte() != 0xD8) return null;

                while (stream.Position < stream.Length)
                {
                    if (reader.ReadByte() != 0xFF) continue;
                    var marker = reader.ReadByte();

                    // SOF0 (0xC0), SOF1 (0xC1), SOF2 (0xC2)
                    if (marker is 0xC0 or 0xC1 or 0xC2)
                    {
                        stream.Seek(3, SeekOrigin.Current); // Skip length (2 bytes) and precision (1 byte)
                        var heightBytes = reader.ReadBytes(2);
                        var widthBytes = reader.ReadBytes(2);
                        if (BitConverter.IsLittleEndian)
                        {
                            Array.Reverse(heightBytes);
                            Array.Reverse(widthBytes);
                        }
                        var height = BitConverter.ToUInt16(heightBytes, 0);
                        var width = BitConverter.ToUInt16(widthBytes, 0);
                        return $"{width}x{height}";
                    }

                    if (marker is 0xD9 or 0xDA) break; // SOS or EOI

                    // Skip variable-length marker
                    if (stream.Position + 2 <= stream.Length)
                    {
                        var lenBytes = reader.ReadBytes(2);
                        if (BitConverter.IsLittleEndian) Array.Reverse(lenBytes);
                        var len = BitConverter.ToUInt16(lenBytes, 0);
                        if (len > 2) stream.Seek(len - 2, SeekOrigin.Current);
                    }
                }
            }
        }
        catch
        {
            // Non-critical: image header format variation
        }

        return null;
    }
}
