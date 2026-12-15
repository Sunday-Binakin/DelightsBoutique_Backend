using DelightsBoutique.Application.Abstractions;
using DelightsBoutique.Application.Products.Commands;
using DelightsBoutique.Domain.Entities;
using DelightsBoutique.Domain.Enums;
using FluentAssertions;
using Moq;

namespace DelightsBoutique.UnitTests.Application.Products;

public class BackfillProductVariantsCommandHandlerTests
{
    private readonly Mock<IProductRepository> _repository = new();

    private BackfillProductVariantsCommandHandler CreateHandler() => new(_repository.Object);

    private static Product WithSizesColorsButNoVariants(string slug)
    {
        var product = Product.Create(slug, "Name", "cat", "desc", 10m, null, null, null, Tone.Cream, null, StockStatus.InStock,
            sizes: ["S", "M"], colors: ["Red"]);
        product.Variants.Clear(); // simulate a product saved before per-variant stock existed
        return product;
    }

    [Fact]
    public async Task Handle_ProductWithSizesColorsButNoVariants_GeneratesGridAndSaves()
    {
        var product = WithSizesColorsButNoVariants("legacy-product");
        _repository.Setup(r => r.GetAllEntitiesAsync(It.IsAny<CancellationToken>())).ReturnsAsync([product]);

        var result = await CreateHandler().Handle(new BackfillProductVariantsCommand(), CancellationToken.None);

        result.ProductsScanned.Should().Be(1);
        result.BackfilledSlugs.Should().ContainSingle("legacy-product");
        product.Variants.Should().HaveCount(2);
        _repository.Verify(r => r.UpdateAsync(product, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_ProductAlreadyHasVariants_SkipsItWithoutSaving()
    {
        var product = Product.Create("already-done", "Name", "cat", "desc", 10m, null, null, null, Tone.Cream, null, StockStatus.InStock,
            sizes: ["S"], colors: ["Red"]);
        _repository.Setup(r => r.GetAllEntitiesAsync(It.IsAny<CancellationToken>())).ReturnsAsync([product]);

        var result = await CreateHandler().Handle(new BackfillProductVariantsCommand(), CancellationToken.None);

        result.ProductsScanned.Should().Be(1);
        result.BackfilledSlugs.Should().BeEmpty();
        _repository.Verify(r => r.UpdateAsync(It.IsAny<Product>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_ProductWithNoSizesOrColors_SkipsItWithoutSaving()
    {
        var product = Product.Create("plain-product", "Name", "cat", "desc", 10m, null, null, null, Tone.Cream, null, StockStatus.InStock);
        _repository.Setup(r => r.GetAllEntitiesAsync(It.IsAny<CancellationToken>())).ReturnsAsync([product]);

        var result = await CreateHandler().Handle(new BackfillProductVariantsCommand(), CancellationToken.None);

        result.ProductsScanned.Should().Be(1);
        result.BackfilledSlugs.Should().BeEmpty();
        _repository.Verify(r => r.UpdateAsync(It.IsAny<Product>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_MixOfProducts_OnlyBackfillsAndSavesTheOnesThatNeedIt()
    {
        var legacy = WithSizesColorsButNoVariants("legacy-product");
        var done = Product.Create("already-done", "Name", "cat", "desc", 10m, null, null, null, Tone.Cream, null, StockStatus.InStock,
            sizes: ["S"], colors: ["Red"]);
        var plain = Product.Create("plain-product", "Name", "cat", "desc", 10m, null, null, null, Tone.Cream, null, StockStatus.InStock);
        _repository.Setup(r => r.GetAllEntitiesAsync(It.IsAny<CancellationToken>())).ReturnsAsync([legacy, done, plain]);

        var result = await CreateHandler().Handle(new BackfillProductVariantsCommand(), CancellationToken.None);

        result.ProductsScanned.Should().Be(3);
        result.BackfilledSlugs.Should().ContainSingle("legacy-product");
        _repository.Verify(r => r.UpdateAsync(legacy, It.IsAny<CancellationToken>()), Times.Once);
        _repository.Verify(r => r.UpdateAsync(It.IsAny<Product>(), It.IsAny<CancellationToken>()), Times.Once);
    }
}
