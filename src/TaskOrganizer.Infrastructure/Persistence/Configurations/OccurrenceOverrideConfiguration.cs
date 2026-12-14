using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TaskOrganizer.Domain.Calendar;
using TaskOrganizer.Infrastructure.Persistence.Converters;

namespace TaskOrganizer.Infrastructure.Persistence.Configurations;

internal sealed class OccurrenceOverrideConfiguration : IEntityTypeConfiguration<OccurrenceOverride>
{
    public void Configure(EntityTypeBuilder<OccurrenceOverride> builder)
    {
        builder.ToTable("OccurrenceOverrides");
        builder.HasKey(o => new { o.EventId, o.OriginalStart });

        builder.Property(o => o.Title).HasMaxLength(CalendarEvent.MaxTitleLength);
        builder.Property(o => o.Description).HasMaxLength(CalendarEvent.MaxDescriptionLength);
        builder.Property(o => o.LinkedNoteIds)
            .HasConversion(JsonConverters.GuidReadOnlyList(), JsonConverters.GuidReadOnlyListComparer());

        builder.HasIndex(o => o.Start);
    }
}
