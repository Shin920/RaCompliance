using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using RaCompliance.Web.Data;
using RaCompliance.Web.Models;

namespace RaCompliance.Web.Pages;

public class IndexModel(AppDbContext db) : PageModel
{
    public int MaterialCount { get; private set; }
    public int IngredientCount { get; private set; }
    public int RuleCount { get; private set; }
    public int UpcomingRuleCount { get; private set; }
    public int NoCompositionCount { get; private set; }
    public int MissingContentCount { get; private set; }

    public List<CountryStat> Countries { get; private set; } = [];
    public List<RecentMaterial> Recent { get; private set; } = [];

    public record CountryStat(string Name, int Prohibited, int Restricted, int Conditional);
    public record RecentMaterial(int Id, string Code, string Name, string? Manufacturer, int IngredientCount, DateTime CreatedAt);

    public async Task OnGetAsync()
    {
        MaterialCount = await db.Materials.CountAsync();
        IngredientCount = await db.Ingredients.CountAsync();
        var inEffect = db.RegulationRules.Where(RegulationRule.InEffect(DateTime.Today));
        RuleCount = await inEffect.CountAsync();
        UpcomingRuleCount = await db.RegulationRules.CountAsync(r => r.IsActive) - RuleCount;
        NoCompositionCount = await db.Materials.CountAsync(m => !m.Ingredients.Any());
        MissingContentCount = await db.Materials.CountAsync(m => m.Ingredients.Any(i => i.ContentPercent == null));

        var countries = await db.Countries.OrderBy(c => c.SortOrder).ToListAsync();
        var rules = await inEffect
            .GroupBy(r => new { r.CountryId, r.Type })
            .Select(g => new { g.Key.CountryId, g.Key.Type, Count = g.Count() })
            .ToListAsync();

        Countries = countries.Select(c => new CountryStat(
            c.Name,
            rules.Where(r => r.CountryId == c.Id && r.Type == RuleType.Prohibited).Sum(r => r.Count),
            rules.Where(r => r.CountryId == c.Id && r.Type == RuleType.Restricted).Sum(r => r.Count),
            rules.Where(r => r.CountryId == c.Id && r.Type == RuleType.Conditional).Sum(r => r.Count)
        )).ToList();

        Recent = await db.Materials
            .OrderByDescending(m => m.Id)
            .Take(8)
            .Select(m => new RecentMaterial(m.Id, m.Code, m.Name, m.Manufacturer, m.Ingredients.Count, m.CreatedAt))
            .ToListAsync();
    }
}
