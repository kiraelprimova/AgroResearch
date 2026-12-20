using AgroResearch.Data;
using AgroResearch.Models;
using AgroResearch.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AgroResearch.Controllers;

[Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme)]
[Route("mvc")]
public class WorkspacePageController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IConfiguration _configuration;

    public WorkspacePageController(ApplicationDbContext context, IConfiguration configuration)
    {
        _context = context;
        _configuration = configuration;
    }

    [HttpGet("")]
    [HttpGet("dashboard")]
    public async Task<IActionResult> Index()
    {
        var fields = await _context.Fields.ToListAsync();
        var experiments = await _context.Experiments
            .Include(item => item.Field)
            .Include(item => item.User)
            .Include(item => item.Variety).ThenInclude(item => item!.Crop)
            .OrderByDescending(item => item.CreatedAt)
            .ToListAsync();
        ViewBag.FieldCount = fields.Count;
        ViewBag.TotalArea = fields.Sum(item => item.Area);
        ViewBag.ActiveCount = experiments.Count(item => item.Status == "InProgress");
        ViewBag.CompletedCount = experiments.Count(item => item.Status == "Completed");
        ViewBag.PlannedCount = experiments.Count(item => item.Status == "Planned");
        ViewBag.Fields = fields;
        ViewBag.RecentObservations = await _context.Observations
            .Include(item => item.Experiment).ThenInclude(item => item!.Field)
            .OrderByDescending(item => item.ObservationDate).ThenByDescending(item => item.Id)
            .Take(5).ToListAsync();
        return View(experiments.Take(5).ToList());
    }

    [HttpGet("fields")]
    public async Task<IActionResult> Fields(string? search, string? sort, string? direction, int page = 1)
    {
        var query = _context.Fields.AsQueryable();
        if (!string.IsNullOrWhiteSpace(search)) query = query.Where(item => item.Name.Contains(search));
        var descending = direction == "desc";
        var ordered = sort switch
        {
            "location" => descending ? query.OrderByDescending(item => item.Location) : query.OrderBy(item => item.Location),
            "soil" => descending ? query.OrderByDescending(item => item.SoilType) : query.OrderBy(item => item.SoilType),
            "area" => descending ? query.OrderByDescending(item => item.Area) : query.OrderBy(item => item.Area),
            "experiments" => descending
                ? query.OrderByDescending(item => _context.Experiments.Count(experiment => experiment.FieldId == item.Id))
                : query.OrderBy(item => _context.Experiments.Count(experiment => experiment.FieldId == item.Id)),
            _ => descending ? query.OrderByDescending(item => item.Name) : query.OrderBy(item => item.Name)
        };
        var total = await query.CountAsync();
        var pages = Math.Max(1, (int)Math.Ceiling(total / 10.0));
        page = Math.Clamp(page, 1, pages);
        var fields = await ordered.ThenBy(item => item.Id).Skip((page - 1) * 10).Take(10).ToListAsync();
        ViewBag.Search = search;
        ViewBag.Sort = sort ?? "name";
        ViewBag.Direction = descending ? "desc" : "asc";
        ViewBag.Page = page;
        ViewBag.Pages = pages;
        ViewBag.Total = total;
        ViewBag.ExperimentCounts = await _context.Experiments.GroupBy(item => item.FieldId)
            .Select(group => new { FieldId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(item => item.FieldId, item => item.Count);
        return View(fields);
    }

    [HttpGet("fields/{id:int}")]
    public async Task<IActionResult> FieldDetails(int id, string? returnUrl)
    {
        var field = await _context.Fields.FindAsync(id);
        if (field == null) return NotFound();
        ViewBag.ReturnUrl = Url.IsLocalUrl(returnUrl) ? returnUrl : "/mvc/fields";
        ViewBag.Experiments = await _context.Experiments.Where(item => item.FieldId == id)
            .Include(item => item.User)
            .Include(item => item.Variety).ThenInclude(item => item!.Crop)
            .OrderByDescending(item => item.CreatedAt).ToListAsync();
        return View(field);
    }

    [HttpGet("map")]
    public async Task<IActionResult> Map()
    {
        var fields = await _context.Fields.OrderBy(item => item.Name).ToListAsync();
        ViewBag.EsriApiKey = _configuration["Esri:ApiKey"];
        return View(fields);
    }

    [HttpPost("map/save")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveField(int? id, string name, string location, string? soilType, string? description, string geometry)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 150 || string.IsNullOrWhiteSpace(location) || location.Length > 255 || soilType?.Length > 100)
        {
            TempData["Error"] = "Проверьте название, местоположение и тип почвы.";
            return RedirectToAction(nameof(Map));
        }

        decimal area;
        try
        {
            area = GeometryService.Area(geometry);
        }
        catch (Exception exception) when (exception is ArgumentException or System.Text.Json.JsonException or InvalidOperationException or IndexOutOfRangeException or KeyNotFoundException or NullReferenceException)
        {
            TempData["Error"] = "Некорректная геометрия: " + exception.Message;
            return RedirectToAction(nameof(Map));
        }

        Field field;
        if (id.HasValue)
        {
            var existingField = await _context.Fields.FindAsync(id.Value);
            if (existingField == null) return NotFound();
            if (await _context.Experiments.AnyAsync(item => item.FieldId == id && item.SowingArea > area))
            {
                TempData["Error"] = "Площадь поля не может быть меньше площади связанного опыта.";
                return RedirectToAction(nameof(Map));
            }
            field = existingField;
        }
        else
        {
            field = new Field();
            _context.Fields.Add(field);
        }
        field.Name = name.Trim();
        field.Location = location.Trim();
        field.SoilType = soilType;
        field.Description = description;
        field.Geometry = geometry;
        field.Area = area;
        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Map), new { field = field.Id });
    }

    [HttpPost("fields/{id:int}/delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteField(int id, string? returnUrl)
    {
        var field = await _context.Fields.FindAsync(id);
        if (field == null) return NotFound();
        if (await _context.Experiments.AnyAsync(item => item.FieldId == id))
        {
            TempData["Error"] = "Поле используется в опытах.";
            if (Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl!);
            return RedirectToAction(nameof(Fields));
        }
        _context.Fields.Remove(field);
        await _context.SaveChangesAsync();
        if (Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl!);
        return RedirectToAction(nameof(Fields));
    }

    [HttpGet("analytics")]
    public async Task<IActionResult> Analytics(int? year, int? cropId, int? fieldId)
    {
        var allExperiments = await _context.Experiments
            .Include(item => item.Field)
            .Include(item => item.User)
            .Include(item => item.Variety).ThenInclude(item => item!.Crop)
            .Where(item => item.Status == "Completed" && item.HarvestedArea > 0 && item.HarvestWeight != null)
            .ToListAsync();
        ViewBag.Years = allExperiments.Where(item => item.EndDate.HasValue)
            .Select(item => item.EndDate!.Value.Year).Distinct().OrderByDescending(item => item).ToList();
        ViewBag.Crops = await _context.Crops.OrderBy(item => item.Name).ToListAsync();
        ViewBag.Fields = await _context.Fields.OrderBy(item => item.Name).ToListAsync();
        ViewBag.Year = year;
        ViewBag.CropId = cropId;
        ViewBag.FieldId = fieldId;

        var results = allExperiments.Where(item =>
            (!year.HasValue || item.EndDate?.Year == year) &&
            (!cropId.HasValue || item.Variety?.CropId == cropId) &&
            (!fieldId.HasValue || item.FieldId == fieldId)).ToList();
        return View(results);
    }
}
