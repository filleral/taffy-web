using Taffy.Application.Abstractions.Messaging;
using Taffy.Application.Abstractions.Persistence;
using Taffy.Application.Abstractions.Security;
using Taffy.Domain.Common;
using Taffy.Domain.Errors;

namespace Taffy.Application.Features.Orders;

/// <summary>
/// Tarjeta de sellos digital: cada pedido ENTREGADO de más de $30.000 suma un sello;
/// con 5 sellos el cliente gana una hamburguesa gratis.
/// </summary>
public sealed record LoyaltyDto(int Stamps, int StampsPerReward, int RewardsEarned, decimal MinimumPurchase);

public sealed record GetMyLoyaltyQuery : IQuery<LoyaltyDto>;

internal sealed class GetMyLoyaltyHandler(IOrderRepository orders, ICurrentUser currentUser)
    : IRequestHandler<GetMyLoyaltyQuery, LoyaltyDto>
{
    public const int StampsPerReward = 5;
    public const decimal MinimumPurchase = 30000m;

    public async Task<Result<LoyaltyDto>> Handle(GetMyLoyaltyQuery request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
        {
            return DomainErrors.Auth.InvalidCredentials;
        }

        var qualifying = await orders.CountDeliveredAboveAsync(userId, MinimumPurchase, cancellationToken);
        return new LoyaltyDto(qualifying % StampsPerReward, StampsPerReward, qualifying / StampsPerReward, MinimumPurchase);
    }
}
