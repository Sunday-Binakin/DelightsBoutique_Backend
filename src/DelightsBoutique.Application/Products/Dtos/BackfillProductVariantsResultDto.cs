namespace DelightsBoutique.Application.Products.Dtos;

public record BackfillProductVariantsResultDto(int ProductsScanned, List<string> BackfilledSlugs);
