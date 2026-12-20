using AgroResearch.Data;
using AgroResearch.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AgroResearch.Controllers;

[ApiController]
[Authorize]
[Route("api")]
public class CatalogController : ControllerBase
{
    private readonly ApplicationDbContext _context;

    public CatalogController(ApplicationDbContext context)
    {
        _context = context;
    }

    public record CropRequest(string Name, string? Description);
    public record VarietyRequest(int CropId, string Name, string? Description);

    [HttpGet("crops")]
    public async Task<IActionResult> Crops()
    {
        var crops = await _context.Crops.OrderBy(item => item.Name).ToListAsync();
        return Ok(crops);
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPost("crops")]
    public async Task<IActionResult> AddCrop(CropRequest request)
    {
        return await SaveCrop(null, request);
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPut("crops/{id:int}")]
    public async Task<IActionResult> EditCrop(int id, CropRequest request)
    {
        var crop = await _context.Crops.FindAsync(id);
        if (crop == null) return NotFound();
        return await SaveCrop(crop, request);
    }

    private async Task<IActionResult> SaveCrop(Crop? crop, CropRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Length > 150)
        {
            return BadRequest(new { message = "Укажите название культуры." });
        }
        var name = request.Name.Trim();
        if (await _context.Crops.AnyAsync(item => item.Name == name && (crop == null || item.Id != crop.Id)))
        {
            return Conflict(new { message = "Культура уже существует." });
        }

        var isNew = crop == null;
        if (crop == null)
        {
            crop = new Crop();
            _context.Crops.Add(crop);
        }
        crop.Name = name;
        crop.Description = request.Description;
        await _context.SaveChangesAsync();
        if (isNew) return StatusCode(201, crop);
        return Ok(crop);
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpDelete("crops/{id:int}")]
    public async Task<IActionResult> DeleteCrop(int id)
    {
        var crop = await _context.Crops.FindAsync(id);
        if (crop == null) return NotFound();
        if (await _context.Varieties.AnyAsync(item => item.CropId == id))
        {
            return Conflict(new { message = "У культуры есть сорта." });
        }
        _context.Crops.Remove(crop);
        await _context.SaveChangesAsync();
        return NoContent();
    }

    [HttpGet("varieties")]
    public async Task<IActionResult> Varieties()
    {
        var varieties = await _context.Varieties.Include(item => item.Crop).OrderBy(item => item.Name).ToListAsync();
        return Ok(varieties);
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPost("varieties")]
    public async Task<IActionResult> AddVariety(VarietyRequest request)
    {
        return await SaveVariety(null, request);
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPut("varieties/{id:int}")]
    public async Task<IActionResult> EditVariety(int id, VarietyRequest request)
    {
        var variety = await _context.Varieties.FindAsync(id);
        if (variety == null) return NotFound();
        return await SaveVariety(variety, request);
    }

    private async Task<IActionResult> SaveVariety(Variety? variety, VarietyRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Length > 150 ||
            !await _context.Crops.AnyAsync(item => item.Id == request.CropId))
        {
            return BadRequest(new { message = "Укажите название и существующую культуру." });
        }
        if (variety != null && variety.CropId != request.CropId &&
            await _context.Experiments.AnyAsync(item => item.VarietyId == variety.Id))
        {
            return Conflict(new { message = "Нельзя изменить культуру используемого сорта." });
        }
        var name = request.Name.Trim();
        if (await _context.Varieties.AnyAsync(item => item.CropId == request.CropId &&
            item.Name == name && (variety == null || item.Id != variety.Id)))
        {
            return Conflict(new { message = "Сорт уже существует." });
        }

        var isNew = variety == null;
        if (variety == null)
        {
            variety = new Variety();
            _context.Varieties.Add(variety);
        }
        variety.Name = name;
        variety.Description = request.Description;
        variety.CropId = request.CropId;
        await _context.SaveChangesAsync();
        if (isNew) return StatusCode(201, variety);
        return Ok(variety);
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpDelete("varieties/{id:int}")]
    public async Task<IActionResult> DeleteVariety(int id)
    {
        var variety = await _context.Varieties.FindAsync(id);
        if (variety == null) return NotFound();
        if (await _context.Experiments.AnyAsync(item => item.VarietyId == id))
        {
            return Conflict(new { message = "Сорт используется в опытах." });
        }
        _context.Varieties.Remove(variety);
        await _context.SaveChangesAsync();
        return NoContent();
    }
}
