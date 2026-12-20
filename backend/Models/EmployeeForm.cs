using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace AgroResearch.Models;

public class EmployeeForm
{
    [BindNever] public int Id { get; set; }

    [Required(ErrorMessage = "Укажите фамилию.")]
    [MaxLength(150, ErrorMessage = "Фамилия должна содержать не более 150 символов.")]
    public string LastName { get; set; } = "";

    [Required(ErrorMessage = "Укажите имя.")]
    [MaxLength(150, ErrorMessage = "Имя должно содержать не более 150 символов.")]
    public string FirstName { get; set; } = "";

    [MaxLength(150, ErrorMessage = "Отчество должно содержать не более 150 символов.")]
    public string? MiddleName { get; set; }

    [Required(ErrorMessage = "Укажите электронную почту.")]
    [EmailAddress(ErrorMessage = "Проверьте адрес электронной почты.")]
    [MaxLength(254, ErrorMessage = "Адрес должен содержать не более 254 символов.")]
    public string Email { get; set; } = "";
}
