using Taffy.Application.Abstractions.Messaging;
using Taffy.Application.Abstractions.Persistence;
using Taffy.Application.Abstractions.Services;
using Taffy.Domain.Common;

namespace Taffy.Application.Features.Dashboard;

public sealed record DailySalesDto(DateOnly Date, decimal Total, int Orders);

public sealed record TopProductDto(string Name, int Units, decimal Revenue);

public sealed record DashboardDto(
    decimal SalesToday,
    int OrdersToday,
    decimal AverageTicket,
    int PendingOrders,
    int ActiveCustomers,
    IReadOnlyList<DailySalesDto> Last7Days,
    IReadOnlyList<TopProductDto> TopProducts);

public sealed record GetDashboardQuery : IQuery<DashboardDto>;

internal sealed class GetDashboardHandler(IDashboardReadService reader, IClock clock)
    : IRequestHandler<GetDashboardQuery, DashboardDto>
{
    public async Task<Result<DashboardDto>> Handle(GetDashboardQuery request, CancellationToken cancellationToken) =>
        await reader.GetAsync(clock.UtcNow, cancellationToken);
}
