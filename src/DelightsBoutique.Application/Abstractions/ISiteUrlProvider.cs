namespace DelightsBoutique.Application.Abstractions;

public interface ISiteUrlProvider
{
    /// <summary>The frontend's base URL (no trailing slash), or null if Site:Url isn't
    /// configured yet — callers building a link back to the storefront/admin panel treat
    /// null as "omit the link" rather than emitting a broken one.</summary>
    string? BaseUrl { get; }
}
