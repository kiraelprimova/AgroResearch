using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace AgroResearch.Models;

public class Experiment
{
    public int Id { get; set; }
    public int FieldId { get; set; }
    public int VarietyId { get; set; }
    public int UserId { get; set; }
    [Required, MaxLength(200)] public string Name { get; set; } = "";
    [Required] public string Purpose { get; set; } = "";
    public string? Description { get; set; }
    public DateOnly SowingDate { get; set; }
    public DateOnly? PlannedEndDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public decimal SowingArea { get; set; }
    public decimal? HarvestedArea { get; set; }
    public decimal? HarvestWeight { get; set; }
    [MaxLength(30)] public string Status { get; set; } = "Planned";
    public string? Conclusion { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Field? Field { get; set; }
    public Variety? Variety { get; set; }
    public string? AuthorName => User?.FullName;
    [JsonIgnore] public User? User { get; set; }
}
