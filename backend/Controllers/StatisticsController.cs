using AgroResearch.Data;
using AgroResearch.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AgroResearch.Controllers;

[ApiController]
[Authorize]
[Route("api")]
public class StatisticsController : ControllerBase
{
    private readonly ApplicationDbContext _context;

    public StatisticsController(ApplicationDbContext context)
    {
        _context = context;
    }

    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard()
    {
        var fields = await _context.Fields.ToListAsync();
        var experiments = await _context.Experiments
            .Include(item => item.Field)
            .Include(item => item.User)
            .Include(item => item.Variety).ThenInclude(item => item!.Crop)
            .OrderByDescending(item => item.CreatedAt)
            .ToListAsync();

        return Ok(new
        {
            fieldCount = fields.Count,
            totalArea = fields.Sum(item => item.Area),
            activeCount = experiments.Count(item => item.Status == "InProgress"),
            completedCount = experiments.Count(item => item.Status == "Completed"),
            latest = experiments.Take(5),
            results = experiments.Where(item => item.Status == "Completed")
                .Select(item => new { item.Id, item.Name, item.AuthorName, yield = item.HarvestWeight / item.HarvestedArea / 100 })
        });
    }

    [HttpGet("analytics/yield")]
    public async Task<IActionResult> Yield(int? year, int? cropId, int? fieldId)
    {
        var query = _context.Experiments.Include(item => item.Field)
            .Include(item => item.User)
            .Include(item => item.Variety).ThenInclude(item => item!.Crop)
            .Where(item => item.Status == "Completed" && item.HarvestedArea > 0);

        if (year.HasValue) query = query.Where(item => item.EndDate!.Value.Year == year);
        if (cropId.HasValue) query = query.Where(item => item.Variety!.CropId == cropId);
        if (fieldId.HasValue) query = query.Where(item => item.FieldId == fieldId);

        var experiments = await query.ToListAsync();
        var results = experiments.Select(item => new
        {
            item.Id, item.Name, item.AuthorName,
            field = item.Field!.Name,
            crop = item.Variety!.Crop!.Name,
            variety = item.Variety.Name,
            item.EndDate,
            yield = item.HarvestWeight!.Value / item.HarvestedArea!.Value / 100
        }).ToList();

        var varieties = results.GroupBy(item => new { item.crop, item.variety })
            .Select(group => new { group.Key.crop, group.Key.variety, yield = group.Average(item => item.yield) });

        return Ok(new
        {
            count = results.Count,
            average = results.Count == 0 ? (decimal?)null : results.Average(item => item.yield),
            maximum = results.Count == 0 ? (decimal?)null : results.Max(item => item.yield),
            varieties,
            results
        });
    }
}
