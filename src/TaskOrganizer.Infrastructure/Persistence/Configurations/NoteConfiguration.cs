using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TaskOrganizer.Domain.Notes;

namespace TaskOrganizer.Infrastructure.Persistence.Configurations;

internal sealed class NoteConfiguration : IEntityTypeConfiguration<Note>
{
    public void Configure(EntityTypeBuilder<Note> builder)
    {
        builder.ToTable("Notes");
        builder.HasKey(n => n.Id);
        builder.Property(n => n.Id).ValueGeneratedNever();

        builder.Property(n => n.Title)
            .HasConversion(t => t.Value, v => NoteTitle.Create(v))
            .HasMaxLength(NoteTitle.MaxLength)
            .IsRequired();
        builder.Property(n => n.CreatedAt);
        builder.Property(n => n.Description).HasMaxLength(Note.MaxDescriptionLength);
        builder.Property(n => n.SortPosition).HasConversion(p => p.Value, v => new SortPosition(v));

        // Vista TODO: activas y pospuestas por grupo, ordenadas por posición.
        builder.HasIndex(n => new { n.Status, n.Priority, n.SortPosition });

        // Vista Historial: completadas, de la más reciente a la más antigua.
        builder.HasIndex(n => new { n.Status, n.CompletedAt }).IsDescending(false, true);
    }
}
