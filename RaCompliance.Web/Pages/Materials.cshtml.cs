using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using RaCompliance.Web.Data;
using RaCompliance.Web.Models;
using RaCompliance.Web.Support;

namespace RaCompliance.Web.Pages;

public class MaterialsModel(AppDbContext db) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public string? Q { get; set; }

    [BindProperty(SupportsGet = true)]
    public int P { get; set; } = 1;      // 페이지 번호

    public NewMaterial Form { get; private set; } = new();
    public List<Row> Items { get; private set; } = [];
    public Pager Pager { get; private set; } = Pager.Empty;

    public record Row(int Id, string Code, string Name, string? Manufacturer, string? Supplier,
                      int IngredientCount, int MissingContent, DateTime CreatedAt);

    public class NewMaterial
    {
        [Required(ErrorMessage = "원료코드를 입력하세요."), MaxLength(50, ErrorMessage = "원료코드는 {1}자까지 입력할 수 있습니다.")]
        public string Code { get; set; } = "";

        [Required(ErrorMessage = "원료명을 입력하세요."), MaxLength(200, ErrorMessage = "원료명은 {1}자까지 입력할 수 있습니다.")]
        public string Name { get; set; } = "";

        [MaxLength(200, ErrorMessage = "제조사는 {1}자까지 입력할 수 있습니다.")]
        public string? Manufacturer { get; set; }

        [MaxLength(200, ErrorMessage = "공급사는 {1}자까지 입력할 수 있습니다.")]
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

        var (items, pager) = await Pager.LoadAsync(query
            .OrderByDescending(m => m.Id)
            .Select(m => new Row(m.Id, m.Code, m.Name, m.Manufacturer, m.Supplier,
                                 m.Ingredients.Count,
                                 m.Ingredients.Count(i => i.ContentPercent == null),
                                 m.CreatedAt)), P);
        Items = items;
        Pager = pager with { Url = n => Url.Page("/Materials", null, new { q = Q, p = n }) };
    }

    public async Task<IActionResult> OnPostAddAsync(NewMaterial input)
    {
        if (!ModelState.IsValid) return await RetryAsync(input);

        var code = input.Code.Trim();
        if (await db.Materials.AnyAsync(m => m.Code == code))
        {
            ModelState.AddModelError("", $"원료코드 '{code}'는 이미 등록되어 있습니다.");
            return await RetryAsync(input);
        }

        var m = new Material
        {
            Code = code,
            Name = input.Name.Trim(),
            Manufacturer = FormSupport.Clean(input.Manufacturer),
            Supplier = FormSupport.Clean(input.Supplier),
            CreatedAt = DateTime.Now
        };
        db.Materials.Add(m);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.IsDuplicateKey())
        {
            ModelState.AddModelError("", $"원료코드 '{code}'는 이미 등록되어 있습니다.");
            return await RetryAsync(input);
        }

        TempData["Msg"] = $"원료 '{m.Name}'을(를) 등록했습니다. 성분과 함량을 입력하세요.";
        return RedirectToPage("/MaterialDetail", new { id = m.Id });
    }

    /// <summary>입력한 내용을 유지한 채 오류를 표시</summary>
    private async Task<IActionResult> RetryAsync(NewMaterial input)
    {
        Form = input;
        this.ShowErrors();
        await OnGetAsync();
        return Page();
    }
}