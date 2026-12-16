using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using RaCompliance.Web.Data;
using RaCompliance.Web.Models;
using RaCompliance.Web.Support;

namespace RaCompliance.Web.Pages;

public class IngredientsModel(AppDbContext db) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public string? Q { get; set; }

    [BindProperty(SupportsGet = true)]
    public int P { get; set; } = 1;      // 페이지 번호

    /// <summary>수정 중인 성분 Id. null이면 신규 등록</summary>
    public int? EditId { get; private set; }
    public IngredientInput Form { get; private set; } = new();
    public List<Row> Items { get; private set; } = [];
    public Pager Pager { get; private set; } = Pager.Empty;

    public record Row(int Id, string InciName, string? KoreanName, string? CasNo,
                      int MaterialCount, int RuleCount, int InactiveRuleCount);

    public class IngredientInput
    {
        [Required(ErrorMessage = "INCI 명을 입력하세요."), MaxLength(300, ErrorMessage = "INCI 명은 {1}자까지 입력할 수 있습니다.")]
        public string InciName { get; set; } = "";
        [MaxLength(200, ErrorMessage = "국문 성분명은 {1}자까지 입력할 수 있습니다.")]
        public string? KoreanName { get; set; }
        [MaxLength(50, ErrorMessage = "CAS No.는 {1}자까지 입력할 수 있습니다.")]
        public string? CasNo { get; set; }
    }

    public async Task<IActionResult> OnGetAsync(int? edit)
    {
        if (edit.HasValue)
        {
            var item = await db.Ingredients.FindAsync(edit.Value);
            if (item is null) return NotFound();
            EditId = item.Id;
            Form = new IngredientInput { InciName = item.InciName, KoreanName = item.KoreanName, CasNo = item.CasNo };
        }
        await LoadAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostAddAsync(IngredientInput input)
    {
        if (!await ValidateAsync(input, null)) return await RetryAsync(input, null);

        var item = new Ingredient { CreatedAt = DateTime.Now };
        Apply(item, input);
        db.Ingredients.Add(item);
        if (!await TrySaveAsync(item)) return await RetryAsync(input, null);

        TempData["Msg"] = $"성분 '{item.InciName}'을(를) 등록했습니다.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostUpdateAsync(int id, IngredientInput input)
    {
        var item = await db.Ingredients.FindAsync(id);
        if (item is null) return NotFound();
        if (!await ValidateAsync(input, id)) return await RetryAsync(input, id);

        Apply(item, input);
        if (!await TrySaveAsync(item)) return await RetryAsync(input, id);

        TempData["Msg"] = $"성분 '{item.InciName}'을(를) 수정했습니다.";
        return RedirectToPage(new { q = Q, p = P });
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        var item = await db.Ingredients.FindAsync(id);
        if (item is null) return RedirectToPage(new { q = Q, p = P });

        var materials = await db.MaterialIngredients.CountAsync(x => x.IngredientId == id);
        var active = await db.RegulationRules.CountAsync(r => r.IngredientId == id && r.IsActive);
        var inactive = await db.RegulationRules.CountAsync(r => r.IngredientId == id && !r.IsActive);

        if (materials + active > 0)
        {
            TempData["Error"] = $"'{item.InciName}'은(는) 원료 {materials}건, 규제 기준 {active}건에서 사용 중이라 삭제할 수 없습니다.";
        }
        else if (inactive > 0)
        {
            TempData["Error"] = $"'{item.InciName}'은(는) 비활성 처리된 규제 기준 {inactive}건의 이력이 남아 있어 삭제할 수 없습니다.";
        }
        else
        {
            db.Ingredients.Remove(item);
            await db.SaveChangesAsync();
            TempData["Msg"] = $"성분 '{item.InciName}'을(를) 삭제했습니다.";
        }
        return RedirectToPage(new { q = Q, p = P });
    }

    private static void Apply(Ingredient item, IngredientInput input)
    {
        item.InciName = input.InciName.Trim();
        item.KoreanName = FormSupport.Clean(input.KoreanName);
        item.CasNo = FormSupport.Clean(input.CasNo);
    }

    /// <summary>필수값과 중복 확인. exceptId는 수정 중인 자기 자신</summary>
    private async Task<bool> ValidateAsync(IngredientInput input, int? exceptId)
    {
        if (!ModelState.IsValid) return false;

        var inci = input.InciName.Trim();
        var cas = FormSupport.Clean(input.CasNo);
        var others = db.Ingredients.Where(i => exceptId == null || i.Id != exceptId);

        if (cas != null && await others.AnyAsync(i => i.CasNo == cas))
            ModelState.AddModelError("", $"CAS No. {cas} 성분이 이미 등록되어 있습니다.");
        else if (cas == null && await others.AnyAsync(i => i.InciName == inci))
            ModelState.AddModelError("", $"INCI 명 '{inci}' 성분이 이미 등록되어 있습니다.");
        else if (cas != null && await others.AnyAsync(i => i.InciName == inci && i.CasNo == null))
            ModelState.AddModelError("", $"INCI 명 '{inci}' 성분이 CAS No. 없이 이미 등록되어 있습니다. 목록에서 해당 성분을 수정해 CAS No.를 입력하세요.");

        return ModelState.IsValid;
    }

    private async Task<bool> TrySaveAsync(Ingredient item)
    {
        try
        {
            await db.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateException ex) when (ex.IsDuplicateKey())
        {
            ModelState.AddModelError("", $"CAS No. {item.CasNo} 성분이 이미 등록되어 있습니다.");
            return false;
        }
    }

    /// <summary>입력한 내용을 유지한 채 오류를 표시</summary>
    private async Task<IActionResult> RetryAsync(IngredientInput input, int? editId)
    {
        Form = input;
        EditId = editId;
        this.ShowErrors();
        await LoadAsync();
        return Page();
    }

    private async Task LoadAsync()
    {
        var query = db.Ingredients.AsQueryable();
        if (!string.IsNullOrWhiteSpace(Q))
        {
            var q = Q.Trim();
            query = query.Where(i => i.InciName.Contains(q) ||
                                     (i.KoreanName != null && i.KoreanName.Contains(q)) ||
                                     (i.CasNo != null && i.CasNo.Contains(q)));
        }

        var (items, pager) = await Pager.LoadAsync(query
            .OrderBy(i => i.InciName).ThenBy(i => i.Id)
            .Select(i => new Row(i.Id, i.InciName, i.KoreanName, i.CasNo,
                                 i.MaterialIngredients.Count,
                                 i.Rules.Count(r => r.IsActive),
                                 i.Rules.Count(r => !r.IsActive))), P);
        Items = items;
        Pager = pager with { Url = n => Url.Page("/Ingredients", null, new { q = Q, p = n }) };
    }
}