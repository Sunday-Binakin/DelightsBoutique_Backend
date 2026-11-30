using DelightsBoutique.Application.Abstractions;
using DelightsBoutique.Application.Products.Dtos;
using MediatR;
using Microsoft.Extensions.Logging;

namespace DelightsBoutique.Application.Products.Commands;

/// <summary>Matches a batch of uploaded photos against every product still waiting on
/// bulk-CSV-named images, by filename — the second half of the bulk-upload flow, since a
/// CSV can only carry what a photo is called, never the photo itself. Reuses the same
/// validate/resize/store pipeline as the single-photo admin upload (UploadImageCommandHandler)
/// per matched file, just driven by filename instead of a specific product picked in the UI.</summary>
public class BulkMatchProductImagesCommandHandler(
    IProductRepository products,
    IImageValidator imageValidator,
    IImageProcessor imageProcessor,
    IFileStorage fileStorage,
    ILogger<BulkMatchProductImagesCommandHandler> logger) : IRequestHandler<BulkMatchProductImagesCommand, BulkImageMatchResultDto>
{
    private static readonly HashSet<string> AllowedExtensions = [".jpg", ".jpeg", ".png", ".webp"];

    public async Task<BulkImageMatchResultDto> Handle(BulkMatchProductImagesCommand request, CancellationToken ct)
    {
        // Logged at the boundary deliberately — if a batch ever again comes back with
        // nothing matched and nothing unmatched, this confirms up front whether any files
        // actually arrived, instead of guessing from the response shape after the fact.
        logger.LogInformation("Bulk image match request: {FileCount} file(s): {FileNames}",
            request.Files.Count, string.Join(", ", request.Files.Select(f => f.FileName)));

        var candidates = await products.GetEntitiesWithPendingImagesAsync(ct);
        var matched = new List<MatchedImageDto>();
        var unmatched = new List<string>();

        foreach (var file in request.Files)
        {
            var product = candidates.FirstOrDefault(p =>
                p.PendingImageFileNames.Any(f => string.Equals(f, file.FileName, StringComparison.OrdinalIgnoreCase)));

            if (product is null)
            {
                unmatched.Add(file.FileName);
                continue;
            }

            var extension = imageValidator.DetectImageExtension(file.Bytes);
            if (extension is null || !AllowedExtensions.Contains(extension))
            {
                unmatched.Add(file.FileName);
                continue;
            }

            var processed = await imageProcessor.ResizeAsync(file.Bytes, ct);
            using var stream = new MemoryStream(processed.Bytes);
            var url = await fileStorage.SaveAsync(stream, "uploads", ".jpg", ct);

            product.MatchPendingImage(file.FileName, url);
            await products.UpdateAsync(product, ct);
            matched.Add(new MatchedImageDto(file.FileName, product.Slug));
        }

        var stillPending = candidates
            .Where(p => p.PendingImageFileNames.Count > 0)
            .Select(p => new PendingProductDto(p.Slug, p.PendingImageFileNames))
            .ToList();

        return new BulkImageMatchResultDto(matched, unmatched, stillPending);
    }
}
