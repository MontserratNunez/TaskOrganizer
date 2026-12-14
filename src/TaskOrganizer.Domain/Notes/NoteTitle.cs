using TaskOrganizer.Domain.Common;

namespace TaskOrganizer.Domain.Notes;

/// <summary>Título de nota: obligatorio, recortado, de 1 a 200 caracteres.</summary>
public sealed record NoteTitle
{
    public const int MaxLength = 200;

    private NoteTitle(string value) => Value = value;

    public string Value { get; }

    public static NoteTitle Create(string? value)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            throw new DomainException("El título es obligatorio.");
        }

        if (trimmed.Length > MaxLength)
        {
            throw new DomainException($"El título no puede superar {MaxLength} caracteres.");
        }

        return new NoteTitle(trimmed);
    }

    public override string ToString() => Value;
}
