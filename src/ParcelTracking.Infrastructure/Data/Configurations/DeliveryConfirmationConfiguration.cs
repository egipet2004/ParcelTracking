using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ParcelTracking.Domain.Entities;

public class DeliveryConfirmationConfiguration : IEntityTypeConfiguration<DeliveryConfirmation>
{
    public void Configure(EntityTypeBuilder<DeliveryConfirmation> builder)
    {
        builder.HasKey(dc => dc.Id);

        builder.Property(dc => dc.Id)
            .ValueGeneratedOnAdd();

        builder.HasIndex(dc => dc.ParcelId)
            .IsUnique();
    }
}