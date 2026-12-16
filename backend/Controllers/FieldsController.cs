using AgroResearch.Data;
using AgroResearch.Models;
using AgroResearch.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AgroResearch.Controllers;

[ApiController]
[Authorize]
[Route("api/fields")]
public class FieldsController : ControllerBase
{
    private readonly ApplicationDbContext _context;

    public FieldsController(ApplicationDbContext context)
    {
        _context = context;
    }

    public record FieldRequest(string Name, string Location, string? SoilType, string Geometry, string? Description);

    [HttpGet]
    public async Task<IActionResult> List()
    {
        var fields = await _context.Fields.Select(field => new
        {
            field.Id, field.Name, field.Location, field.SoilType, field.Area, field.Geometry,
            field.Description, field.CreatedAt,
            ExperimentCount = _context.Experiments.Count(experiment => experiment.FieldId == field.Id)
        }).ToListAsync();
        return Ok(fields);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id)
    {
        var field = await _context.Fields.FindAsync(id);
        if (field == null) return NotFound();
        return Ok(field);
    }

    [HttpPost]
    public async Task<IActionResult> Create(FieldRequest request)
    {
        return await Save(null, request);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, FieldRequest request)
    {
        var field = await _context.Fields.FindAsync(id);
        if (field == null) return NotFound();
        return await Save(field, request);
    }

    private async Task<IActionResult> Save(Field? field, FieldRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.Location) ||
            request.Name.Length > 150 || request.Location.Length > 255 || request.SoilType?.Length > 100)
        {
            return BadRequest(new { message = "Укажите корректные название и местоположение." });
        }

        decimal area;
        try
        {
            area = GeometryService.Area(request.Geometry);
        }
        catch (Exception exception) when (exception is ArgumentException or System.Text.Json.JsonException or InvalidOperationException or IndexOutOfRangeException or KeyNotFoundException or NullReferenceException)
        {
            return BadRequest(new { message = "Некорректная геометрия: " + exception.Message });
        }

        if (field != null && await _context.Experiments.AnyAsync(item => item.FieldId == field.Id && item.SowingArea > area))
        {
            return Conflict(new { message = "Площадь меньше площади связанного опыта." });
        }

        var isNew = field == null;
        if (field == null)
        {
            field = new Field();
            _context.Fields.Add(field);
        }
        field.Name = request.Name.Trim();
        field.Location = request.Location.Trim();
        field.SoilType = request.SoilType;
        field.Geometry = request.Geometry;
        field.Description = request.Description;
        field.Area = area;
        await _context.SaveChangesAsync();

        if (isNew) return CreatedAtAction(nameof(Get), new { id = field.Id }, field);
        return Ok(field);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var field = await _context.Fields.FindAsync(id);
        if (field == null) return NotFound();
        if (await _context.Experiments.AnyAsync(item => item.FieldId == id))
        {
            return Conflict(new { message = "Поле используется в опытах." });
        }
        _context.Fields.Remove(field);
        await _context.SaveChangesAsync();
        return NoContent();
    }
}
