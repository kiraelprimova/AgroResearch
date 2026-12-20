using System.Security.Claims;
using AgroResearch.Data;
using AgroResearch.Models;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AgroResearch.Controllers;

[Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme)]
[Route("mvc/experiments")]
public class ExperimentPageController : Controller
{
    private readonly ApplicationDbContext _context;

    public ExperimentPageController(ApplicationDbContext context)
    {
        _context = context;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(string? search, string? status, int? cropId, string? sort, string? direction, int page = 1)
    {
        var query = _context.Experiments.Include(item => item.Field)
            .Include(item => item.User)
            .Include(item => item.Variety).ThenInclude(item => item!.Crop).AsQueryable();
        if (!string.IsNullOrWhiteSpace(search)) query = query.Where(item => item.Name.Contains(search));
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(item => item.Status == status);
        if (cropId.HasValue) query = query.Where(item => item.Variety!.CropId == cropId);
        var descending = direction == "desc";
        var ordered = sort switch
        {
            "name" => descending ? query.OrderByDescending(item => item.Name) : query.OrderBy(item => item.Name),
            "field" => descending ? query.OrderByDescending(item => item.Field!.Name) : query.OrderBy(item => item.Field!.Name),
            "crop" => descending ? query.OrderByDescending(item => item.Variety!.Crop!.Name) : query.OrderBy(item => item.Variety!.Crop!.Name),
            "variety" => descending ? query.OrderByDescending(item => item.Variety!.Name) : query.OrderBy(item => item.Variety!.Name),
            "status" => descending ? query.OrderByDescending(item => item.Status) : query.OrderBy(item => item.Status),
            "yield" => descending ? query.OrderByDescending(item => item.HarvestWeight / item.HarvestedArea) : query.OrderBy(item => item.HarvestWeight / item.HarvestedArea),
            "date" => descending ? query.OrderByDescending(item => item.SowingDate) : query.OrderBy(item => item.SowingDate),
            _ => query.OrderByDescending(item => item.CreatedAt)
        };
        var total = await query.CountAsync();
        var pages = Math.Max(1, (int)Math.Ceiling(total / 10.0));
        page = Math.Clamp(page, 1, pages);
        var experiments = await ordered.ThenBy(item => item.Id).Skip((page - 1) * 10).Take(10).ToListAsync();
        ViewBag.Crops = await _context.Crops.OrderBy(item => item.Name).ToListAsync();
        ViewBag.Search = search;
        ViewBag.Status = status;
        ViewBag.CropId = cropId;
        ViewBag.Sort = sort;
        ViewBag.Direction = descending ? "desc" : "asc";
        ViewBag.Page = page;
        ViewBag.Pages = pages;
        ViewBag.Total = total;
        return View(experiments);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Details(int id, string? returnUrl)
    {
        var experiment = await _context.Experiments.Include(item => item.Field)
            .Include(item => item.User)
            .Include(item => item.Variety).ThenInclude(item => item!.Crop)
            .SingleOrDefaultAsync(item => item.Id == id);
        if (experiment == null) return NotFound();
        ViewBag.ReturnUrl = Url.IsLocalUrl(returnUrl) ? returnUrl : "/mvc/experiments";
        ViewBag.Observations = await _context.Observations.Where(item => item.ExperimentId == id)
            .OrderBy(item => item.ObservationDate).ToListAsync();
        return View(experiment);
    }

    [HttpGet("edit")]
    [HttpGet("{id:int}/edit")]
    public async Task<IActionResult> Edit(int? id, int? fieldId, string? returnUrl)
    {
        Experiment experiment;
        if (id.HasValue)
        {
            var existing = await _context.Experiments.FindAsync(id.Value);
            if (existing == null) return NotFound();
            if (existing.Status == "Completed") return Conflict("Завершённый опыт нельзя изменить.");
            experiment = existing;
        }
        else
        {
            experiment = new Experiment { FieldId = fieldId ?? 0 };
        }
        ViewBag.ReturnUrl = Url.IsLocalUrl(returnUrl) ? returnUrl
            : id.HasValue ? $"/mvc/experiments/{id}"
            : fieldId.HasValue ? $"/mvc/fields/{fieldId}" : "/mvc/experiments";
        ViewBag.Fields = await _context.Fields.OrderBy(item => item.Name).ToListAsync();
        ViewBag.Varieties = await _context.Varieties.Include(item => item.Crop).OrderBy(item => item.Name).ToListAsync();
        return View(experiment);
    }

    [HttpPost("save")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(int? id, string name, string purpose, string? description, int fieldId, int varietyId, DateOnly sowingDate, DateOnly? plannedEndDate, decimal sowingArea)
    {
        var field = await _context.Fields.FindAsync(fieldId);
        if (!ModelState.IsValid || field == null || !await _context.Varieties.AnyAsync(item => item.Id == varietyId) ||
            string.IsNullOrWhiteSpace(name) || name.Length > 200 || string.IsNullOrWhiteSpace(purpose) ||
            sowingDate == default || sowingArea <= 0 || sowingArea > field.Area || plannedEndDate < sowingDate)
        {
            TempData["Error"] = "Проверьте обязательные поля, даты и площадь посева.";
            return RedirectToAction(nameof(Edit), new { id });
        }

        Experiment experiment;
        if (id.HasValue)
        {
            var existing = await _context.Experiments.FindAsync(id.Value);
            if (existing == null) return NotFound();
            if (existing.Status == "Completed") return Conflict("Завершённый опыт нельзя изменить.");
            if (await _context.Observations.AnyAsync(item => item.ExperimentId == id && item.ObservationDate < sowingDate))
            {
                TempData["Error"] = "Дата посева позже существующего наблюдения.";
                return RedirectToAction(nameof(Edit), new { id });
            }
            experiment = existing;
        }
        else
        {
            if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)) return Unauthorized();
            experiment = new Experiment { UserId = userId };
            _context.Experiments.Add(experiment);
        }
        experiment.Name = name.Trim();
        experiment.Purpose = purpose.Trim();
        experiment.Description = description;
        experiment.FieldId = fieldId;
        experiment.VarietyId = varietyId;
        experiment.SowingDate = sowingDate;
        experiment.PlannedEndDate = plannedEndDate;
        experiment.SowingArea = sowingArea;
        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Details), new { id = experiment.Id });
    }

    [HttpPost("{id:int}/start")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Start(int id)
    {
        var experiment = await _context.Experiments.FindAsync(id);
        if (experiment == null) return NotFound();
        if (experiment.Status != "Planned") return Conflict("Начать можно только запланированный опыт.");
        experiment.Status = "InProgress";
        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost("{id:int}/complete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Complete(int id, DateOnly endDate, decimal harvestedArea, decimal harvestWeight, string? conclusion)
    {
        var experiment = await _context.Experiments.FindAsync(id);
        if (experiment == null) return NotFound();
        if (experiment.Status != "InProgress") return Conflict("Завершить можно только активный опыт.");
        if (!ModelState.IsValid || endDate < experiment.SowingDate || harvestedArea <= 0 || harvestedArea > experiment.SowingArea || harvestWeight < 0 ||
            await _context.Observations.AnyAsync(item => item.ExperimentId == id && item.ObservationDate > endDate))
        {
            TempData["Error"] = "Проверьте дату завершения, площадь сбора и массу урожая.";
            return RedirectToAction(nameof(Details), new { id });
        }
        experiment.EndDate = endDate;
        experiment.HarvestedArea = harvestedArea;
        experiment.HarvestWeight = harvestWeight;
        experiment.Conclusion = conclusion;
        experiment.Status = "Completed";
        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost("{id:int}/delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, string? returnUrl)
    {
        var experiment = await _context.Experiments.FindAsync(id);
        if (experiment == null) return NotFound();
        _context.Experiments.Remove(experiment);
        await _context.SaveChangesAsync();
        if (Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl!);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("{experimentId:int}/observations/save")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveObservation(int experimentId, int? id, DateOnly observationDate, decimal plantHeight, decimal soilMoisture, string plantCondition, string? notes)
    {
        var experiment = await _context.Experiments.FindAsync(experimentId);
        if (experiment == null) return NotFound();
        if (experiment.Status != "InProgress") return Conflict("Изменять наблюдения можно только в активном опыте.");
        if (!ModelState.IsValid || observationDate < experiment.SowingDate || plantHeight < 0 || soilMoisture < 0 || soilMoisture > 100 ||
            !new[] { "Хорошее", "Удовлетворительное", "Плохое" }.Contains(plantCondition))
        {
            TempData["Error"] = "Проверьте дату и значения наблюдения.";
            return RedirectToAction(nameof(Details), new { id = experimentId });
        }
        Observation observation;
        if (id.HasValue)
        {
            var existing = await _context.Observations.SingleOrDefaultAsync(item => item.Id == id && item.ExperimentId == experimentId);
            if (existing == null) return NotFound();
            observation = existing;
        }
        else
        {
            observation = new Observation { ExperimentId = experimentId };
            _context.Observations.Add(observation);
        }
        observation.ObservationDate = observationDate;
        observation.PlantHeight = plantHeight;
        observation.SoilMoisture = soilMoisture;
        observation.PlantCondition = plantCondition;
        observation.Notes = notes;
        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Details), new { id = experimentId });
    }

    [HttpPost("observations/{id:int}/delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteObservation(int id)
    {
        var observation = await _context.Observations.Include(item => item.Experiment).SingleOrDefaultAsync(item => item.Id == id);
        if (observation == null) return NotFound();
        if (observation.Experiment?.Status != "InProgress") return Conflict("Журнал доступен только для чтения.");
        var experimentId = observation.ExperimentId;
        _context.Observations.Remove(observation);
        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Details), new { id = experimentId });
    }
}
