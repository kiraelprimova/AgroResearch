using System.Security.Claims;
using AgroResearch.Data;
using AgroResearch.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AgroResearch.Controllers;

[ApiController]
[Authorize]
[Route("api")]
public class ExperimentsController : ControllerBase
{
    private readonly ApplicationDbContext _context;

    public ExperimentsController(ApplicationDbContext context)
    {
        _context = context;
    }

    public record ExperimentRequest(string Name, string Purpose, string? Description, int FieldId, int VarietyId, DateOnly SowingDate, DateOnly? PlannedEndDate, decimal SowingArea);
    public record CompleteRequest(DateOnly EndDate, decimal HarvestedArea, decimal HarvestWeight, string? Conclusion);
    public record ObservationRequest(DateOnly ObservationDate, decimal PlantHeight, decimal SoilMoisture, string PlantCondition, string? Notes);

    private IQueryable<Experiment> ExperimentsWithDetails()
    {
        return _context.Experiments.Include(item => item.Field)
            .Include(item => item.User)
            .Include(item => item.Variety).ThenInclude(item => item!.Crop);
    }

    [HttpGet("experiments")]
    public async Task<IActionResult> List()
    {
        var experiments = await ExperimentsWithDetails().OrderByDescending(item => item.CreatedAt).ToListAsync();
        return Ok(experiments);
    }

    [HttpGet("experiments/{id:int}")]
    public async Task<IActionResult> Get(int id)
    {
        var experiment = await ExperimentsWithDetails().SingleOrDefaultAsync(item => item.Id == id);
        if (experiment == null) return NotFound();
        return Ok(experiment);
    }

    [HttpPost("experiments")]
    public async Task<IActionResult> Add(ExperimentRequest request)
    {
        return await Save(null, request);
    }

    [HttpPut("experiments/{id:int}")]
    public async Task<IActionResult> Edit(int id, ExperimentRequest request)
    {
        var experiment = await _context.Experiments.Include(e => e.User).SingleOrDefaultAsync(e => e.Id == id);
        if (experiment == null) return NotFound();
        return await Save(experiment, request);
    }

    private async Task<IActionResult> Save(Experiment? experiment, ExperimentRequest request)
    {
        if (experiment != null && experiment.Status == "Completed")
        {
            return Conflict(new { message = "Завершённый опыт нельзя изменить." });
        }

        var field = await _context.Fields.FindAsync(request.FieldId);
        if (field == null || !await _context.Varieties.AnyAsync(item => item.Id == request.VarietyId) ||
            string.IsNullOrWhiteSpace(request.Name) || request.Name.Length > 200 ||
            string.IsNullOrWhiteSpace(request.Purpose) || request.SowingDate == default ||
            request.SowingArea <= 0 || request.SowingArea > field.Area || request.PlannedEndDate < request.SowingDate)
        {
            return BadRequest(new { message = "Проверьте обязательные поля, даты и площадь посева." });
        }
        if (experiment != null && await _context.Observations.AnyAsync(item =>
            item.ExperimentId == experiment.Id && item.ObservationDate < request.SowingDate))
        {
            return BadRequest(new { message = "Дата посева позже существующего наблюдения." });
        }

        var isNew = experiment == null;
        if (experiment == null)
        {
            if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)) return Unauthorized();
            experiment = new Experiment { UserId = userId, User = await _context.Users.FindAsync(userId) };
            _context.Experiments.Add(experiment);
        }
        experiment.Name = request.Name.Trim();
        experiment.Purpose = request.Purpose.Trim();
        experiment.Description = request.Description;
        experiment.FieldId = request.FieldId;
        experiment.VarietyId = request.VarietyId;
        experiment.SowingDate = request.SowingDate;
        experiment.PlannedEndDate = request.PlannedEndDate;
        experiment.SowingArea = request.SowingArea;
        await _context.SaveChangesAsync();
        if (isNew) return StatusCode(201, experiment);
        return Ok(experiment);
    }

    [HttpDelete("experiments/{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var experiment = await _context.Experiments.Include(e => e.User).SingleOrDefaultAsync(e => e.Id == id);
        if (experiment == null) return NotFound();
        _context.Experiments.Remove(experiment);
        await _context.SaveChangesAsync();
        return NoContent();
    }

    [HttpPatch("experiments/{id:int}/start")]
    public async Task<IActionResult> Start(int id)
    {
        var experiment = await _context.Experiments.Include(e => e.User).SingleOrDefaultAsync(e => e.Id == id);
        if (experiment == null) return NotFound();
        if (experiment.Status != "Planned")
        {
            return Conflict(new { message = "Опыт уже начат." });
        }
        experiment.Status = "InProgress";
        await _context.SaveChangesAsync();
        return Ok(experiment);
    }

    [HttpPatch("experiments/{id:int}/complete")]
    public async Task<IActionResult> Complete(int id, CompleteRequest request)
    {
        var experiment = await _context.Experiments.Include(e => e.User).SingleOrDefaultAsync(e => e.Id == id);
        if (experiment == null) return NotFound();
        if (experiment.Status != "InProgress")
        {
            return Conflict(new { message = "Опыт не находится в процессе." });
        }
        if (request.EndDate < experiment.SowingDate || request.HarvestedArea <= 0 ||
            request.HarvestedArea > experiment.SowingArea || request.HarvestWeight < 0 ||
            await _context.Observations.AnyAsync(item => item.ExperimentId == id && item.ObservationDate > request.EndDate))
        {
            return BadRequest(new { message = "Проверьте дату, площадь и массу урожая." });
        }
        experiment.EndDate = request.EndDate;
        experiment.HarvestedArea = request.HarvestedArea;
        experiment.HarvestWeight = request.HarvestWeight;
        experiment.Conclusion = request.Conclusion;
        experiment.Status = "Completed";
        await _context.SaveChangesAsync();
        return Ok(new { experiment, yield = request.HarvestWeight / request.HarvestedArea / 100 });
    }

    [HttpGet("experiments/{id:int}/observations")]
    public async Task<IActionResult> Observations(int id)
    {
        if (!await _context.Experiments.AnyAsync(item => item.Id == id)) return NotFound();
        var observations = await _context.Observations.Where(item => item.ExperimentId == id)
            .OrderBy(item => item.ObservationDate).ToListAsync();
        return Ok(observations);
    }

    [HttpPost("experiments/{id:int}/observations")]
    public async Task<IActionResult> AddObservation(int id, ObservationRequest request)
    {
        return await SaveObservation(id, null, request);
    }

    [HttpPut("observations/{id:int}")]
    public async Task<IActionResult> EditObservation(int id, ObservationRequest request)
    {
        var observation = await _context.Observations.FindAsync(id);
        if (observation == null) return NotFound();
        return await SaveObservation(observation.ExperimentId, observation, request);
    }

    private async Task<IActionResult> SaveObservation(int experimentId, Observation? observation, ObservationRequest request)
    {
        var experiment = await _context.Experiments.FindAsync(experimentId);
        if (experiment == null) return NotFound();
        if (experiment.Status != "InProgress")
        {
            return Conflict(new { message = "Наблюдения можно изменять только в активном опыте." });
        }
        var conditions = new[] { "Хорошее", "Удовлетворительное", "Плохое" };
        if (request.ObservationDate < experiment.SowingDate || request.PlantHeight < 0 ||
            request.SoilMoisture < 0 || request.SoilMoisture > 100 || !conditions.Contains(request.PlantCondition))
        {
            return BadRequest(new { message = "Проверьте дату и значения наблюдения." });
        }

        var isNew = observation == null;
        if (observation == null)
        {
            observation = new Observation { ExperimentId = experimentId };
            _context.Observations.Add(observation);
        }
        observation.ObservationDate = request.ObservationDate;
        observation.PlantHeight = request.PlantHeight;
        observation.SoilMoisture = request.SoilMoisture;
        observation.PlantCondition = request.PlantCondition;
        observation.Notes = request.Notes;
        await _context.SaveChangesAsync();
        if (isNew) return StatusCode(201, observation);
        return Ok(observation);
    }

    [HttpDelete("observations/{id:int}")]
    public async Task<IActionResult> DeleteObservation(int id)
    {
        var observation = await _context.Observations.Include(item => item.Experiment)
            .SingleOrDefaultAsync(item => item.Id == id);
        if (observation == null) return NotFound();
        if (observation.Experiment!.Status != "InProgress")
        {
            return Conflict(new { message = "Журнал доступен только для чтения." });
        }
        _context.Observations.Remove(observation);
        await _context.SaveChangesAsync();
        return NoContent();
    }
}
