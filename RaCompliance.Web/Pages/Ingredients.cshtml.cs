using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using RaCompliance.Web.Data;
using RaCompliance.Web.Models;

namespace RaCompliance.Web.Pages;

public class IngredientsModel(AppDbContext db) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public string? Q { get; set; }

    public List<Row> Items { get; private set; } = [];

    public record Row(int Id, string InciName, string? KoreanName, string? CasNo, int MaterialCount, int RuleCount);

    public class NewIngredient
    {
        [Required(ErrorMessage = "INCI 명을 입력하세요."), MaxLength(300)]
        public string InciName { get; set; } = "";
        [MaxLength(200)] public string? KoreanName { get; set; }
        [MaxLength(50)] public string? CasNo { get; set; }
    }

    public async Task OnGetAsync()
    {
        var query = db.Ingredients.AsQueryable();
        if (!string.IsNullOrWhiteSpace(Q))
        {
            var q = Q.Trim();
            query = query.Where(i => i.InciName.Contains(q) ||
                                     (i.KoreanName != null && i.KoreanName.Contains(q)) ||
                                     (i.CasNo != null && i.CasNo.Contains(q)));
        }

        Items = await query
            .OrderBy(i => i.InciName)
            .Select(i => new Row(i.Id, i.InciName, i.KoreanName, i.CasNo,
                                 i.MaterialIngredients.Count, i.Rules.Count(r => r.IsActive)))
            .ToListAsync();
    }

    public async Task<IActionResult> OnPostAddAsync(NewIngredient input)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = string.Join(" ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
            return RedirectToPage();
        }

        var inci = input.InciName.Trim();
        var cas = string.IsNullOrWhiteSpace(input.CasNo) ? null : input.CasNo.Trim();

        if (cas != null && await db.Ingredients.AnyAsync(i => i.CasNo == cas))
        {
            TempData["Error"] = $"CAS No. {cas} 성분이 이미 등록되어 있습니다.";
            return RedirectToPage();
        }
        if (cas == null && await db.Ingredients.AnyAsync(i => i.InciName == inci))
        {
            TempData["Error"] = $"INCI 명 '{inci}' 성분이 이미 등록되어 있습니다.";
            return RedirectToPage();
        }

        db.Ingredients.Add(new Ingredient
        {
            InciName = inci,
            KoreanName = input.KoreanName?.Trim(),
            CasNo = cas,
            CreatedAt = DateTime.Now
        });
        await db.SaveChangesAsync();

        TempData["Msg"] = $"성분 '{inci}'을(를) 등록했습니다.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        var item = await db.Ingredients
            .Include(i => i.MaterialIngredients).Include(i => i.Rules)
            .FirstOrDefaultAsync(i => i.Id == id);
        if (item is null) return RedirectToPage();

        if (item.MaterialIngredients.Count > 0 || item.Rules.Count > 0)
        {
            TempData["Error"] = $"'{item.InciName}'은(는) 원료 {item.MaterialIngredients.Count}건, 규제 기준 {item.Rules.Count}건에서 사용 중이라 삭제할 수 없습니다.";
            return RedirectToPage();
        }

        db.Ingredients.Remove(item);
        await db.SaveChangesAsync();
        TempData["Msg"] = $"성분 '{item.InciName}'을(를) 삭제했습니다.";
        return RedirectToPage();
    }
}
