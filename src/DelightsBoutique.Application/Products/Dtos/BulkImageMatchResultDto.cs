namespace DelightsBoutique.Application.Products.Dtos;

public record MatchedImageDto(string FileName, string Slug);

/// <summary>A product that still has at least one unresolved filename after this batch —
/// so the admin knows exactly which photos are still missing, and for which product.</summary>
public record PendingProductDto(string Slug, List<string> FileNames);

public record BulkImageMatchResultDto(
    List<MatchedImageDto> Matched,
    /// <summary>An uploaded file that didn't match any pending filename — wrong name,
    /// already matched, or no bulk-CSV row ever asked for it.</summary>
    List<string> Unmatched,
    List<PendingProductDto> StillPending);
