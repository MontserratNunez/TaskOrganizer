namespace TaskOrganizer.Application.Abstractions;

public interface IClock
{
    DateTimeOffset UtcNow { get; }

    /// <summary>Zona horaria en la que se interpretan los eventos nuevos y las semanas del calendario.</summary>
    string TimeZoneId { get; }
}
