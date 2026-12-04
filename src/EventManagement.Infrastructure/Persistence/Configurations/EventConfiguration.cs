using EventManagement.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventManagement.Infrastructure.Persistence.Configurations;

public class EventConfiguration : IEntityTypeConfiguration<Event>
{
    public void Configure(EntityTypeBuilder<Event> b)
    {
        b.ToTable("Events");
        b.HasKey(e => e.Id);

        b.Property(e => e.Title).HasMaxLength(200).IsRequired();
        b.Property(e => e.Description).HasMaxLength(4000);
        b.Property(e => e.Venue).HasMaxLength(200).IsRequired();
        b.Property(e => e.Category).HasConversion<string>().HasMaxLength(30);
        b.Property(e => e.Status).HasConversion<string>().HasMaxLength(30);
        b.Property(e => e.OrganiserId).HasMaxLength(450).IsRequired();
        b.Property(e => e.Version).IsConcurrencyToken();

        b.HasIndex(e => new { e.Status, e.StartUtc });
        b.HasIndex(e => e.OrganiserId);

        b.HasOne<ApplicationUser>().WithMany()
            .HasForeignKey(e => e.OrganiserId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasMany(e => e.Bookings).WithOne(x => x.Event)
            .HasForeignKey(x => x.EventId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
