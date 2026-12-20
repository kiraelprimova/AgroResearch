using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace AgroResearch.Models;

public static class Roles
{
    public const string Admin = "Admin";
    public const string Employee = "Employee";
}

public class User
{
    public int Id { get; set; }
    [EmailAddress, MaxLength(254)] public string Email { get; set; } = "";
    [JsonIgnore, MaxLength(255)] public string PasswordHash { get; set; } = "";
    [MaxLength(150)] public string LastName { get; set; } = "";
    [MaxLength(150)] public string FirstName { get; set; } = "";
    [MaxLength(150)] public string? MiddleName { get; set; }
    public string FullName => $"{LastName} {FirstName} {MiddleName}".Trim();
    [MaxLength(20)] public string Role { get; set; } = Roles.Employee;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
