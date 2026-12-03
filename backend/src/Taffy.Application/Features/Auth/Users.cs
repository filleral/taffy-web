using Taffy.Application.Abstractions.Messaging;
using Taffy.Application.Abstractions.Persistence;
using Taffy.Application.Abstractions.Security;
using Taffy.Application.Abstractions.Services;
using Taffy.Application.Common;
using Taffy.Domain.Common;
using Taffy.Domain.Enums;

namespace Taffy.Application.Features.Auth;

// Administración de usuarios (solo Admin).

public sealed record AdminUserDto(Guid Id, string FullName, string Email, string? Phone, string Role, bool IsActive,
    DateTimeOffset CreatedAt, DateTimeOffset? LastLoginAt, string? Instagram, string LoyaltyStatus);

public sealed record SearchUsersQuery(string? Term, bool PendingLoyalty = false, int Page = 1, int PageSize = 20) : IQuery<PagedResult<AdminUserDto>>;

internal sealed class SearchUsersValidator : IValidator<SearchUsersQuery>
{
    public IEnumerable<Error> Validate(SearchUsersQuery r) =>
        Rules.Paging(r.Page, r.PageSize).Concat(Rules.MaxLength(r.Term, "term", 100));
}

internal sealed class SearchUsersHandler(IUserRepository users) : IRequestHandler<SearchUsersQuery, PagedResult<AdminUserDto>>
{
    public async Task<Result<PagedResult<AdminUserDto>>> Handle(SearchUsersQuery request, CancellationToken cancellationToken)
    {
        var page = await users.SearchAsync(request.Term, request.PendingLoyalty, request.Page, request.PageSize, cancellationToken);
        return page.Map(u => new AdminUserDto(u.Id, u.FullName, u.Email, u.Phone, u.Role.ToString(), u.IsActive, u.CreatedAt,
            u.LastLoginAt, u.InstagramHandle, u.LoyaltyStatus.ToString()));
    }
}

public sealed record UpdateUserAccessCommand(Guid Id, UserRole Role, bool IsActive) : ICommand<Unit>;

internal sealed class UpdateUserAccessHandler(IUserRepository users, ICurrentUser currentUser, IClock clock, IUnitOfWork uow)
    : IRequestHandler<UpdateUserAccessCommand, Unit>
{
    public async Task<Result<Unit>> Handle(UpdateUserAccessCommand request, CancellationToken cancellationToken)
    {
        if (request.Id == currentUser.UserId)
        {
            return Error.Conflict("User.Self", "No puedes cambiar tu propio rol o estado.");
        }

        if (!Enum.IsDefined(request.Role))
        {
            return Error.Validation("role", "Rol inválido.");
        }

        var user = await users.GetByIdAsync(request.Id, cancellationToken);
        if (user is null)
        {
            return Error.NotFound("User.NotFound", "El usuario no existe.");
        }

        if (user.Role != request.Role)
        {
            user.ChangeRole(request.Role);
            user.RevokeAllTokens(clock.UtcNow, "Cambio de rol");
        }

        if (user.IsActive && !request.IsActive)
        {
            user.Deactivate();
            user.RevokeAllTokens(clock.UtcNow, "Desactivado");
        }
        else if (!user.IsActive && request.IsActive)
        {
            user.Activate();
        }

        await uow.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}
