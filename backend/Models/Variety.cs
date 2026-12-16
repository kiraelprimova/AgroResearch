using System.ComponentModel.DataAnnotations;

namespace AgroResearch.Models;

public class Variety
{
    public int Id { get; set; }
    public int CropId { get; set; }
    [Required, MaxLength(150)] public string Name { get; set; } = "";
    public string? Description { get; set; }
    public Crop? Crop { get; set; }
}
