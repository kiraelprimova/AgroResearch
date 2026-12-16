using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace AgroResearch.Models;

public class User
{
    public int Id { get; set; }
    [MaxLength(100)] public string Username { get; set; } = "";
    [JsonIgnore, MaxLength(255)] public string Password { get; set; } = "";
    [MaxLength(150)] public string FullName { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
