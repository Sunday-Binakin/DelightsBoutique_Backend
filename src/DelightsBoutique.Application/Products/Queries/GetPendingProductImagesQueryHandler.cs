using DelightsBoutique.Application.Abstractions;
using DelightsBoutique.Application.Products.Dtos;
using MediatR;

namespace DelightsBoutique.Application.Products.Queries;

public class GetPendingProductImagesQueryHandler(IProductRepository products)
    : IRequestHandler<GetPendingProductImagesQuery, List<PendingProductDto>>
{
    public async Task<List<PendingProductDto>> Handle(GetPendingProductImagesQuery request, CancellationToken ct)
    {
        var pending = await products.GetEntitiesWithPendingImagesAsync(ct);
        return pending.Select(p => new PendingProductDto(p.Slug, p.PendingImageFileNames)).ToList();
    }
}
