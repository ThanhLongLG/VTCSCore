namespace BaoCaoDACS.Services;

public interface IImageUploadService
{
    string? Validate(IFormFile? file, bool required);
    Task<string> SaveAsync(IFormFile file, string subFolder);
}

public sealed class ImageUploadService(IWebHostEnvironment environment) : IImageUploadService
{
    private const long MaxImageSize = 5 * 1024 * 1024;
    private static readonly HashSet<string> AllowedImageExtensions =
        new(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg", ".png", ".webp", ".gif" };

    public string? Validate(IFormFile? file, bool required)
    {
        if (file is null || file.Length == 0)
            return required ? "Vui lòng chọn ảnh đại diện." : null;

        if (file.Length > MaxImageSize)
            return "Kích thước ảnh không được vượt quá 5 MB.";

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!AllowedImageExtensions.Contains(extension))
            return "Ảnh phải có định dạng JPG, PNG, WEBP hoặc GIF.";

        return HasAllowedImageSignature(file, extension)
            ? null
            : "Tệp tải lên không phải là ảnh hợp lệ.";
    }

    private static bool HasAllowedImageSignature(IFormFile image, string extension)
    {
        Span<byte> header = stackalloc byte[12];
        using var stream = image.OpenReadStream();
        var bytesRead = stream.ReadAtLeast(header, header.Length, throwOnEndOfStream: false);

        var isJpeg = bytesRead >= 3 &&
            header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;
        var isPng = bytesRead >= 8 &&
            header[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
        var isGif = bytesRead >= 6 &&
            (header[..6].SequenceEqual("GIF87a"u8) || header[..6].SequenceEqual("GIF89a"u8));
        var isWebp = bytesRead >= 12 &&
            header[..4].SequenceEqual("RIFF"u8) && header[8..12].SequenceEqual("WEBP"u8);

        return extension switch
        {
            ".jpg" or ".jpeg" => isJpeg,
            ".png" => isPng,
            ".gif" => isGif,
            ".webp" => isWebp,
            _ => false
        };
    }

    public async Task<string> SaveAsync(IFormFile file, string subFolder)
    {
        if (Validate(file, required: true) is string error)
            throw new InvalidDataException(error);

        if (subFolder.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-' && c != '_'))
            throw new ArgumentException("Thư mục ảnh không hợp lệ.", nameof(subFolder));

        var folder = Path.GetFullPath(Path.Combine(environment.WebRootPath, "images", subFolder));
        var fileName = Guid.NewGuid().ToString("N") + Path.GetExtension(file.FileName).ToLowerInvariant();
        var filePath = Path.GetFullPath(Path.Combine(folder, fileName));
        if (Path.GetRelativePath(folder, filePath) != fileName)
            throw new InvalidDataException("Đường dẫn ảnh không hợp lệ.");

        Directory.CreateDirectory(folder);
        var stream = new FileStream(filePath, FileMode.CreateNew);
        try
        {
            await using (stream)
                await file.CopyToAsync(stream);
        }
        catch
        {
            File.Delete(filePath);
            throw;
        }

        return subFolder.Length == 0 ? $"/images/{fileName}" : $"/images/{subFolder}/{fileName}";
    }
}
