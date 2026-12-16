using Microsoft.EntityFrameworkCore;

namespace AgroResearch.Models;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Field> Fields => Set<Field>();
    public DbSet<Crop> Crops => Set<Crop>();
    public DbSet<Variety> Varieties => Set<Variety>();
    public DbSet<Experiment> Experiments => Set<Experiment>();
    public DbSet<Observation> Observations => Set<Observation>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<User>().HasIndex(x => x.Username).IsUnique();
        model.Entity<Crop>().HasIndex(x => x.Name).IsUnique();
        model.Entity<Variety>().HasIndex(x => new { x.CropId, x.Name }).IsUnique();

        model.Entity<Variety>().HasOne(x => x.Crop).WithMany().HasForeignKey(x => x.CropId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<Experiment>().HasOne(x => x.Field).WithMany().HasForeignKey(x => x.FieldId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<Experiment>().HasOne(x => x.Variety).WithMany().HasForeignKey(x => x.VarietyId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<Experiment>().HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<Observation>().HasOne(x => x.Experiment).WithMany().HasForeignKey(x => x.ExperimentId).OnDelete(DeleteBehavior.Cascade);
        model.Entity<Field>().Property(x => x.Geometry).HasColumnType("json");

        var decimalProperties = model.Model.GetEntityTypes().SelectMany(t => t.GetProperties())
            .Where(p => p.ClrType == typeof(decimal) || p.ClrType == typeof(decimal?));
        foreach (var property in decimalProperties)
        {
            property.SetPrecision(12);
            property.SetScale(4);
        }
    }
}
