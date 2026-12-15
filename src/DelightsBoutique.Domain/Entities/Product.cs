using DelightsBoutique.Domain.Enums;
using DelightsBoutique.Domain.Exceptions;

namespace DelightsBoutique.Domain.Entities;

public class Product
{
    public Guid Id { get; private set; }
    public string Slug { get; private set; } = default!;
    public string Name { get; private set; } = default!;
    public string CategorySlug { get; private set; } = default!;
    public string Description { get; private set; } = default!;
    public decimal RetailPrice { get; private set; }
    public decimal? WholesalePrice { get; private set; }
    public int? WholesaleMoq { get; private set; }
    public decimal? CompareAtPrice { get; private set; }
    public decimal Rating { get; private set; }
    public int ReviewCount { get; private set; }
    public Tone Tone { get; private set; }
    public Badge? Badge { get; private set; }
    public StockStatus StockStatus { get; private set; }
    public List<string> Sizes { get; private set; } = [];
    public List<string> Colors { get; private set; } = [];
    public List<string> ImageUrls { get; private set; } = [];

    /// <summary>Per (Size, Color) stock, kept in exact correspondence with Sizes/Colors by
    /// <see cref="SyncVariants"/> — empty when the product has neither Sizes nor Colors,
    /// in which case <see cref="StockStatus"/> alone governs availability.</summary>
    public List<ProductVariant> Variants { get; private set; } = [];

    /// <summary>Filenames a bulk-CSV row named in its "images" column, waiting to be
    /// matched against a later batch photo upload (see BulkMatchProductImagesCommand) —
    /// a CSV can't carry the photo itself, only what the owner says it's called. Cleared
    /// one entry at a time as each is matched; a product created outside the CSV flow
    /// never has any of these since its real ImageUrls are already known at creation.</summary>
    public List<string> PendingImageFileNames { get; private set; } = [];

    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    protected Product() { }

    /// <summary>Test-support only.</summary>
    internal static Product ForTesting(string slug, StockStatus stockStatus) => new()
    {
        Id = Guid.NewGuid(),
        Slug = slug,
        Name = "Test Product",
        CategorySlug = "test-category",
        Description = string.Empty,
        StockStatus = stockStatus,
        CreatedAt = DateTime.UtcNow,
        UpdatedAt = DateTime.UtcNow
    };

    public static Product Create(
        string slug, string name, string categorySlug, string description,
        decimal retailPrice, decimal? wholesalePrice, int? wholesaleMoq, decimal? compareAtPrice,
        Tone tone, Badge? badge, StockStatus stockStatus,
        IReadOnlyList<string>? sizes = null, IReadOnlyList<string>? colors = null, IReadOnlyList<string>? imageUrls = null,
        decimal rating = 0, int reviewCount = 0, IReadOnlyList<string>? pendingImageFileNames = null,
        IReadOnlyCollection<(string? Size, string? Color, StockStatus StockStatus)>? variantStock = null)
    {
        var now = DateTime.UtcNow;
        var product = new Product
        {
            Id = Guid.NewGuid(),
            Slug = slug,
            Name = name,
            CategorySlug = categorySlug,
            Description = description,
            RetailPrice = retailPrice,
            WholesalePrice = wholesalePrice,
            WholesaleMoq = wholesaleMoq,
            CompareAtPrice = compareAtPrice,
            Rating = rating,
            ReviewCount = reviewCount,
            Tone = tone,
            Badge = badge,
            StockStatus = stockStatus,
            Sizes = sizes?.ToList() ?? [],
            Colors = colors?.ToList() ?? [],
            ImageUrls = imageUrls?.ToList() ?? [],
            PendingImageFileNames = pendingImageFileNames?.ToList() ?? [],
            CreatedAt = now,
            UpdatedAt = now
        };

        product.SyncVariants(variantStock);
        return product;
    }

    /// <summary>Called once per uploaded photo that matched this product's pending list —
    /// moves the filename out of PendingImageFileNames and the real URL into ImageUrls.
    /// Case-insensitive, matching how the owner is unlikely to retype a filename's exact
    /// case between the CSV and the photo batch.</summary>
    public void MatchPendingImage(string fileName, string url)
    {
        var index = PendingImageFileNames.FindIndex(f => string.Equals(f, fileName, StringComparison.OrdinalIgnoreCase));
        if (index < 0) return;

        PendingImageFileNames.RemoveAt(index);
        ImageUrls.Add(url);
        UpdatedAt = DateTime.UtcNow;
    }

    /// <summary>
    /// Every parameter is "new value, or null = leave unchanged" — including fields that
    /// are themselves nullable (<see cref="WholesalePrice"/>, <see cref="CompareAtPrice"/>,
    /// <see cref="Badge"/>). This means a PATCH cannot explicitly clear one of those back to
    /// null once set — an accepted Phase 2 limitation, not an oversight.
    /// </summary>
    public void Update(
        string? name = null, string? categorySlug = null, string? description = null,
        decimal? retailPrice = null, decimal? wholesalePrice = null, int? wholesaleMoq = null, decimal? compareAtPrice = null,
        decimal? rating = null, int? reviewCount = null, Tone? tone = null, Badge? badge = null, StockStatus? stockStatus = null,
        IReadOnlyList<string>? sizes = null, IReadOnlyList<string>? colors = null, IReadOnlyList<string>? imageUrls = null,
        IReadOnlyCollection<(string? Size, string? Color, StockStatus StockStatus)>? variantStock = null)
    {
        Name = name ?? Name;
        CategorySlug = categorySlug ?? CategorySlug;
        Description = description ?? Description;
        RetailPrice = retailPrice ?? RetailPrice;
        WholesalePrice = wholesalePrice ?? WholesalePrice;
        WholesaleMoq = wholesaleMoq ?? WholesaleMoq;
        CompareAtPrice = compareAtPrice ?? CompareAtPrice;
        Rating = rating ?? Rating;
        ReviewCount = reviewCount ?? ReviewCount;
        Tone = tone ?? Tone;
        Badge = badge ?? Badge;
        StockStatus = stockStatus ?? StockStatus;
        Sizes = sizes?.ToList() ?? Sizes;
        Colors = colors?.ToList() ?? Colors;
        ImageUrls = imageUrls?.ToList() ?? ImageUrls;
        UpdatedAt = DateTime.UtcNow;

        SyncVariants(variantStock);
    }

    /// <summary>Keeps <see cref="Variants"/> in exact correspondence with the current
    /// Sizes/Colors — called after every Sizes/Colors change (Create and Update both run
    /// it unconditionally, since it's a cheap no-op when nothing changed). A combo that's
    /// still valid keeps its existing StockStatus unless <paramref name="stock"/> gives it
    /// a new one; a newly-introduced combo defaults to InStock (or to what
    /// <paramref name="stock"/> says); a combo that no longer exists is dropped. A product
    /// with neither Sizes nor Colors has no variants at all — <see cref="StockStatus"/>
    /// alone governs its availability (see <see cref="EnsureVariantAvailable"/>).
    /// Mutates the tracked list in place rather than reassigning it, so EF Core's change
    /// tracker sees individual adds/removes instead of one wholesale replacement.</summary>
    private void SyncVariants(IReadOnlyCollection<(string? Size, string? Color, StockStatus StockStatus)>? stock)
    {
        if (Sizes.Count == 0 && Colors.Count == 0)
        {
            Variants.Clear();
            return;
        }

        var overrides = (stock ?? [])
            .GroupBy(s => (s.Size, s.Color))
            .ToDictionary(g => g.Key, g => g.Last().StockStatus);

        IEnumerable<string?> sizeAxis = Sizes.Count > 0 ? Sizes : [null];
        IEnumerable<string?> colorAxis = Colors.Count > 0 ? Colors : [null];
        var validCombos = (from s in sizeAxis from c in colorAxis select (Size: s, Color: c)).ToHashSet();

        Variants.RemoveAll(v => !validCombos.Contains((v.Size, v.Color)));

        foreach (var combo in validCombos)
        {
            var existing = Variants.Find(v => v.Size == combo.Size && v.Color == combo.Color);
            if (existing is null)
                Variants.Add(ProductVariant.Create(Id, combo.Size, combo.Color, overrides.GetValueOrDefault(combo, StockStatus.InStock)));
            else if (overrides.TryGetValue(combo, out var newStatus))
                existing.SetStockStatus(newStatus);
        }
    }

    public void EnsureAvailable()
    {
        if (StockStatus == StockStatus.OutOfStock)
            throw new ProductUnavailableException(Slug);
    }

    /// <summary>One-time backfill support (see BackfillProductVariantsCommand) — generates
    /// this product's variant grid from its current Sizes/Colors if it doesn't have one
    /// yet (true for any product saved before per-variant stock existed), everything
    /// defaulting to InStock since there's no prior per-combo data to preserve. A no-op
    /// if Variants is already populated or the product has no Sizes/Colors. Deliberately
    /// doesn't bump UpdatedAt — this isn't a real content change, just catching up
    /// existing data to a schema the owner hasn't touched yet.</summary>
    public void EnsureVariantsGenerated()
    {
        if (Variants.Count > 0) return;
        SyncVariants(null);
    }

    /// <summary>Variant-aware availability check for checkout — when this product has no
    /// Sizes/Colors (so no Variants either), falls back to the whole-product
    /// <see cref="EnsureAvailable"/>. Otherwise the picked (size, color) must match a
    /// tracked variant that isn't OutOfStock; an unmatched combo (shouldn't happen if the
    /// storefront only offers real combos, but a direct API call could try one) is treated
    /// as unavailable too, the safer default.</summary>
    public void EnsureVariantAvailable(string? size, string? color)
    {
        if (Variants.Count == 0)
        {
            EnsureAvailable();
            return;
        }

        var variant = Variants.Find(v => v.Size == size && v.Color == color);
        if (variant is null || variant.StockStatus == StockStatus.OutOfStock)
            throw new ProductVariantUnavailableException(Slug, size, color);
    }
}
