using DelightsBoutique.Domain.Entities;
using DelightsBoutique.Domain.Enums;
using DelightsBoutique.Domain.Exceptions;
using FluentAssertions;

namespace DelightsBoutique.UnitTests.Domain;

public class ProductTests
{
    [Fact]
    public void EnsureAvailable_WhenOutOfStock_ThrowsProductUnavailableException()
    {
        var product = Product.ForTesting("test-slug", StockStatus.OutOfStock);

        var act = product.EnsureAvailable;

        act.Should().Throw<ProductUnavailableException>()
            .Which.Slug.Should().Be("test-slug");
    }

    [Theory]
    [InlineData(StockStatus.InStock)]
    [InlineData(StockStatus.LowStock)]
    public void EnsureAvailable_WhenInStockOrLowStock_DoesNotThrow(StockStatus stockStatus)
    {
        var product = Product.ForTesting("test-slug", stockStatus);

        var act = product.EnsureAvailable;

        act.Should().NotThrow();
    }

    [Fact]
    public void Create_SetsAllFields()
    {
        var product = Product.Create(
            "rose-scarf", "Rose Scarf", "accessories", "A lovely scarf",
            retailPrice: 50m, wholesalePrice: 40m, wholesaleMoq: 10, compareAtPrice: 60m,
            tone: Tone.Rose, badge: Badge.New, stockStatus: StockStatus.InStock,
            sizes: ["S", "M"], colors: ["Red"], imageUrls: ["https://example.com/1.jpg"]);

        product.Slug.Should().Be("rose-scarf");
        product.Name.Should().Be("Rose Scarf");
        product.CategorySlug.Should().Be("accessories");
        product.RetailPrice.Should().Be(50m);
        product.WholesalePrice.Should().Be(40m);
        product.WholesaleMoq.Should().Be(10);
        product.CompareAtPrice.Should().Be(60m);
        product.Tone.Should().Be(Tone.Rose);
        product.Badge.Should().Be(Badge.New);
        product.StockStatus.Should().Be(StockStatus.InStock);
        product.Sizes.Should().Equal("S", "M");
        product.Colors.Should().Equal("Red");
        product.ImageUrls.Should().Equal("https://example.com/1.jpg");
        product.CreatedAt.Should().Be(product.UpdatedAt);
    }

    [Fact]
    public void Update_WithNonNullFields_OverwritesOnlyThoseFields()
    {
        var product = Product.Create("slug", "Original Name", "cat", "desc", 10m, null, null, null, Tone.Cream, null, StockStatus.InStock);

        product.Update(name: "New Name", retailPrice: 20m);

        product.Name.Should().Be("New Name");
        product.RetailPrice.Should().Be(20m);
        product.CategorySlug.Should().Be("cat"); // untouched field preserved
        product.Description.Should().Be("desc");
    }

    [Fact]
    public void Update_WithNullFields_LeavesExistingValuesUnchanged()
    {
        var product = Product.Create("slug", "Name", "cat", "desc", 10m, wholesalePrice: 8m, wholesaleMoq: 5, compareAtPrice: 15m,
            tone: Tone.Gold, badge: Badge.BestSeller, stockStatus: StockStatus.LowStock);

        // Calling Update with everything omitted/null must be a true no-op on every field —
        // this is the test that proves the documented PATCH limitation (can't clear a
        // nullable field back to null) rather than just asserting it in a comment.
        product.Update();

        product.WholesalePrice.Should().Be(8m);
        product.WholesaleMoq.Should().Be(5);
        product.CompareAtPrice.Should().Be(15m);
        product.Badge.Should().Be(Badge.BestSeller);
        product.Tone.Should().Be(Tone.Gold);
        product.StockStatus.Should().Be(StockStatus.LowStock);
    }

    [Fact]
    public void Update_AlwaysBumpsUpdatedAt()
    {
        var product = Product.Create("slug", "Name", "cat", "desc", 10m, null, null, null, Tone.Cream, null, StockStatus.InStock);
        var originalUpdatedAt = product.UpdatedAt;

        Thread.Sleep(5);
        product.Update(name: "New Name");

        product.UpdatedAt.Should().BeAfter(originalUpdatedAt);
    }

    [Fact]
    public void Create_WithSizesAndColors_GeneratesFullVariantGrid()
    {
        var product = Product.Create("slug", "Name", "cat", "desc", 10m, null, null, null, Tone.Cream, null, StockStatus.InStock,
            sizes: ["S", "M"], colors: ["Red", "Black"]);

        product.Variants.Should().HaveCount(4);
        product.Variants.Should().OnlyContain(v => v.StockStatus == StockStatus.InStock);
        product.Variants.Select(v => (v.Size, v.Color)).Should().BeEquivalentTo(
            new[] { ("S", "Red"), ("S", "Black"), ("M", "Red"), ("M", "Black") });
    }

    [Fact]
    public void Create_WithOnlySizes_GeneratesOneVariantPerSizeWithNullColor()
    {
        var product = Product.Create("slug", "Name", "cat", "desc", 10m, null, null, null, Tone.Cream, null, StockStatus.InStock,
            sizes: ["S", "M", "L"]);

        product.Variants.Should().HaveCount(3);
        product.Variants.Should().OnlyContain(v => v.Color == null);
        product.Variants.Select(v => v.Size).Should().BeEquivalentTo(["S", "M", "L"]);
    }

    [Fact]
    public void Create_WithNoSizesOrColors_HasNoVariants()
    {
        var product = Product.Create("slug", "Name", "cat", "desc", 10m, null, null, null, Tone.Cream, null, StockStatus.InStock);

        product.Variants.Should().BeEmpty();
    }

    [Fact]
    public void Create_WithVariantStockOverride_AppliesItToTheMatchingCombo()
    {
        var product = Product.Create("slug", "Name", "cat", "desc", 10m, null, null, null, Tone.Cream, null, StockStatus.InStock,
            sizes: ["S", "M"], colors: ["Red"],
            variantStock: [("M", "Red", StockStatus.OutOfStock)]);

        product.Variants.Single(v => v.Size == "S").StockStatus.Should().Be(StockStatus.InStock);
        product.Variants.Single(v => v.Size == "M").StockStatus.Should().Be(StockStatus.OutOfStock);
    }

    [Fact]
    public void Update_AddingAColor_AddsNewVariantsAsInStockAndKeepsExistingStatus()
    {
        var product = Product.Create("slug", "Name", "cat", "desc", 10m, null, null, null, Tone.Cream, null, StockStatus.InStock,
            sizes: ["S"], colors: ["Red"],
            variantStock: [("S", "Red", StockStatus.LowStock)]);

        product.Update(colors: ["Red", "Black"]);

        product.Variants.Should().HaveCount(2);
        product.Variants.Single(v => v.Color == "Red").StockStatus.Should().Be(StockStatus.LowStock); // preserved
        product.Variants.Single(v => v.Color == "Black").StockStatus.Should().Be(StockStatus.InStock); // new default
    }

    [Fact]
    public void Update_RemovingASize_DropsItsVariants()
    {
        var product = Product.Create("slug", "Name", "cat", "desc", 10m, null, null, null, Tone.Cream, null, StockStatus.InStock,
            sizes: ["S", "M"], colors: ["Red"]);

        product.Update(sizes: ["S"]);

        product.Variants.Should().ContainSingle();
        product.Variants[0].Size.Should().Be("S");
    }

    [Fact]
    public void Update_ClearingSizesAndColors_ClearsVariants()
    {
        var product = Product.Create("slug", "Name", "cat", "desc", 10m, null, null, null, Tone.Cream, null, StockStatus.InStock,
            sizes: ["S"], colors: ["Red"]);

        product.Update(sizes: [], colors: []);

        product.Variants.Should().BeEmpty();
    }

    [Fact]
    public void Update_WithVariantStockOverride_UpdatesExistingVariantInPlace()
    {
        var product = Product.Create("slug", "Name", "cat", "desc", 10m, null, null, null, Tone.Cream, null, StockStatus.InStock,
            sizes: ["S", "M"], colors: ["Red"]);
        var sVariantId = product.Variants.Single(v => v.Size == "S").Id;

        product.Update(variantStock: [("S", "Red", StockStatus.OutOfStock)]);

        var sVariant = product.Variants.Single(v => v.Size == "S");
        sVariant.Id.Should().Be(sVariantId); // same row updated in place, not replaced
        sVariant.StockStatus.Should().Be(StockStatus.OutOfStock);
        product.Variants.Single(v => v.Size == "M").StockStatus.Should().Be(StockStatus.InStock); // untouched
    }

    [Fact]
    public void EnsureVariantAvailable_NoVariants_FallsBackToProductLevelStockStatus()
    {
        var product = Product.Create("slug", "Name", "cat", "desc", 10m, null, null, null, Tone.Cream, null, StockStatus.OutOfStock);

        var act = () => product.EnsureVariantAvailable(null, null);

        act.Should().Throw<ProductUnavailableException>();
    }

    [Fact]
    public void EnsureVariantAvailable_OutOfStockCombo_ThrowsProductVariantUnavailableException()
    {
        var product = Product.Create("slug", "Name", "cat", "desc", 10m, null, null, null, Tone.Cream, null, StockStatus.InStock,
            sizes: ["S", "M"], colors: ["Red"],
            variantStock: [("S", "Red", StockStatus.OutOfStock)]);

        var act = () => product.EnsureVariantAvailable("S", "Red");

        act.Should().Throw<ProductVariantUnavailableException>()
            .Which.Message.Should().Contain("S / Red");
    }

    [Fact]
    public void EnsureVariantAvailable_InStockCombo_DoesNotThrow()
    {
        var product = Product.Create("slug", "Name", "cat", "desc", 10m, null, null, null, Tone.Cream, null, StockStatus.InStock,
            sizes: ["S", "M"], colors: ["Red"]);

        var act = () => product.EnsureVariantAvailable("M", "Red");

        act.Should().NotThrow();
    }

    [Fact]
    public void EnsureVariantAvailable_ComboThatDoesNotExist_Throws()
    {
        var product = Product.Create("slug", "Name", "cat", "desc", 10m, null, null, null, Tone.Cream, null, StockStatus.InStock,
            sizes: ["S"], colors: ["Red"]);

        var act = () => product.EnsureVariantAvailable("XL", "Red");

        act.Should().Throw<ProductVariantUnavailableException>();
    }

    [Fact]
    public void EnsureVariantsGenerated_NoSizesOrColors_DoesNothing()
    {
        var product = Product.Create("slug", "Name", "cat", "desc", 10m, null, null, null, Tone.Cream, null, StockStatus.InStock);

        product.EnsureVariantsGenerated();

        product.Variants.Should().BeEmpty();
    }

    [Fact]
    public void EnsureVariantsGenerated_AlreadyHasVariants_IsNoOp()
    {
        var product = Product.Create("slug", "Name", "cat", "desc", 10m, null, null, null, Tone.Cream, null, StockStatus.InStock,
            sizes: ["S", "M"], colors: ["Red"],
            variantStock: [("S", "Red", StockStatus.OutOfStock)]);
        var sVariantId = product.Variants.Single(v => v.Size == "S").Id;
        var updatedAtBefore = product.UpdatedAt;

        product.EnsureVariantsGenerated();

        product.Variants.Should().HaveCount(2);
        product.Variants.Single(v => v.Size == "S").Id.Should().Be(sVariantId);
        product.Variants.Single(v => v.Size == "S").StockStatus.Should().Be(StockStatus.OutOfStock);
        product.UpdatedAt.Should().Be(updatedAtBefore);
    }

    [Fact]
    public void EnsureVariantsGenerated_SizesAndColorsButNoVariants_GeneratesFullGridAsInStock()
    {
        var product = Product.Create("slug", "Name", "cat", "desc", 10m, null, null, null, Tone.Cream, null, StockStatus.InStock,
            sizes: ["S", "M"], colors: ["Red", "Blue"]);
        product.Variants.Clear(); // simulate a product saved before per-variant stock existed
        var updatedAtBefore = product.UpdatedAt;

        product.EnsureVariantsGenerated();

        product.Variants.Should().HaveCount(4);
        product.Variants.Should().OnlyContain(v => v.StockStatus == StockStatus.InStock);
        product.UpdatedAt.Should().Be(updatedAtBefore);
    }
}
