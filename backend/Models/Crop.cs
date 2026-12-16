using System.ComponentModel.DataAnnotations;

namespace AgroResearch.Models;

public class Crop
{
    public int Id { get; set; }
    [Required, MaxLength(150)] public string Name { get; set; } = "";
    public string? Description { get; set; }
}
