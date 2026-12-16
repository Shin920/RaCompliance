using Microsoft.EntityFrameworkCore;
using RaCompliance.Web.Models;

namespace RaCompliance.Web.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Material> Materials => Set<Material>();
}
