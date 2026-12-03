using Taffy.Application.Abstractions.Messaging;
using Taffy.Application.Abstractions.Persistence;
using Taffy.Application.Abstractions.Services;
using Taffy.Application.Common;
using Taffy.Application.Features.Menu;
using Taffy.Domain.Common;
using Taffy.Domain.Entities;
using Taffy.Domain.Errors;

namespace Taffy.Application.Features.Products;

// CRUD de categorías del menú (solo Admin).

public sealed record UpsertCategoryRequest(string Name, string Icon, int SortOrder);

internal static class CategoryRules
{
    /// <summary>Íconos ilustrados disponibles en la web.</summary>
    public static readonly HashSet<string> Icons = ["combo", "burger", "hotdog", "empanada", "patacon", "share", "drink", "snack", "candy"];

    public static IEnumerable<Error> Validate(UpsertCategoryRequest r)
    {
        foreach (var e in Rules.Required(r.Name, "name", 80)) { yield return e; }

        if (!Icons.Contains(r.Icon ?? string.Empty))
        {
            yield return DomainErrors.Category.InvalidIcon;
        }

        if (r.SortOrder is < 0 or > 1000)
        {
            yield return Error.Validation("sortOrder", "El orden debe estar entre 0 y 1000.");
        }
    }
}

public sealed record CreateCategoryCommand(UpsertCategoryRequest Data) : ICommand<CategoryDto>;

internal sealed class CreateCategoryValidator : IValidator<CreateCategoryCommand>
{
    public IEnumerable<Error> Validate(CreateCategoryCommand r) => CategoryRules.Validate(r.Data);
}

internal sealed class CreateCategoryHandler(ICategoryRepository categories, IUnitOfWork uow)
    : IRequestHandler<CreateCategoryCommand, CategoryDto>
{
    public async Task<Result<CategoryDto>> Handle(CreateCategoryCommand request, CancellationToken cancellationToken)
    {
        var slug = Slug.From(request.Data.Name);
        if (await categories.SlugExistsAsync(slug, null, cancellationToken))
        {
            return DomainErrors.Category.NameInUse;
        }

        var category = new Category(request.Data.Name, slug, request.Data.Icon, request.Data.SortOrder);
        categories.Add(category);
        await uow.SaveChangesAsync(cancellationToken);
        return category.ToDto();
    }
}

public sealed record UpdateCategoryCommand(Guid Id, UpsertCategoryRequest Data) : ICommand<CategoryDto>;

internal sealed class UpdateCategoryValidator : IValidator<UpdateCategoryCommand>
{
    public IEnumerable<Error> Validate(UpdateCategoryCommand r) => CategoryRules.Validate(r.Data);
}

internal sealed class UpdateCategoryHandler(ICategoryRepository categories, IUnitOfWork uow)
    : IRequestHandler<UpdateCategoryCommand, CategoryDto>
{
    public async Task<Result<CategoryDto>> Handle(UpdateCategoryCommand request, CancellationToken cancellationToken)
    {
        if (await categories.GetByIdAsync(request.Id, cancellationToken) is not { } category)
        {
            return DomainErrors.Category.NotFound;
        }

        var slug = Slug.From(request.Data.Name);
        if (await categories.SlugExistsAsync(slug, category.Id, cancellationToken))
        {
            return DomainErrors.Category.NameInUse;
        }

        category.Update(request.Data.Name, slug, request.Data.Icon, request.Data.SortOrder);
        await uow.SaveChangesAsync(cancellationToken);
        return category.ToDto();
    }
}

public sealed record DeleteCategoryCommand(Guid Id) : ICommand<Unit>;

internal sealed class DeleteCategoryHandler(ICategoryRepository categories, IClock clock, IUnitOfWork uow)
    : IRequestHandler<DeleteCategoryCommand, Unit>
{
    public async Task<Result<Unit>> Handle(DeleteCategoryCommand request, CancellationToken cancellationToken)
    {
        if (await categories.GetByIdAsync(request.Id, cancellationToken) is not { } category)
        {
            return DomainErrors.Category.NotFound;
        }

        if (await categories.HasProductsAsync(category.Id, cancellationToken))
        {
            return DomainErrors.Category.HasProducts;
        }

        category.Delete(clock.UtcNow);
        await uow.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}
