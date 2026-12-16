using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using RaCompliance.Web.Data;
using RaCompliance.Web.Models;

namespace RaCompliance.Web.Pages;

public class RegulationsModel(AppDbContext db) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public int? C { get; set; }          // 국가 필터

    [BindProperty(SupportsGet = true)]
    public string? Q { get; set; }       // 성분 검색

    public List<Country> Countries { get; private set; } = [];
    public List<SelectListItem> IngredientOptions { get; private set; } = [];
    public List<RegulationRule> Items { get; private set; } = [];

    public class NewRule
    {
        [Range(1, int.MaxValue, ErrorMessage = "국가를 선택하세요.")]
        public int CountryId { get; set; }

        [Range(1, int.MaxValue, ErrorMessage = "성분을 선택하세요.")]
        public int IngredientId { get; set; }

        public RuleType Type { get; set; }

        [Range(0, 100, ErrorMessage = "한도는 0~100(%) 사이로 입력하세요.")]
        public decimal? MaxPercent { get; set; }

        public ProductScope Scope { get; set; }

        [MaxLength(500)] public string? Condition { get; set; }
        [MaxLength(300)] public string? LegalBasis { get; set; }
        [MaxLength(500)] public string? SourceUrl { get; set; }
        public DateTime? EffectiveDate { get; set; }
    }

    public async Task OnGetAsync()
    {
        Countries = await db.Countries.OrderBy(c => c.SortOrder).ToListAsync();
        IngredientOptions = await db.Ingredients
            .OrderBy(i => i.InciName)
            .Select(i => new SelectListItem(
                i.InciName + (i.CasNo != null ? " (" + i.CasNo + ")" : ""), i.Id.ToString()))
            .ToListAsync();

        var query = db.RegulationRules
            .Include(r => r.Country).Include(r => r.Ingredient)
            .Where(r => r.IsActive);

        if (C.HasValue) query = query.Where(r => r.CountryId == C.Value);
        if (!string.IsNullOrWhiteSpace(Q))
        {
            var q = Q.Trim();
            query = query.Where(r => r.Ingredient!.InciName.Contains(q) ||
                                     (r.Ingredient.KoreanName != null && r.Ingredient.KoreanName.Contains(q)) ||
                                     (r.Ingredient.CasNo != null && r.Ingredient.CasNo.Contains(q)));
        }

        Items = await query
            .OrderBy(r => r.Country!.SortOrder).ThenBy(r => r.Ingredient!.InciName)
            .ToListAsync();
    }

    public async Task<IActionResult> OnPostAddAsync(NewRule input)
    {
        if (!ModelState.IsValid) return Fail();

        if (input.Type == RuleType.Restricted && input.MaxPercent is null)
        {
            TempData["Error"] = "함량 제한은 완제품 기준 최대 함량(%)을 입력해야 합니다.";
            return RedirectToPage(new { c = C, q = Q });
        }

        db.RegulationRules.Add(new RegulationRule
        {
            CountryId = input.CountryId,
            IngredientId = input.IngredientId,
            Type = input.Type,
            MaxPercent = input.Type == RuleType.Prohibited ? null : input.MaxPercent,
            Scope = input.Scope,
            Condition = input.Condition?.Trim(),
            LegalBasis = input.LegalBasis?.Trim(),
            SourceUrl = input.SourceUrl?.Trim(),
            EffectiveDate = input.EffectiveDate,
            IsActive = true,
            UpdatedBy = User.Identity?.Name ?? "RA",
            UpdatedAt = DateTime.Now
        });
        await db.SaveChangesAsync();

        TempData["Msg"] = "규제 기준을 등록했습니다.";
        return RedirectToPage(new { c = C, q = Q });
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        var rule = await db.RegulationRules.FindAsync(id);
        if (rule is not null)
        {
            // 이력 보존을 위해 실제 삭제 대신 비활성 처리
            rule.IsActive = false;
            rule.UpdatedAt = DateTime.Now;
            await db.SaveChangesAsync();
            TempData["Msg"] = "규제 기준을 비활성 처리했습니다.";
        }
        return RedirectToPage(new { c = C, q = Q });
    }

    private IActionResult Fail()
    {
        TempData["Error"] = string.Join(" ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
        return RedirectToPage(new { c = C, q = Q });
    }
}
