using DelightsBoutique.Application.Common;
using DelightsBoutique.Application.Products.Dtos;
using DelightsBoutique.Domain.Entities;

namespace DelightsBoutique.Application.Abstractions;

/// <summary>Fallback rule for auto-filling a curated product list (flash sale,
/// collection section) when the admin hasn't picked specific slugs for it.</summary>
public enum ProductAutoFillRule
{
    /// <summary>Discounted: CompareAtPrice set and higher than RetailPrice — the existing
    /// "this product is on sale" signal, used for flash sale.</summary>
    Discounted,
    Newest,
    BestSeller,
    WholesaleEligible
}

public interface IProductRepository
{
    Task<ProductDto?> GetBySlugAsync(string slug, CancellationToken ct);

    /// <summary>Tracked entity, for admin mutation.</summary>
    Task<Product?> GetEntityBySlugAsync(string slug, CancellationToken ct);

    /// <summary>Tracked entities still waiting on at least one bulk-CSV-named photo —
    /// the candidate pool a batch photo upload matches uploaded filenames against.</summary>
    Task<List<Product>> GetEntitiesWithPendingImagesAsync(CancellationToken ct);

    /// <summary>Every product, tracked, with its Variants loaded — for the one-time
    /// BackfillProductVariantsCommand. Loads the whole catalog into memory at once,
    /// deliberately not paged: this is an admin-triggered maintenance operation run at
    /// most a handful of times, against a boutique-sized catalog, not a hot path.</summary>
    Task<List<Product>> GetAllEntitiesAsync(CancellationToken ct);

    Task<PagedResult<ProductDto>> SearchAsync(ProductSearchFilter filter, CancellationToken ct);

    /// <summary>Distinct sizes/colors across every product matching the given scope —
    /// for building filter UI that shows every available option across the whole category,
    /// not just whatever happens to be on the current page.</summary>
    Task<ProductFacetsDto> GetFacetsAsync(ProductFacetsFilter filter, CancellationToken ct);

    /// <summary>Preserves the input slug order (admin-curated display order) — SQL's
    /// WHERE slug IN (...) does not guarantee this. Silently drops slugs that no longer
    /// resolve to a product.</summary>
    Task<List<ProductDto>> GetBySlugsAsync(IReadOnlyList<string> slugs, CancellationToken ct);

    /// <summary>Excludes OutOfStock — an auto-filled marketing section shouldn't feature
    /// something that can't actually be bought.</summary>
    Task<List<ProductDto>> GetAutoFillAsync(ProductAutoFillRule rule, int limit, CancellationToken ct);

    Task<bool> SlugExistsAsync(string slug, CancellationToken ct);

    /// <summary>Case-insensitive — "Red Dress" and "red dress" count as the same name,
    /// otherwise the duplicate-name check it backs would be trivially bypassed by casing.</summary>
    Task<bool> NameExistsAsync(string name, CancellationToken ct);

    Task AddAsync(Product product, CancellationToken ct);
    Task UpdateAsync(Product product, CancellationToken ct);
    Task DeleteAsync(Product product, CancellationToken ct);
}
