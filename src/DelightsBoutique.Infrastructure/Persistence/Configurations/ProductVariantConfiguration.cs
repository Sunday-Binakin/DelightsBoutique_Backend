using DelightsBoutique.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DelightsBoutique.Infrastructure.Persistence.Configurations;

public class ProductVariantConfiguration : IEntityTypeConfiguration<ProductVariant>
{
    public void Configure(EntityTypeBuilder<ProductVariant> builder)
    {
        builder.HasKey(v => v.Id);

        // Defense-in-depth against Product.SyncVariants ever inserting the same combo
        // twice — Size/Color null means "this product doesn't vary along that axis"
        // (see Product.SyncVariants), and only ever both-null when the product has no
        // variants at all, in which case no rows exist here to begin with.
        builder.HasIndex(v => new { v.ProductId, v.Size, v.Color }).IsUnique();
    }
}
