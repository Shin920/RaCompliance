using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using RaCompliance.Web.Data;
using RaCompliance.Web.Models;

namespace RaCompliance.Web.Pages;

public class MaterialDetailModel(AppDbContext db) : PageModel
{
    public Material Item { get; private set; } = new();
    public List<SelectListItem> IngredientOptions { get; private set; } = [];
    public List<RegulationRule> RelatedRules { get; private set; } = [];
    public decimal TotalPercent { get; private set; }

    public class InfoInput
    {
        [Required(ErrorMessage = "원료명을 입력하세요."), MaxLength(200)]
        public string Name { get; set; } = "";
        [MaxLength(200)] public string? Manufacturer { get; set; }
        [MaxLength(200)] public string? Supplier { get; set; }
        [MaxLength(1000)] public string? Note { get; set; }
    }

    public class ComponentInput
    {
        [Range(1, int.MaxValue, ErrorMessage = "성분을 선택하세요.")]
        public int IngredientId { get; set; }

        [Range(0, 100, ErrorMessage = "함량은 0~100 사이로 입력하세요.")]
        public decimal? ContentPercent { get; set; }

        [MaxLength(300)] public string? SourceDocument { get; set; }
        public int? SourcePage { get; set; }
    }

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var item = await db.Materials
            .Include(m => m.Ingredients).ThenInclude(i => i.Ingredient)
            .FirstOrDefaultAsync(m => m.Id == id);
        if (item is null) return NotFound();

        Item = item;
        TotalPercent = item.Ingredients.Sum(i => i.ContentPercent ?? 0);

        var usedIds = item.Ingredients.Select(i => i.IngredientId).ToList();
        IngredientOptions = await db.Ingredients
            .Where(i => !usedIds.Contains(i.Id))
            .OrderBy(i => i.InciName)
            .Select(i => new SelectListItem(
                i.InciName + (i.CasNo != null ? " (" + i.CasNo + ")" : ""), i.Id.ToString()))
            .ToListAsync();

        RelatedRules = await db.RegulationRules
            .Include(r => r.Country).Include(r => r.Ingredient)
            .Where(r => r.IsActive && usedIds.Contains(r.IngredientId))
            .OrderBy(r => r.Country!.SortOrder).ThenBy(r => r.Ingredient!.InciName)
            .ToListAsync();

        return Page();
    }

    public async Task<IActionResult> OnPostSaveAsync(int id, InfoInput info)
    {
        var item = await db.Materials.FindAsync(id);
        if (item is null) return NotFound();
        if (!ModelState.IsValid) return Fail(id);

        item.Name = info.Name.Trim();
        item.Manufacturer = info.Manufacturer?.Trim();
        item.Supplier = info.Supplier?.Trim();
        item.Note = info.Note?.Trim();
        item.UpdatedAt = DateTime.Now;
        await db.SaveChangesAsync();

        TempData["Msg"] = "원료 정보를 저장했습니다.";
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostAddComponentAsync(int id, ComponentInput comp)
    {
        if (!await db.Materials.AnyAsync(m => m.Id == id)) return NotFound();
        if (!ModelState.IsValid) return Fail(id);

        if (await db.MaterialIngredients.AnyAsync(x => x.MaterialId == id && x.IngredientId == comp.IngredientId))
        {
            TempData["Error"] = "이미 등록된 성분입니다.";
            return RedirectToPage(new { id });
        }

        db.MaterialIngredients.Add(new MaterialIngredient
        {
            MaterialId = id,
            IngredientId = comp.IngredientId,
            ContentPercent = comp.ContentPercent,
            SourceDocument = comp.SourceDocument?.Trim(),
            SourcePage = comp.SourcePage
        });
        await db.SaveChangesAsync();

        TempData["Msg"] = "성분을 추가했습니다.";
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

    private IActionResult Fail(int id)
    {
        TempData["Error"] = string.Join(" ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
        return RedirectToPage(new { id });
    }
}
