using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using RaCompliance.Web.Data;
using RaCompliance.Web.Models;
using RaCompliance.Web.Support;

namespace RaCompliance.Web.Pages;

public class RegulationsModel(AppDbContext db) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public int? C { get; set; }          // 국가 필터

    [BindProperty(SupportsGet = true)]
    public string? Q { get; set; }       // 성분 검색

    [BindProperty(SupportsGet = true)]
    public int P { get; set; } = 1;      // 페이지 번호

    /// <summary>수정 중인 기준 Id. null이면 신규 등록</summary>
    public int? EditId { get; private set; }
    public RuleInput Form { get; private set; } = new();
    public List<Country> Countries { get; private set; } = [];
    public List<SelectListItem> IngredientOptions { get; private set; } = [];
    public List<RegulationRule> Items { get; private set; } = [];
    public Pager Pager { get; private set; } = Pager.Empty;

    public class RuleInput
    {
        [Required(ErrorMessage = "국가를 선택하세요.")]
        public int? CountryId { get; set; }

        [Required(ErrorMessage = "성분을 선택하세요.")]
        public int? IngredientId { get; set; }

        [EnumDataType(typeof(RuleType), ErrorMessage = "규제 유형을 선택하세요.")]
        public RuleType Type { get; set; }

        [Percent, Display(Name = "완제품 한도")]
        public decimal? MaxPercent { get; set; }

        [EnumDataType(typeof(ProductScope), ErrorMessage = "적용 범위를 선택하세요.")]
        public ProductScope Scope { get; set; }

        [MaxLength(500, ErrorMessage = "조건·예외는 {1}자까지 입력할 수 있습니다.")]
        public string? Condition { get; set; }

        [MaxLength(300, ErrorMessage = "법적 근거는 {1}자까지 입력할 수 있습니다.")]
        public string? LegalBasis { get; set; }

        [MaxLength(500, ErrorMessage = "출처 URL은 {1}자까지 입력할 수 있습니다.")]
        [HttpUrl(ErrorMessage = "출처 URL은 http:// 또는 https:// 로 시작하는 주소를 입력하세요.")]
        public string? SourceUrl { get; set; }

        public DateTime? EffectiveDate { get; set; }
    }

    public async Task<IActionResult> OnGetAsync(int? edit)
    {
        if (edit.HasValue)
        {
            var rule = await db.RegulationRules.FirstOrDefaultAsync(r => r.Id == edit && r.IsActive);
            if (rule is null) return AlreadyChanged();
            EditId = rule.Id;
            Form = new RuleInput
            {
                CountryId = rule.CountryId,
                IngredientId = rule.IngredientId,
                Type = rule.Type,
                MaxPercent = rule.MaxPercent,
                Scope = rule.Scope,
                Condition = rule.Condition,
                LegalBasis = rule.LegalBasis,
                SourceUrl = rule.SourceUrl,
                EffectiveDate = rule.EffectiveDate
            };
        }
        await LoadAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostAddAsync(RuleInput input)
    {
        if (!await ValidateAsync(input, null)) return await RetryAsync(input, null);

        db.RegulationRules.Add(ToRule(input));
        await db.SaveChangesAsync();

        TempData["Msg"] = "규제 기준을 등록했습니다.";
        return Back();
    }

    /// <summary>이력 보존을 위해 기존 기준은 비활성 처리하고 새 기준으로 저장</summary>
    public async Task<IActionResult> OnPostUpdateAsync(int id, RuleInput input)
    {
        var old = await db.RegulationRules.FirstOrDefaultAsync(r => r.Id == id && r.IsActive);
        if (old is null) return AlreadyChanged();
        if (!await ValidateAsync(input, id)) return await RetryAsync(input, id);

        Deactivate(old);
        db.RegulationRules.Add(ToRule(input));
        await db.SaveChangesAsync();

        TempData["Msg"] = "규제 기준을 수정했습니다. 이전 기준은 비활성 이력으로 보관됩니다.";
        return Back();
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        var rule = await db.RegulationRules.FirstOrDefaultAsync(r => r.Id == id && r.IsActive);
        if (rule is not null)
        {
            // 이력 보존을 위해 실제 삭제 대신 비활성 처리
            Deactivate(rule);
            await db.SaveChangesAsync();
            TempData["Msg"] = "규제 기준을 비활성 처리했습니다.";
        }
        return Back();
    }

    private string UserName => User.Identity?.Name ?? "RA";

    private void Deactivate(RegulationRule rule)
    {
        rule.IsActive = false;
        rule.UpdatedBy = UserName;
        rule.UpdatedAt = DateTime.Now;
    }

    private RegulationRule ToRule(RuleInput input) => new()
    {
        CountryId = input.CountryId!.Value,
        IngredientId = input.IngredientId!.Value,
        Type = input.Type,
        MaxPercent = input.Type == RuleType.Prohibited ? null : input.MaxPercent,
        Scope = input.Scope,
        Condition = FormSupport.Clean(input.Condition),
        LegalBasis = FormSupport.Clean(input.LegalBasis),
        SourceUrl = FormSupport.Clean(input.SourceUrl),
        EffectiveDate = input.EffectiveDate?.Date,
        IsActive = true,
        UpdatedBy = UserName,
        UpdatedAt = DateTime.Now
    };

    private async Task<bool> ValidateAsync(RuleInput input, int? exceptId)
    {
        if (!ModelState.IsValid) return false;

        if (input.Type == RuleType.Restricted && input.MaxPercent is null)
            ModelState.AddModelError("", "함량 제한은 완제품 기준 최대 함량(%)을 입력해야 합니다.");
        if (!await db.Countries.AnyAsync(c => c.Id == input.CountryId))
            ModelState.AddModelError("", "국가를 선택하세요.");
        if (!await db.Ingredients.AnyAsync(i => i.Id == input.IngredientId))
            ModelState.AddModelError("", "선택한 성분이 없습니다. 다시 선택하세요.");
        if (!ModelState.IsValid) return false;

        var conflict = await FindConflictAsync(ToRule(input), exceptId);
        if (conflict != null) ModelState.AddModelError("", conflict);
        return ModelState.IsValid;
    }

    /// <summary>
    /// 같은 국가·성분·조건에서 동시에 적용되는 기준끼리 비교한다.
    /// 조건이 다르거나, 현행 기준과 시행 예정 기준처럼 시기가 다르면 함께 등록할 수 있다.
    /// </summary>
    private async Task<string?> FindConflictAsync(RegulationRule rule, int? exceptId)
    {
        var today = DateTime.Today;
        var others = await db.RegulationRules
            .Where(r => r.IsActive && r.CountryId == rule.CountryId && r.IngredientId == rule.IngredientId &&
                        (exceptId == null || r.Id != exceptId))
            .ToListAsync();

        foreach (var o in others)
        {
            var sameTime = o.EffectiveDate == rule.EffectiveDate ||
                           (!o.IsUpcoming(today) && !rule.IsUpcoming(today));
            var sameCondition = string.Equals(o.Condition ?? "", rule.Condition ?? "", StringComparison.OrdinalIgnoreCase);
            if (!sameTime || !sameCondition) continue;

            if (o.Scope == rule.Scope)
                return $"같은 국가·성분·적용 범위({Labels.Of(o.Scope)})의 기준이 이미 있습니다({Describe(o)}). 기존 기준을 수정하거나 조건을 구분해 입력하세요.";

            var overlaps = o.Scope == ProductScope.All || rule.Scope == ProductScope.All;
            if (overlaps && (o.Type == RuleType.Prohibited) != (rule.Type == RuleType.Prohibited))
                return $"이미 등록된 기준({Labels.Of(o.Scope)} · {Describe(o)})과 서로 모순됩니다. 적용 범위를 나누거나 조건을 구분해 입력하세요.";
        }
        return null;
    }

    private static string Describe(RegulationRule r) =>
        r.MaxPercent is null ? Labels.Of(r.Type) : $"{Labels.Of(r.Type)} {Labels.Pct(r.MaxPercent)}";

    private RedirectToPageResult Back() => RedirectToPage(new { c = C, q = Q, p = P });

    private RedirectToPageResult AlreadyChanged()
    {
        TempData["Error"] = "이미 수정되었거나 비활성 처리된 기준입니다. 목록에서 다시 확인하세요.";
        return Back();
    }

    /// <summary>입력한 내용을 유지한 채 오류를 표시</summary>
    private async Task<IActionResult> RetryAsync(RuleInput input, int? editId)
    {
        Form = input;
        EditId = editId;
        this.ShowErrors();
        await LoadAsync();
        return Page();
    }

    private async Task LoadAsync()
    {
        Countries = await db.Countries.OrderBy(c => c.SortOrder).ToListAsync();
        IngredientOptions = await db.Ingredients
            .OrderBy(i => i.InciName)
            .Select(i => new SelectListItem(
                i.InciName + (i.CasNo != null ? " (" + i.CasNo + ")" : ""), i.Id.ToString(), i.Id == Form.IngredientId))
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

        var (items, pager) = await Pager.LoadAsync(query
            .OrderBy(r => r.Country!.SortOrder).ThenBy(r => r.Ingredient!.InciName).ThenBy(r => r.Id), P);
        Items = items;
        Pager = pager with { Url = n => Url.Page("/Regulations", null, new { c = C, q = Q, p = n }) };
    }
}