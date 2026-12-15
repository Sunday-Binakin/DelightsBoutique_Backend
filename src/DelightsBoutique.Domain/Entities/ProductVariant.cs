using DelightsBoutique.Domain.Enums;

namespace DelightsBoutique.Domain.Entities;

/// <summary>
/// Stock status for one (Size, Color) combination of a product — null on either side
/// means that product doesn't vary along that axis (e.g. a product with Colors but no
/// Sizes has one variant per color, Size always null). Only exists at all for a product
/// that has at least one Size or Color; see <see cref="Product.SyncVariants"/>.
/// </summary>
public class ProductVariant
{
    public Guid Id { get; private set; }
    public Guid ProductId { get; private set; }
    public string? Size { get; private set; }
    public string? Color { get; private set; }
    public StockStatus StockStatus { get; private set; }

    protected ProductVariant() { }

    internal static ProductVariant Create(Guid productId, string? size, string? color, StockStatus stockStatus) => new()
    {
        Id = Guid.NewGuid(),
        ProductId = productId,
        Size = size,
        Color = color,
        StockStatus = stockStatus
    };

    internal void SetStockStatus(StockStatus stockStatus) => StockStatus = stockStatus;
}
