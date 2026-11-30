using DelightsBoutique.Application.Products.Dtos;
using MediatR;

namespace DelightsBoutique.Application.Products.Commands;

public record UploadedImageFile(string FileName, byte[] Bytes);

public record BulkMatchProductImagesCommand(List<UploadedImageFile> Files) : IRequest<BulkImageMatchResultDto>;
