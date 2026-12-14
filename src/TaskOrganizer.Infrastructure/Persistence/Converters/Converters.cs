using System.Text.Json;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using TaskOrganizer.Domain.Calendar.Recurrence;

namespace TaskOrganizer.Infrastructure.Persistence.Converters;

/// <summary>Guarda instantes como ticks UTC: ordenables y comparables en SQL.</summary>
internal sealed class DateTimeOffsetToUtcTicksConverter()
    : ValueConverter<DateTimeOffset, long>(v => v.UtcTicks, v => new DateTimeOffset(v, TimeSpan.Zero));

internal sealed class NullableDateTimeOffsetToUtcTicksConverter()
    : ValueConverter<DateTimeOffset?, long?>(
        v => v == null ? null : v.Value.UtcTicks,
        v => v == null ? null : new DateTimeOffset(v.Value, TimeSpan.Zero));

internal static class JsonConverters
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.General);

    public static ValueConverter<RecurrenceRule?, string> Recurrence() =>
        new(
            rule => JsonSerializer.Serialize(rule!, Options),
            json => JsonSerializer.Deserialize<RecurrenceRule>(json, Options)!);

    public static ValueConverter<List<Guid>, string> GuidList() =>
        new(
            ids => JsonSerializer.Serialize(ids, Options),
            json => JsonSerializer.Deserialize<List<Guid>>(json, Options) ?? new List<Guid>());

    public static ValueConverter<IReadOnlyList<Guid>?, string> GuidReadOnlyList() =>
        new(
            ids => JsonSerializer.Serialize(ids!, Options),
            json => (IReadOnlyList<Guid>)(JsonSerializer.Deserialize<List<Guid>>(json, Options) ?? new List<Guid>()));

    public static ValueComparer<List<Guid>> GuidListComparer() =>
        new(
            (a, b) => (a == null && b == null) || (a != null && b != null && a.SequenceEqual(b)),
            v => v.Aggregate(0, (hash, id) => HashCode.Combine(hash, id)),
            v => v.ToList());

    public static ValueComparer<IReadOnlyList<Guid>?> GuidReadOnlyListComparer() =>
        new(
            (a, b) => (a == null && b == null) || (a != null && b != null && a.SequenceEqual(b)),
            v => v!.Aggregate(0, (hash, id) => HashCode.Combine(hash, id)),
            v => (IReadOnlyList<Guid>)v!.ToList());
}
