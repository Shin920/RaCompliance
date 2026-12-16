using Microsoft.EntityFrameworkCore;
using RaCompliance.Web.Models;

namespace RaCompliance.Web.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Country> Countries => Set<Country>();
    public DbSet<Ingredient> Ingredients => Set<Ingredient>();
    public DbSet<Material> Materials => Set<Material>();
    public DbSet<MaterialIngredient> MaterialIngredients => Set<MaterialIngredient>();
    public DbSet<RegulationRule> RegulationRules => Set<RegulationRule>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Country>().HasIndex(x => x.Code).IsUnique();
        b.Entity<Country>().HasData(
            new Country { Id = 1, Code = "KR", Name = "한국", SortOrder = 1 },
            new Country { Id = 2, Code = "US", Name = "미국", SortOrder = 2 },
            new Country { Id = 3, Code = "JP", Name = "일본", SortOrder = 3 },
            new Country { Id = 4, Code = "EU", Name = "EU", SortOrder = 4 },
            new Country { Id = 5, Code = "ASEAN", Name = "ASEAN", SortOrder = 5 });

        b.Entity<Material>().HasIndex(x => x.Code).IsUnique();
        b.Entity<Ingredient>().HasIndex(x => x.CasNo).IsUnique();   // CAS 미입력(null)은 여러 건 허용
        b.Entity<Ingredient>().HasIndex(x => x.InciName);

        b.Entity<MaterialIngredient>().Property(x => x.ContentPercent).HasPrecision(9, 5);
        b.Entity<MaterialIngredient>().HasIndex(x => new { x.MaterialId, x.IngredientId }).IsUnique();
        b.Entity<MaterialIngredient>()
            .HasOne(x => x.Material).WithMany(m => m.Ingredients)
            .HasForeignKey(x => x.MaterialId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<MaterialIngredient>()
            .HasOne(x => x.Ingredient).WithMany(i => i.MaterialIngredients)
            .HasForeignKey(x => x.IngredientId).OnDelete(DeleteBehavior.Restrict);

        b.Entity<RegulationRule>().Property(x => x.MaxPercent).HasPrecision(9, 5);
        b.Entity<RegulationRule>().Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
        b.Entity<RegulationRule>().Property(x => x.Scope).HasConversion<string>().HasMaxLength(20);
        b.Entity<RegulationRule>()
            .HasOne(x => x.Country).WithMany(c => c.Rules)
            .HasForeignKey(x => x.CountryId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<RegulationRule>()
            .HasOne(x => x.Ingredient).WithMany(i => i.Rules)
            .HasForeignKey(x => x.IngredientId).OnDelete(DeleteBehavior.Restrict);
    }
}
