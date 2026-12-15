using DelightsBoutique.Api.Filters;
using DelightsBoutique.Application.Products.Commands;
using DelightsBoutique.Application.Products.Dtos;
using DelightsBoutique.Application.Products.Queries;
using DelightsBoutique.Domain.Enums;
using FluentValidation;
using FluentValidation.Results;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace DelightsBoutique.Api.Controllers;

[ApiController]
[Route("api/admin/products")]
[RequirePermission(Permission.ManageProducts)]
public class AdminProductsController(IMediator mediator) : ControllerBase
{
    [HttpGet("pending-images")]
    public async Task<IActionResult> GetPendingImages(CancellationToken ct) =>
        Ok(await mediator.Send(new GetPendingProductImagesQuery(), ct));

    // One-time maintenance call for the per-variant-stock rollout — safe to call more than
    // once (see BackfillProductVariantsCommand); not something the admin UI needs to wire
    // a button for, just something to hit once via Swagger/curl after deploying this feature.
    [HttpPost("backfill-variants")]
    public async Task<IActionResult> BackfillVariants(CancellationToken ct) =>
        Ok(await mediator.Send(new BackfillProductVariantsCommand(), ct));

    [HttpPost]
    public async Task<IActionResult> Create(CreateProductBody body, CancellationToken ct)
    {
        var command = new CreateProductCommand(
            body.Slug, body.Name, body.CategorySlug, body.Description,
            body.RetailPrice, body.WholesalePrice, body.WholesaleMoq, body.CompareAtPrice,
            body.Rating, body.ReviewCount, body.Tone, body.Badge, body.StockStatus,
            body.Sizes, body.Colors, body.ImageUrls, Variants: body.Variants);

        var created = await mediator.Send(command, ct);
        return CreatedAtAction(nameof(ProductsController.GetBySlug), "Products", new { slug = created.Slug }, created);
    }

    [HttpPatch("{slug}")]
    public async Task<IActionResult> Update(string slug, UpdateProductBody body, CancellationToken ct)
    {
        var command = new UpdateProductCommand(
            slug, body.Name, body.CategorySlug, body.Description,
            body.RetailPrice, body.WholesalePrice, body.WholesaleMoq, body.CompareAtPrice,
            body.Rating, body.ReviewCount, body.Tone, body.Badge, body.StockStatus,
            body.Sizes, body.Colors, body.ImageUrls, body.Variants);

        var updated = await mediator.Send(command, ct);
        return updated is null ? NotFound() : Ok(updated);
    }

    [HttpDelete("{slug}")]
    public async Task<IActionResult> Delete(string slug, CancellationToken ct)
    {
        var deleted = await mediator.Send(new DeleteProductCommand(slug), ct);
        return deleted ? NoContent() : NotFound();
    }

    private const int MaxCsvBytes = 2_097_152; // 2MB — generous for a product CSV

    [HttpPost("bulk-upload")]
    // Kestrel's own ceiling, set above MaxCsvBytes — same reasoning as
    // AdminUploadsController.UploadImage: keeps the explicit size check below reachable
    // for a realistically-oversized file instead of hitting Kestrel's unfixable raw
    // ProblemDetails response (the caveat OrdersController.UploadPaymentProof accepted).
    [RequestSizeLimit(4_194_304)]
    public async Task<IActionResult> BulkUpload(IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            throw new ValidationException([new ValidationFailure("file", "file is required.")]);

        if (file.Length > MaxCsvBytes)
            throw new ValidationException([new ValidationFailure("file", "File exceeds 2MB.")]);

        using var ms = new MemoryStream();
        await file.CopyToAsync(ms, ct);

        var result = await mediator.Send(new BulkUploadProductsCommand(ms.ToArray()), ct);
        return Ok(result);
    }

    private const int MaxImageFileBytes = 5_242_880; // 5MB — matches AdminUploadsController.UploadImage
    private const int MaxImageFileCount = 200;

    [HttpPost("bulk-images")]
    // Generous enough for ~200 real phone photos at up to 5MB each — Kestrel's own ceiling,
    // same reasoning as the single-file endpoints: keeps the explicit checks below reachable
    // instead of hitting Kestrel's unfixable raw ProblemDetails response.
    [RequestSizeLimit(1_073_741_824)]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> BulkImages(List<IFormFile> files, CancellationToken ct)
    {
        if (files.Count == 0)
            throw new ValidationException([new ValidationFailure("files", "At least one file is required.")]);

        if (files.Count > MaxImageFileCount)
            throw new ValidationException([new ValidationFailure("files", $"{files.Count} files were sent; the limit is {MaxImageFileCount}.")]);

        var oversized = files.FirstOrDefault(f => f.Length > MaxImageFileBytes);
        if (oversized is not null)
            throw new ValidationException([new ValidationFailure("files", $"'{oversized.FileName}' exceeds 5MB.")]);

        var uploaded = new List<UploadedImageFile>(files.Count);
        foreach (var file in files)
        {
            using var ms = new MemoryStream();
            await file.CopyToAsync(ms, ct);
            uploaded.Add(new UploadedImageFile(file.FileName, ms.ToArray()));
        }

        var result = await mediator.Send(new BulkMatchProductImagesCommand(uploaded), ct);
        return Ok(result);
    }
}
