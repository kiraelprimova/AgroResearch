using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace AgroResearch.Models;

public class Observation
{
    public int Id { get; set; }
    public int ExperimentId { get; set; }
    public DateOnly ObservationDate { get; set; }
    public decimal PlantHeight { get; set; }
    public decimal SoilMoisture { get; set; }
    [Required, MaxLength(30)] public string PlantCondition { get; set; } = "";
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    [JsonIgnore] public Experiment? Experiment { get; set; }
}
