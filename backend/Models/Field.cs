using System.ComponentModel.DataAnnotations;

namespace AgroResearch.Models;

public class Field
{
    public int Id { get; set; }
    [Required, MaxLength(150)] public string Name { get; set; } = "";
    [Required, MaxLength(255)] public string Location { get; set; } = "";
    [MaxLength(100)] public string? SoilType { get; set; }
    public decimal Area { get; set; }
    [Required] public string Geometry { get; set; } = "";
    public string? Description { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
