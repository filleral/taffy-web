using Taffy.Application.Abstractions.Messaging;
using Taffy.Application.Abstractions.Persistence;
using Taffy.Application.Abstractions.Security;
using Taffy.Application.Abstractions.Services;
using Taffy.Domain.Common;
using Taffy.Domain.Enums;
using Taffy.Domain.Errors;

namespace Taffy.Application.Features.Orders;

/// <summary>
/// Tarjeta de sellos digital. Se ACTIVA solo cuando el cliente sigue a @comidas_taffy en Instagram
/// y el negocio lo verifica. Desde la activación, cada pedido ENTREGADO de más de $30.000 suma un sello;
/// con 5 sellos el cliente gana una hamburguesa gratis. Máximo UN sello por día (hora de Colombia).
/// </summary>
public sealed record LoyaltyDto(
    string Status,
    string? Instagram,
    int Stamps,
    int StampsPerReward,
    int RewardsEarned,
    decimal MinimumPurchase,
    DateTimeOffset? ActivatedAt);

public static class LoyaltyRules
{
    public const int StampsPerReward = 5;
    public const decimal MinimumPurchase = 30000m;

    /// <summary>
    /// Regla anti-abuso: varios pedidos el mismo día cuentan como UN solo sello.
    /// Los días se calculan en la zona horaria del negocio.
    /// </summary>
    public static int CountStamps(IEnumerable<DateTimeOffset> qualifyingOrders, TimeZoneInfo zone) =>
        qualifyingOrders
            .Select(d => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(d, zone).DateTime))
            .Distinct()
            .Count();
}

public sealed record GetMyLoyaltyQuery : IQuery<LoyaltyDto>;

internal sealed class GetMyLoyaltyHandler(IOrderRepository orders, IUserRepository users, ICurrentUser currentUser, IBusinessSettings business)
    : IRequestHandler<GetMyLoyaltyQuery, LoyaltyDto>
{
    public async Task<Result<LoyaltyDto>> Handle(GetMyLoyaltyQuery request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId || await users.GetByIdAsync(userId, cancellationToken) is not { } user)
        {
            return DomainErrors.Auth.InvalidCredentials;
        }

        var qualifying = 0;
        if (user.LoyaltyStatus == LoyaltyStatus.Active && user.LoyaltyActivatedAt is { } since)
        {
            var dates = await orders.GetQualifyingOrderDatesAsync(userId, LoyaltyRules.MinimumPurchase, since, cancellationToken);
            qualifying = LoyaltyRules.CountStamps(dates, business.TimeZone);
        }

        return new LoyaltyDto(user.LoyaltyStatus.ToString(), user.InstagramHandle,
            qualifying % LoyaltyRules.StampsPerReward, LoyaltyRules.StampsPerReward,
            qualifying / LoyaltyRules.StampsPerReward, LoyaltyRules.MinimumPurchase, user.LoyaltyActivatedAt);
    }
}

/// <summary>El cliente registra su Instagram después de seguirnos.</summary>
public sealed record RequestLoyaltyCommand(string Instagram) : ICommand<Unit>;

internal sealed class RequestLoyaltyHandler(IUserRepository users, ICurrentUser currentUser, IUnitOfWork uow)
    : IRequestHandler<RequestLoyaltyCommand, Unit>
{
    public async Task<Result<Unit>> Handle(RequestLoyaltyCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId || await users.GetByIdAsync(userId, cancellationToken) is not { } user)
        {
            return DomainErrors.Auth.InvalidCredentials;
        }

        var result = user.RequestLoyalty(request.Instagram);
        if (result.IsFailure)
        {
            return result.Error;
        }

        await uow.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}

/// <summary>Admin: aprueba (ya verificó que nos sigue) o rechaza la tarjeta de sellos.</summary>
public sealed record ReviewLoyaltyCommand(Guid UserId, bool Approve) : ICommand<Unit>;

internal sealed class ReviewLoyaltyHandler(IUserRepository users, IClock clock, IUnitOfWork uow)
    : IRequestHandler<ReviewLoyaltyCommand, Unit>
{
    public async Task<Result<Unit>> Handle(ReviewLoyaltyCommand request, CancellationToken cancellationToken)
    {
        if (await users.GetByIdAsync(request.UserId, cancellationToken) is not { } user)
        {
            return Error.NotFound("User.NotFound", "El usuario no existe.");
        }

        if (request.Approve)
        {
            var result = user.ApproveLoyalty(clock.UtcNow);
            if (result.IsFailure)
            {
                return result.Error;
            }
        }
        else
        {
            user.RejectLoyalty();
        }

        await uow.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}
