using DelightsBoutique.Application.Abstractions;
using DelightsBoutique.Application.Products.Dtos;
using MediatR;

namespace DelightsBoutique.Application.Products.Commands;

public class BackfillProductVariantsCommandHandler(IProductRepository products)
    : IRequestHandler<BackfillProductVariantsCommand, BackfillProductVariantsResultDto>
{
    public async Task<BackfillProductVariantsResultDto> Handle(BackfillProductVariantsCommand request, CancellationToken ct)
    {
        var all = await products.GetAllEntitiesAsync(ct);
        var backfilled = new List<string>();

        foreach (var product in all)
        {
            if (product.Variants.Count > 0) continue; // already has a grid — normal save or an earlier backfill

            product.EnsureVariantsGenerated();
            if (product.Variants.Count == 0) continue; // no Sizes/Colors — nothing to generate for this one

            await products.UpdateAsync(product, ct);
            backfilled.Add(product.Slug);
        }

        return new BackfillProductVariantsResultDto(all.Count, backfilled);
    }
}
