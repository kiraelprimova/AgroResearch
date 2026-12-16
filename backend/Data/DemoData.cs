using System.Text.Json;
using AgroResearch.Models;
using AgroResearch.Services;

namespace AgroResearch.Data;

public static class DemoData
{
    // Учебные записи и первая учётная запись сохраняются в одной транзакции.
    public static async Task SeedAsync(ApplicationDbContext db, User user, string webRootPath)
    {
        var crops = new List<Crop>
        {
            new() { Name = "Горох", Description = "Зернобобовая культура." },
            new() { Name = "Пшеница", Description = "Зерновая культура, в подборке представлены яровые сорта." },
            new() { Name = "Рожь", Description = "Зерновая культура, в подборке представлены озимые сорта." },
            new() { Name = "Ячмень", Description = "Зерновая культура, в подборке представлены яровые сорта." },
            new() { Name = "Овёс", Description = "Зерновая культура, в подборке представлены яровые сорта." },
            new() { Name = "Гречиха", Description = "Крупяная культура." }
        };
        db.Crops.AddRange(crops);

        var varieties = new List<Variety>();
        var varietyGroups = new[]
        {
            new[] { "Вельвет", "Ямальский", "Джекпот", "Ямал" },
            new[] { "Ирень", "Злата", "Уралосибирская" },
            new[] { "Памяти Кунакбаева", "Чулпан 7", "Чулпан 9" },
            new[] { "Маргрет", "Надёжный", "Рапид" },
            new[] { "Лев", "Яков", "Фристайл" },
            new[] { "Землячка", "Даша", "Жданка" }
        };
        var sources = new[]
        {
            "https://rosselhoscenter.ru/ob-uchrezhdenii/filialy/sibirskiy/omskaya-oblast/semena-otechestvennoy-selektsii-v-prioritete-u-omskikh-agrariev/",
            "https://rosselhoscenter.ru/ob-uchrezhdenii/filialy/uralskiy/sverdlovskaya-oblast/pshenitsa-myagkaya-yarovaya-sorta-lidery-2025-goda-v-sverdlovskoy-oblasti/ ; https://rosselhoscenter.ru/ob-uchrezhdenii/filialy/sibirskiy/omskaya-oblast/semena-otechestvennoy-selektsii-v-prioritete-u-omskikh-agrariev/",
            "https://rosselhoscenter.ru/ob-uchrezhdenii/filialy/privolzhskiy/respublika-bashkortostan/v-respublike-bashkortostan-sev-ozimykh-kultur-pod-urozhay-2025-goda-proveden-konditsionnymi-semenami/",
            "https://molochnoe.ru/resources/files/nauka/sborniki/sbornik_4_2024.pdf#page=54",
            "https://molochnoe.ru/resources/files/nauka/sborniki/sbornik_4_2024.pdf#page=54",
            "https://rosselhoscenter.ru/ob-uchrezhdenii/filialy/sibirskiy/respublika-khakasiya/samye-vostrebovannye-sorta-selkhozkultur-po-obemam-vyseva-v-khakasii-v-2024-godu/"
        };
        for (var cropIndex = 0; cropIndex < crops.Count; cropIndex++)
        {
            foreach (var name in varietyGroups[cropIndex])
            {
                varieties.Add(new Variety
                {
                    Crop = crops[cropIndex],
                    Name = name,
                    Description = "Название сорта по открытому источнику: " + sources[cropIndex]
                });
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
                Description = "Участок используется для размещения полевых опытов и наблюдения за посевами.",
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
            var winter = variety.Crop == crops[2];
            var sowingDate = winter ? new DateOnly(year - 1, 9, 5 + index % 10) : new DateOnly(year, 5, 5 + index % 10);
            var sowingArea = 2m + index % 5 * 0.5m;
            var harvestedArea = sowingArea - 0.2m;
            var yield = 20m + index % 13 * 1.5m;
            var experiment = new Experiment
            {
                Field = fields[index % fields.Count],
                Variety = variety,
                User = user,
                Name = $"{variety.Crop!.Name} · {variety.Name} · {fields[index % fields.Count].Name} · {year}",
                Purpose = "Оценка развития посевов и урожайности сорта в полевых условиях.",
                Description = "Сравнение развития растений и показателей урожайности в течение сезона.",
                SowingDate = sowingDate,
                PlannedEndDate = new DateOnly(year, isActive ? 12 : 9, 20),
                SowingArea = sowingArea,
                Status = isCompleted ? "Completed" : isActive ? "InProgress" : "Planned",
                EndDate = isCompleted ? new DateOnly(year, 9, 10) : null,
                HarvestedArea = isCompleted ? harvestedArea : null,
                HarvestWeight = isCompleted ? harvestedArea * yield * 100m : null,
                Conclusion = isCompleted ? "Урожайность определена по массе собранного урожая и площади уборки." : null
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
                    ObservationDate = (experiment.Variety!.Crop == crops[2] ? new DateOnly(experiment.SowingDate.Year + 1, 5, 1) : experiment.SowingDate).AddDays(18 + visit * 18),
                    PlantHeight = 12m + visit * 13m + index % 9,
                    SoilMoisture = 42m + (index + visit * 3) % 25,
                    PlantCondition = conditions[(index + visit) % conditions.Length],
                    Notes = "Осмотр посевов и оценка состояния растений."
                });
            }
        }
        await db.SaveChangesAsync();
    }
}
