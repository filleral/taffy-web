using Taffy.Application.Abstractions.Messaging;
using Taffy.Application.Abstractions.Persistence;
using Taffy.Application.Abstractions.Services;
using Taffy.Domain.Common;
using Taffy.Domain.Entities;
using Taffy.Domain.Errors;

namespace Taffy.Application.Features.Store;

// Fotos de los platos. Se guardan en la base de datos (Render gratis no tiene disco persistente)
// y se validan por su contenido real, no por la extensión.

public sealed record ProductImageDto(Guid Id, int SortOrder, int SizeBytes);

public sealed record UploadProductImageCommand(Guid ProductId, byte[] Data) : ICommand<ProductImageDto>;

internal sealed class UploadProductImageValidator : IValidator<UploadProductImageCommand>
{
    public IEnumerable<Error> Validate(UploadProductImageCommand r)
    {
        if (r.Data.Length == 0 || ImageFormat.Detect(r.Data) is null)
        {
            yield return StoreErrors.ImageInvalid;
        }
        else if (r.Data.Length > ProductImage.MaxBytes)
        {
            yield return StoreErrors.ImageTooBig;
        }
    }
}

internal sealed class UploadProductImageHandler(IProductRepository products, IProductImageRepository images, IClock clock, IUnitOfWork uow)
    : IRequestHandler<UploadProductImageCommand, ProductImageDto>
{
    public async Task<Result<ProductImageDto>> Handle(UploadProductImageCommand request, CancellationToken cancellationToken)
    {
        var product = await products.GetByIdAsync(request.ProductId, cancellationToken);
        if (product is null)
        {
            return DomainErrors.Product.NotFound;
        }

        var existing = await images.GetForProductAsync(product.Id, cancellationToken);
        if (existing.Count >= ProductImage.MaxPerProduct)
        {
            return StoreErrors.ImageLimit;
        }

        var contentType = ImageFormat.Detect(request.Data)!;
        var order = existing.Count == 0 ? 0 : existing.Max(i => i.SortOrder) + 1;
        var image = new ProductImage(product.Id, contentType, request.Data.Length, order, clock.UtcNow);
        images.Add(image, new ProductImageData(image.Id, request.Data));
        await uow.SaveChangesAsync(cancellationToken);
        return new ProductImageDto(image.Id, image.SortOrder, image.SizeBytes);
    }
}

public sealed record DeleteProductImageCommand(Guid ProductId, Guid ImageId) : ICommand<Unit>;

internal sealed class DeleteProductImageHandler(IProductImageRepository images, IUnitOfWork uow)
    : IRequestHandler<DeleteProductImageCommand, Unit>
{
    public async Task<Result<Unit>> Handle(DeleteProductImageCommand request, CancellationToken cancellationToken)
    {
        var all = await images.GetForProductAsync(request.ProductId, cancellationToken);
        var image = all.FirstOrDefault(i => i.Id == request.ImageId);
        if (image is null)
        {
            return StoreErrors.ImageNotFound;
        }

        images.Remove(image);
        var order = 0;
        foreach (var other in all.Where(i => i.Id != image.Id).OrderBy(i => i.SortOrder))
        {
            other.SetSortOrder(order++);
        }

        await uow.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}

/// <summary>Pone una foto como principal (la que se ve en la tarjeta del menú).</summary>
public sealed record SetMainProductImageCommand(Guid ProductId, Guid ImageId) : ICommand<Unit>;

internal sealed class SetMainProductImageHandler(IProductImageRepository images, IUnitOfWork uow)
    : IRequestHandler<SetMainProductImageCommand, Unit>
{
    public async Task<Result<Unit>> Handle(SetMainProductImageCommand request, CancellationToken cancellationToken)
    {
        var all = await images.GetForProductAsync(request.ProductId, cancellationToken);
        var main = all.FirstOrDefault(i => i.Id == request.ImageId);
        if (main is null)
        {
            return StoreErrors.ImageNotFound;
        }

        main.SetSortOrder(0);
        var order = 1;
        foreach (var other in all.Where(i => i.Id != main.Id).OrderBy(i => i.SortOrder))
        {
            other.SetSortOrder(order++);
        }

        await uow.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}

public sealed record ImageContent(byte[] Data, string ContentType);

public sealed record GetImageQuery(Guid Id) : IQuery<ImageContent>;

internal sealed class GetImageHandler(IProductImageRepository images) : IRequestHandler<GetImageQuery, ImageContent>
{
    public async Task<Result<ImageContent>> Handle(GetImageQuery request, CancellationToken cancellationToken)
    {
        var content = await images.GetContentAsync(request.Id, cancellationToken);
        return content is { } c ? new ImageContent(c.Data, c.ContentType) : StoreErrors.ImageNotFound;
    }
}
