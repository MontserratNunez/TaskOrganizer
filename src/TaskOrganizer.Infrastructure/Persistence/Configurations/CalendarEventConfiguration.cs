using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TaskOrganizer.Domain.Calendar;
using TaskOrganizer.Infrastructure.Persistence.Converters;

namespace TaskOrganizer.Infrastructure.Persistence.Configurations;

internal sealed class CalendarEventConfiguration : IEntityTypeConfiguration<CalendarEvent>
{
    public const string LinkedNoteIdsField = "_linkedNoteIds";

    public void Configure(EntityTypeBuilder<CalendarEvent> builder)
    {
        builder.ToTable("CalendarEvents");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.Title).HasMaxLength(CalendarEvent.MaxTitleLength).IsRequired();
        builder.Property(e => e.Description).HasMaxLength(CalendarEvent.MaxDescriptionLength);
        builder.Property(e => e.TimeZoneId).HasMaxLength(100).IsRequired();

        // La regla es un value object: se guarda como JSON en una columna que es NULL en eventos únicos.
        builder.Property(e => e.Recurrence)
            .HasConversion(JsonConverters.Recurrence())
            .HasColumnName("Recurrence");

        // Las notas asociadas viven en una columna JSON; al borrar una nota se desvinculan desde la aplicación.
        builder.Ignore(e => e.LinkedNoteIds);
        builder.Property<List<Guid>>(LinkedNoteIdsField)
            .HasColumnName("LinkedNoteIds")
            .HasConversion(JsonConverters.GuidList(), JsonConverters.GuidListComparer())
            .IsRequired();

        builder.Ignore(e => e.Duration);

        builder.HasMany(e => e.Overrides)
            .WithOne()
            .HasForeignKey(o => o.EventId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(e => e.Overrides)
            .HasField("_overrides")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(e => e.Start);
        builder.HasIndex(e => e.Recurrence);
    }
}
