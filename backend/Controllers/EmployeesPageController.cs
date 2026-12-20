using AgroResearch.Models;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;

namespace AgroResearch.Controllers;

[Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme, Roles = Roles.Admin)]
[Route("mvc/employees")]
public class EmployeesPageController(ApplicationDbContext db, IPasswordHasher<User> hasher) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        var employees = await EmployeeForms()
            .OrderBy(u => u.LastName).ThenBy(u => u.FirstName).ThenBy(u => u.MiddleName).ToListAsync();
        return View(employees);
    }

    private IQueryable<EmployeeForm> EmployeeForms() =>
        db.Users.Where(u => u.Role == Roles.Employee).Select(u => new EmployeeForm
        {
            Id = u.Id, LastName = u.LastName, FirstName = u.FirstName, MiddleName = u.MiddleName, Email = u.Email
        });

    [HttpGet("new")]
    public IActionResult Create() => View("Edit", new EmployeeForm());

    [HttpPost("new")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(EmployeeForm form, string? password)
    {
        form.Id = 0;
        if (string.IsNullOrWhiteSpace(password) || password.Length < 8 || password.Length > 128)
            ModelState.AddModelError("password", "Введите пароль длиной от 8 до 128 символов.");
        if (!ModelState.IsValid) return View("Edit", form);

        var employee = new User { Role = Roles.Employee };
        employee.PasswordHash = hasher.HashPassword(employee, password!);
        db.Users.Add(employee);
        return await SaveAsync(employee, form);
    }

    [HttpGet("{id:int}/edit")]
    public async Task<IActionResult> Edit([FromRoute] int id)
    {
        var employee = await EmployeeForms().SingleOrDefaultAsync(u => u.Id == id);
        return employee == null ? NotFound() : View(employee);
    }

    [HttpPost("{id:int}/edit")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit([FromRoute] int id, EmployeeForm form)
    {
        var employee = await db.Users.SingleOrDefaultAsync(u => u.Id == id && u.Role == Roles.Employee);
        if (employee == null) return NotFound();
        form.Id = id;
        if (!ModelState.IsValid) return View(form);
        return await SaveAsync(employee, form);
    }

    private async Task<IActionResult> SaveAsync(User employee, EmployeeForm form)
    {
        employee.LastName = form.LastName.Trim();
        employee.FirstName = form.FirstName.Trim();
        employee.MiddleName = string.IsNullOrWhiteSpace(form.MiddleName) ? null : form.MiddleName.Trim();
        employee.Email = form.Email.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(u => u.Email == employee.Email && u.Id != employee.Id))
        {
            ModelState.AddModelError(nameof(form.Email), "Эта почта уже используется.");
            return View("Edit", form);
        }

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is MySqlException { Number: 1062 })
        {
            ModelState.AddModelError(nameof(form.Email), "Эта почта уже используется.");
            return View("Edit", form);
        }
        TempData["Notice"] = form.Id == 0 ? "Сотрудник добавлен." : "Данные сотрудника обновлены.";
        return RedirectToAction(nameof(Index));
    }
}
