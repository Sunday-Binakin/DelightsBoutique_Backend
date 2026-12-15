namespace DelightsBoutique.Domain.Exceptions;

public class ProductVariantUnavailableException(string slug, string? size, string? color)
    : DomainException(BuildMessage(slug, size, color))
{
    public string Slug { get; } = slug;
    public string? Size { get; } = size;
    public string? Color { get; } = color;

    private static string BuildMessage(string slug, string? size, string? color)
    {
        var variant = string.Join(" / ", new[] { size, color }.Where(v => !string.IsNullOrWhiteSpace(v)));
        return variant.Length == 0
            ? $"Product '{slug}' is out of stock."
            : $"Product '{slug}' is out of stock in {variant}.";
    }
}
