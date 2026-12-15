using DelightsBoutique.Application.Common;
using DelightsBoutique.Application.Products.Dtos;
using MediatR;

namespace DelightsBoutique.Application.Products.Commands;

/// <summary>One-time maintenance operation (see docs/BUILD_SPEC or the admin runbook) for
/// catching up products that existed before per-variant stock shipped: generates a
/// product's Size &times; Color variant grid, defaulting every combo to InStock, for any
/// product that has Sizes/Colors but no Variants yet. Safe to call more than once — a
/// product that already has Variants (whether backfilled before, or saved normally through
/// the admin form since) is left untouched.</summary>
public record BackfillProductVariantsCommand : IRequest<BackfillProductVariantsResultDto>, IAuditableCommand
{
    public string DescribeAction() => "Backfilled product variant stock";
}
