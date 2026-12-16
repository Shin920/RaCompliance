using System.ComponentModel.DataAnnotations;

namespace RaCompliance.Web.Models;

public class Material
{
    public int Id { get; set; }

    [Required, MaxLength(50)]
    public string Code { get; set; } = "";

    [Required, MaxLength(200)]
    public string Name { get; set; } = "";

    [MaxLength(200)]
    public string? Manufacturer { get; set; }

    public DateTime CreatedAt { get; set; }
}
