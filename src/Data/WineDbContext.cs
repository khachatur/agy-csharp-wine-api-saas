using Microsoft.EntityFrameworkCore;

namespace WineApi.Data;

public class WineDbContext(DbContextOptions<WineDbContext> options) : DbContext(options)
{
    public DbSet<Wine> Wines => Set<Wine>();
    public DbSet<ApiKey> ApiKeys => Set<ApiKey>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Wine>(entity =>
        {
            entity.HasKey(w => w.Id);
            entity.Property(w => w.Id).ValueGeneratedNever();
            entity.Property(w => w.Name).IsRequired().HasMaxLength(256);
            entity.Property(w => w.Grape).HasMaxLength(128);
            entity.Property(w => w.Region).IsRequired().HasMaxLength(256);
            entity.Property(w => w.Variety).IsRequired().HasMaxLength(100);
            entity.Property(w => w.Rating).IsRequired();
            entity.Property(w => w.Notes);

            entity.HasIndex(w => w.Region);
            entity.HasIndex(w => w.Variety);
            entity.HasIndex(w => w.Rating);
        });

        modelBuilder.Entity<ApiKey>(entity =>
        {
            entity.HasKey(k => k.Id);
            entity.Property(k => k.Email).IsRequired().HasMaxLength(320);
            entity.Property(k => k.KeyHash).IsRequired().HasMaxLength(64).IsUnicode(false);
            entity.Property(k => k.Tier)
                .IsRequired()
                .HasConversion<string>()
                .HasMaxLength(16);
            entity.Property(k => k.CreatedAt).IsRequired();

            entity.HasIndex(k => k.Email).IsUnique();
            entity.HasIndex(k => k.KeyHash).IsUnique();
        });
    }
}
