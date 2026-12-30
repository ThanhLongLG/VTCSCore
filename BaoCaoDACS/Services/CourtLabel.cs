namespace BaoCaoDACS.Services;

public static class CourtLabel
{
    /// <summary>Adds "Sàn" to a court name unless the organizer already typed it.</summary>
    public static string Format(string? court)
    {
        var text = court?.Trim() ?? "";
        return text.StartsWith("Sàn", StringComparison.OrdinalIgnoreCase)
            || text.StartsWith("Sân", StringComparison.OrdinalIgnoreCase)
            ? text
            : $"Sàn {text}".TrimEnd();
    }
}
