using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using RaCompliance.Web.Data;
using RaCompliance.Web.Models;

namespace RaCompliance.Web.Pages;

public class MaterialsModel(AppDbContext db) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public string? Q { get; set; }

    public List<Row> Items { get; private set; } = [];

    public record Row(int Id, string Code, string Name, string? Manufacturer, string? Supplier,
                      int IngredientCount, int MissingContent, DateTime CreatedAt);

    public class NewMaterial
    {
        [Required(ErrorMessage = "원료코드를 입력하세요."), MaxLength(50)]
        public string Code { get; set; } = "";

        [Required(ErrorMessage = "원료명을 입력하세요."), MaxLength(200)]
        public string Name { get; set; } = "";

        [MaxLength(200)]
        public string? Manufacturer { get; set; }

        [MaxLength(200)]
        public string? Supplier { get; set; }
    }

    public async Task OnGetAsync()
    {
        var query = db.Materials.AsQueryable();
        if (!string.IsNullOrWhiteSpace(Q))
        {
            var q = Q.Trim();
            query = query.Where(m => m.Code.Contains(q) || m.Name.Contains(q) ||
                                     (m.Manufacturer != null && m.Manufacturer.Contains(q)));
        }

        Items = await query
            .OrderByDescending(m => m.Id)
            .Select(m => new Row(m.Id, m.Code, m.Name, m.Manufacturer, m.Supplier,
                                 m.Ingredients.Count,
                                 m.Ingredients.Count(i => i.ContentPercent == null),
                                 m.CreatedAt))
            .ToListAsync();
    }

    public async Task<IActionResult> OnPostAddAsync(NewMaterial input)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = string.Join(" ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
            return RedirectToPage();
        }

        var code = input.Code.Trim();
        if (await db.Materials.AnyAsync(m => m.Code == code))
        {
            TempData["Error"] = $"원료코드 '{code}'는 이미 등록되어 있습니다.";
            return RedirectToPage();
        }

        var m = new Material
        {
            Code = code,
            Name = input.Name.Trim(),
            Manufacturer = input.Manufacturer?.Trim(),
            Supplier = input.Supplier?.Trim(),
            CreatedAt = DateTime.Now
        };
        db.Materials.Add(m);
        await db.SaveChangesAsync();

        TempData["Msg"] = $"원료 '{m.Name}'을(를) 등록했습니다. 성분과 함량을 입력하세요.";
        return RedirectToPage("/MaterialDetail", new { id = m.Id });
    }
}
