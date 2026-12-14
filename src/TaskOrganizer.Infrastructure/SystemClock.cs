using TaskOrganizer.Application.Abstractions;

namespace TaskOrganizer.Infrastructure;

public sealed class SystemClock(string? timeZoneId = null) : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;

    public string TimeZoneId { get; } = string.IsNullOrWhiteSpace(timeZoneId) ? TimeZoneInfo.Local.Id : timeZoneId;
}
