using Microsoft.Extensions.Options;
using Taffy.Application.Abstractions.Services;

namespace Taffy.Infrastructure.Services;

internal sealed class SystemClock(TimeProvider timeProvider) : IClock
{
    public DateTimeOffset UtcNow => timeProvider.GetUtcNow();
}

public sealed class BusinessOptions
{
    public const string Section = "Business";

    public decimal DeliveryFee { get; init; } = 5000m;
    public string TimeZoneId { get; init; } = "America/Bogota";
}

internal sealed class BusinessSettings(IOptions<BusinessOptions> options) : IBusinessSettings
{
    public decimal DeliveryFee => options.Value.DeliveryFee;

    public TimeZoneInfo TimeZone { get; } = TimeZoneInfo.FindSystemTimeZoneById(options.Value.TimeZoneId);
}
