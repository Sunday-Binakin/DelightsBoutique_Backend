using DelightsBoutique.Domain.Enums;

namespace DelightsBoutique.Application.Products.Dtos;

/// <summary>Both an output shape (one row of a product's Size &times; Color stock grid)
/// and the admin's input shape for setting a cell — null Size or Color means the product
/// doesn't vary along that axis.</summary>
public record ProductVariantDto(string? Size, string? Color, StockStatus StockStatus);
