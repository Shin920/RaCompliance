using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using RaCompliance.Web.Data;
using RaCompliance.Web.Models;
using RaCompliance.Web.Support;

namespace RaCompliance.Web.Pages;

public class MaterialDetailModel(AppDbContext db) : PageModel
{
    public Material Item { get; private set; } = new();
    public InfoInput Info { get; private set; } = new();
    public ComponentInput Comp { get; private set; } = new();

    /// <summary>함량을 수정 중인 성분 행. null이면 성분 추가</summary>
    public MaterialIngredient? EditRow { get; private set; }
    public List<SelectListItem> IngredientOptions { get; private set; } = [];
    public List<RegulationRule> RelatedRules { get; private set; } = [];
    public decimal TotalPercent { get; private set; }

    public class InfoInput
    {
        [Required(ErrorMessage = "원료명을 입력하세요."), MaxLength(200, ErrorMessage = "원료명은 {1}자까지 입력할 수 있습니다.")]
        public string Name { get; set; } = "";
        [MaxLength(200, ErrorMessage = "제조사는 {1}자까지 입력할 수 있습니다.")]
        public string? Manufacturer { get; set; }
        [MaxLength(200, ErrorMessage = "공급사는 {1}자까지 입력할 수 있습니다.")]
        public string? Supplier { get; set; }
        [MaxLength(1000, ErrorMessage = "비고는 {1}자까지 입력할 수 있습니다.")]
        public string? Note { get; set; }
    }

    public class ComponentInput
    {
        [Required(ErrorMessage = "성분을 선택하세요.")]
        public int? IngredientId { get; set; }

        [Percent, Display(Name = "함량")]
        public decimal? ContentPercent { get; set; }

        [MaxLength(300, ErrorMessage = "근거 서류는 {1}자까지 입력할 수 있습니다.")]
        public string? SourceDocument { get; set; }

        [Range(1, int.MaxValue, ErrorMessage = "쪽 번호는 1 이상으로 입력하세요.")]
        public int? SourcePage { get; set; }
    }

    public async Task<IActionResult> OnGetAsync(int id, int? edit)
    {
        if (!await LoadAsync(id, edit)) return NotFound();

        Info = new InfoInput { Name = Item.Name, Manufacturer = Item.Manufacturer, Supplier = Item.Supplier, Note = Item.Note };
        if (EditRow != null)
        {
            Comp = new ComponentInput
            {
                IngredientId = EditRow.IngredientId,
                ContentPercent = EditRow.ContentPercent,
                SourceDocument = EditRow.SourceDocument,
                SourcePage = EditRow.SourcePage
            };
        }
        return Page();
    }

    public async Task<IActionResult> OnPostSaveAsync(int id, InfoInput info)
    {
        var item = await db.Materials.FindAsync(id);
        if (item is null) return NotFound();
        if (!ModelState.IsValid)
        {
            await LoadAsync(id, null);
            Info = info;
            this.ShowErrors();
            return Page();
        }

        item.Name = info.Name.Trim();
        item.Manufacturer = FormSupport.Clean(info.Manufacturer);
        item.Supplier = FormSupport.Clean(info.Supplier);
        item.Note = FormSupport.Clean(info.Note);
        item.UpdatedAt = DateTime.Now;
        await db.SaveChangesAsync();

        TempData["Msg"] = "원료 정보를 저장했습니다.";
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostAddComponentAsync(int id, ComponentInput comp)
    {
        if (!await db.Materials.AnyAsync(m => m.Id == id)) return NotFound();
        if (!ModelState.IsValid) return await RetryComponentAsync(id, comp, null);

        if (!await db.Ingredients.AnyAsync(i => i.Id == comp.IngredientId))
        {
            ModelState.AddModelError("", "선택한 성분이 없습니다. 다시 선택하세요.");
            return await RetryComponentAsync(id, comp, null);
        }
        if (await db.MaterialIngredients.AnyAsync(x => x.MaterialId == id && x.IngredientId == comp.IngredientId))
        {
            ModelState.AddModelError("", "이미 등록된 성분입니다. 함량은 목록의 '수정'에서 바꿀 수 있습니다.");
            return await RetryComponentAsync(id, comp, null);
        }

        var row = new MaterialIngredient
        {
            MaterialId = id,
            IngredientId = comp.IngredientId!.Value,
            ContentPercent = comp.ContentPercent,
            SourceDocument = FormSupport.Clean(comp.SourceDocument),
            SourcePage = comp.SourcePage
        };
        db.MaterialIngredients.Add(row);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.IsDuplicateKey())
        {
            db.Entry(row).State = EntityState.Detached;
            ModelState.AddModelError("", "이미 등록된 성분입니다.");
            return await RetryComponentAsync(id, comp, null);
        }

        TempData["Msg"] = "성분을 추가했습니다.";
        return RedirectToPage(new { id });
    }

    /// <summary>함량·근거 서류 수정 (성분 자체는 변경하지 않음)</summary>
    public async Task<IActionResult> OnPostUpdateComponentAsync(int id, int rowId, ComponentInput comp)
    {
        var row = await db.MaterialIngredients.FirstOrDefaultAsync(x => x.Id == rowId && x.MaterialId == id);
        if (row is null)
        {
            TempData["Error"] = "이미 삭제된 성분입니다.";
            return RedirectToPage(new { id });
        }
        if (!ModelState.IsValid) return await RetryComponentAsync(id, comp, rowId);

        row.ContentPercent = comp.ContentPercent;
        row.SourceDocument = FormSupport.Clean(comp.SourceDocument);
        row.SourcePage = comp.SourcePage;
        await db.SaveChangesAsync();

        TempData["Msg"] = "성분 함량을 수정했습니다.";
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostRemoveComponentAsync(int id, int rowId)
    {
        var row = await db.MaterialIngredients.FirstOrDefaultAsync(x => x.Id == rowId && x.MaterialId == id);
        if (row is not null)
        {
            db.MaterialIngredients.Remove(row);
            await db.SaveChangesAsync();
            TempData["Msg"] = "성분을 삭제했습니다.";
        }
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        var item = await db.Materials.FindAsync(id);
        if (item is not null)
        {
            db.Materials.Remove(item);   // 원료 성분 행은 함께 삭제됨(cascade)
            await db.SaveChangesAsync();
            TempData["Msg"] = $"원료 '{item.Name}'을(를) 삭제했습니다.";
        }
        return RedirectToPage("/Materials");
    }

    /// <summary>입력한 내용을 유지한 채 오류를 표시</summary>
    private async Task<IActionResult> RetryComponentAsync(int id, ComponentInput comp, int? rowId)
    {
        Comp = comp;
        if (!await LoadAsync(id, rowId)) return NotFound();
        Info = new InfoInput { Name = Item.Name, Manufacturer = Item.Manufacturer, Supplier = Item.Supplier, Note = Item.Note };
        this.ShowErrors();
        return Page();
    }

    private async Task<bool> LoadAsync(int id, int? editRowId)
    {
        var item = await db.Materials
            .Include(m => m.Ingredients).ThenInclude(i => i.Ingredient)
            .FirstOrDefaultAsync(m => m.Id == id);
        if (item is null) return false;

        Item = item;
        EditRow = item.Ingredients.FirstOrDefault(i => i.Id == editRowId);
        TotalPercent = item.Ingredients.Sum(i => i.ContentPercent ?? 0);

        var usedIds = item.Ingredients.Select(i => i.IngredientId).ToList();
        IngredientOptions = await db.Ingredients
            .Where(i => !usedIds.Contains(i.Id))
            .OrderBy(i => i.InciName)
            .Select(i => new SelectListItem(
                i.InciName + (i.CasNo != null ? " (" + i.CasNo + ")" : ""), i.Id.ToString(), i.Id == Comp.IngredientId))
            .ToListAsync();

        RelatedRules = await db.RegulationRules
            .Include(r => r.Country).Include(r => r.Ingredient)
            .Where(r => r.IsActive && usedIds.Contains(r.IngredientId))
            .OrderBy(r => r.Country!.SortOrder).ThenBy(r => r.Ingredient!.InciName)
            .ToListAsync();

        return true;
    }
}