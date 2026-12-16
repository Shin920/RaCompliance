using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using RaCompliance.Web.Data;
using RaCompliance.Web.Models;

namespace RaCompliance.Web.Pages;

public class MaterialsModel(AppDbContext db) : PageModel
{
    public List<Material> Items { get; private set; } = [];

    [BindProperty]
    public Material Input { get; set; } = new();

    public async Task OnGetAsync() =>
        Items = await db.Materials.OrderByDescending(m => m.Id).ToListAsync();

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            await OnGetAsync();
            return Page();
        }

        Input.CreatedAt = DateTime.Now;
        db.Materials.Add(Input);
        await db.SaveChangesAsync();
        return RedirectToPage();
    }
}
