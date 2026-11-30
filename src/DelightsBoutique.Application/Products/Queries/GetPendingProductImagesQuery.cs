using DelightsBoutique.Application.Products.Dtos;
using MediatR;

namespace DelightsBoutique.Application.Products.Queries;

/// <summary>Every product still waiting on at least one bulk-CSV-named photo — surfaced
/// on the admin products list as a "Missing photo" badge, so a gap doesn't only show up
/// transiently in the bulk-upload page's own Step 2 results.</summary>
public record GetPendingProductImagesQuery : IRequest<List<PendingProductDto>>;
