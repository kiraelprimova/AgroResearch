using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using AgroResearch.Models;
using AgroResearch.Services;

namespace AgroResearch.Data;

public static class InitialData
{
    public static async Task EnsureAdminAsync(ApplicationDbContext db, IPasswordHasher<User> hasher,
        IConfiguration config, string webRootPath)
    {
        if (await db.Users.AnyAsync(u => u.Role == Roles.Admin)) return;
        var email = config["ADMIN_EMAIL"]?.Trim().ToLowerInvariant();
        var name = config["ADMIN_FULLNAME"]?.Trim();
        var password = config["ADMIN_PASSWORD"];
        if (string.IsNullOrWhiteSpace(email) || email.Length > 254 || !new EmailAddressAttribute().IsValid(email)
            || string.IsNullOrWhiteSpace(name) || name.Length > 150
            || string.IsNullOrWhiteSpace(password) || password.Length < 8)
            throw new InvalidOperationException("Для первого запуска задайте ADMIN_EMAIL, ADMIN_FULLNAME и ADMIN_PASSWORD (от 8 символов).");

        await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync();
            if (await db.Users.AnyAsync(u => u.Role == Roles.Admin)) return;
            // Единственная запись прежней версии сохраняет идентификатор и связанные опыты.
            var admin = await db.Users.OrderBy(u => u.Id).FirstOrDefaultAsync(u => u.PasswordHash == "");
            var isNew = admin == null;
            if (admin == null)
            {
                admin = new User();
                db.Users.Add(admin);
            }
            admin.Email = email;
            var parts = name.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            admin.LastName = parts.Length > 1 ? parts[0] : "";
            admin.FirstName = parts.Length > 1 ? parts[1] : parts[0];
            admin.MiddleName = parts.ElementAtOrDefault(2);
            admin.Role = Roles.Admin;
            admin.PasswordHash = hasher.HashPassword(admin, password);
            if (isNew && config.GetValue<bool>("SEED_SAMPLE_DATA") && !await db.Fields.AnyAsync())
                await SeedAsync(db, admin, webRootPath);
            else
                await db.SaveChangesAsync();
            await transaction.CommitAsync();
        });
    }

    private record CropText(string Description, Dictionary<string, string> Varieties);
    private record ExperimentText(string Purpose, string Description, string? Conclusion, string[] Notes);
    private record SampleData(Dictionary<string, string> Fields, Dictionary<string, CropText> Crops,
        Dictionary<string, ExperimentText> Experiments);

    private static async Task SeedAsync(ApplicationDbContext db, User user, string webRootPath)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Data", "sample-data.json");
        var data = JsonSerializer.Deserialize<SampleData>(await File.ReadAllTextAsync(path))
            ?? throw new InvalidOperationException("Не найдены описания посевов.");
        var varieties = new List<Variety>();
        foreach (var (cropName, info) in data.Crops)
        {
            var crop = new Crop { Name = cropName, Description = info.Description };
            foreach (var (name, description) in info.Varieties)
            {
                varieties.Add(new Variety { Crop = crop, Name = name, Description = description });
            }
        }
        db.Varieties.AddRange(varieties);

        var soilTypes = new[] { "Чернозём", "Серая лесная почва", "Суглинистая почва" };
        var fieldNames = new[] { "Северное", "Берёзовое", "Луговое", "Заречное", "Восточное", "Степное", "Рябиновое", "Долинное", "Южное", "Полевое", "Приозёрное", "Западное" };
        using var fieldData = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(webRootPath, "data", "farmland.geojson")));
        var features = fieldData.RootElement.GetProperty("features");
        if (features.GetArrayLength() != fieldNames.Length) throw new InvalidOperationException("Некорректный набор контуров полей.");
        var fields = new List<Field>();
        for (var index = 0; index < 12; index++)
        {
            var geometry = features[index].GetProperty("geometry").GetRawText();
            fields.Add(new Field
            {
                Name = fieldNames[index],
                Location = "Республика Башкортостан, Чишминский район",
                SoilType = soilTypes[index % soilTypes.Length],
                Description = data.Fields[fieldNames[index]],
                Geometry = geometry,
                Area = GeometryService.Area(geometry)
            });
        }
        db.Fields.AddRange(fields);

        var experiments = new List<Experiment>();
        for (var index = 0; index < 32; index++)
        {
            var isCompleted = index < 20;
            var isActive = index >= 20 && index < 28;
            var year = isCompleted ? 2022 + index % 5 : isActive ? 2026 : 2027;
            var variety = varieties[index % varieties.Count];
            var winter = variety.Crop!.Name == "Рожь";
            var sowingDate = winter ? new DateOnly(year - 1, 9, 5 + index % 10) : new DateOnly(year, 5, 5 + index % 10);
            var sowingArea = 2m + index % 5 * 0.5m;
            var harvestedArea = sowingArea - 0.2m;
            var yield = 20m + index % 13 * 1.5m;
            var name = $"{variety.Crop.Name}, {variety.Name}, {fields[index % fields.Count].Name}, {year}";
            var text = data.Experiments[name];
            var experiment = new Experiment
            {
                Field = fields[index % fields.Count],
                Variety = variety,
                User = user,
                Name = name,
                Purpose = text.Purpose,
                Description = text.Description,
                SowingDate = sowingDate,
                PlannedEndDate = new DateOnly(year, isActive ? 12 : 9, 20),
                SowingArea = sowingArea,
                Status = isCompleted ? "Completed" : isActive ? "InProgress" : "Planned",
                EndDate = isCompleted ? new DateOnly(year, 9, 10) : null,
                HarvestedArea = isCompleted ? harvestedArea : null,
                HarvestWeight = isCompleted ? harvestedArea * yield * 100m : null,
                Conclusion = text.Conclusion
            };
            experiments.Add(experiment);
        }
        db.Experiments.AddRange(experiments);

        var conditions = new[] { "Хорошее", "Удовлетворительное", "Плохое" };
        foreach (var (experiment, index) in experiments.Select((item, index) => (item, index)))
        {
            if (experiment.Status == "Planned") continue;
            for (var visit = 0; visit < 4; visit++)
            {
                db.Observations.Add(new Observation
                {
                    Experiment = experiment,
                    ObservationDate = (experiment.Variety!.Crop!.Name == "Рожь" ? new DateOnly(experiment.SowingDate.Year + 1, 5, 1) : experiment.SowingDate).AddDays(18 + visit * 18),
                    PlantHeight = 12m + visit * 13m + index % 9,
                    SoilMoisture = 42m + (index + visit * 3) % 25,
                    PlantCondition = conditions[(index + visit) % conditions.Length],
                    Notes = data.Experiments[experiment.Name].Notes[visit]
                });
            }
        }
        await db.SaveChangesAsync();
    }
}
