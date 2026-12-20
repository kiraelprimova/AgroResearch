using AgroResearch.Data;
using AgroResearch.Models;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AgroResearch.Controllers;

[Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme)]
[Route("mvc/catalog")]
public class CatalogPageController : Controller
{
    private readonly ApplicationDbContext _context;

    public CatalogPageController(ApplicationDbContext context)
    {
        _context = context;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(string? search, int? cropId)
    {
        ViewBag.Crops = await _context.Crops.OrderBy(crop => crop.Name).ToListAsync();
        var query = _context.Varieties.Include(variety => variety.Crop).AsQueryable();
        if (!string.IsNullOrWhiteSpace(search)) query = query.Where(item => item.Name.Contains(search));
        if (cropId.HasValue) query = query.Where(item => item.CropId == cropId.Value);
        var varieties = await query.OrderBy(variety => variety.Name).ToListAsync();
        ViewBag.Search = search;
        ViewBag.CropId = cropId;
        return View(varieties);
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPost("crop")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveCrop(int? id, string name, string? description)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 150)
        {
            TempData["Error"] = "Укажите название культуры длиной до 150 символов.";
            return RedirectToAction(nameof(Index));
        }

        name = name.Trim();
        if (await _context.Crops.AnyAsync(crop => crop.Name == name && crop.Id != id))
        {
            TempData["Error"] = "Культура с таким названием уже существует.";
            return RedirectToAction(nameof(Index));
        }

        Crop crop;
        if (id.HasValue)
        {
            var existingCrop = await _context.Crops.FindAsync(id.Value);
            if (existingCrop == null) return NotFound();
            crop = existingCrop;
        }
        else
        {
            crop = new Crop();
            _context.Crops.Add(crop);
        }
        crop.Name = name;
        crop.Description = description;
        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPost("crop/{id:int}/delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteCrop(int id)
    {
        var crop = await _context.Crops.FindAsync(id);
        if (crop == null) return NotFound();
        if (await _context.Varieties.AnyAsync(variety => variety.CropId == id))
        {
            TempData["Error"] = "Нельзя удалить культуру, у которой есть сорта.";
            return RedirectToAction(nameof(Index));
        }
        _context.Crops.Remove(crop);
        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPost("variety")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveVariety(int? id, int cropId, string name, string? description)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 150 || !await _context.Crops.AnyAsync(crop => crop.Id == cropId))
        {
            TempData["Error"] = "Укажите существующую культуру и корректное название сорта.";
            return RedirectToAction(nameof(Index));
        }
        name = name.Trim();
        if (await _context.Varieties.AnyAsync(item => item.CropId == cropId && item.Name == name && item.Id != id))
        {
            TempData["Error"] = "Сорт с таким названием уже существует в этой культуре.";
            return RedirectToAction(nameof(Index));
        }

        Variety variety;
        if (id.HasValue)
        {
            var existingVariety = await _context.Varieties.FindAsync(id.Value);
            if (existingVariety == null) return NotFound();
            if (existingVariety.CropId != cropId && await _context.Experiments.AnyAsync(item => item.VarietyId == id.Value))
            {
                TempData["Error"] = "Нельзя изменить культуру сорта, который используется в опытах.";
                return RedirectToAction(nameof(Index));
            }
            variety = existingVariety;
        }
        else
        {
            variety = new Variety();
            _context.Varieties.Add(variety);
        }
        variety.CropId = cropId;
        variety.Name = name;
        variety.Description = description;
        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPost("variety/{id:int}/delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteVariety(int id)
    {
        var variety = await _context.Varieties.FindAsync(id);
        if (variety == null) return NotFound();
        if (await _context.Experiments.AnyAsync(item => item.VarietyId == id))
        {
            TempData["Error"] = "Сорт используется в опытах.";
            return RedirectToAction(nameof(Index));
        }
        _context.Varieties.Remove(variety);
        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }
}
