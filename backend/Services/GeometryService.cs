using System.Text.Json;
namespace AgroResearch.Services;
public static class GeometryService
{
    public static decimal Area(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.GetProperty("type").GetString() != "Polygon") throw new ArgumentException("Требуется полигон GeoJSON.");
        var rings = root.GetProperty("coordinates");
        if (rings.GetArrayLength() != 1) throw new ArgumentException("Полигон должен содержать один внешний контур без отверстий.");
        var points = rings[0].EnumerateArray().Select(p => (X: p[0].GetDouble(), Y: p[1].GetDouble())).ToArray();
        if (points.Length < 4 || points[0] != points[^1] || points[..^1].Distinct().Count() < 3 || points.Any(p => !double.IsFinite(p.X) || !double.IsFinite(p.Y) || Math.Abs(p.X) > 180 || Math.Abs(p.Y) > 90)) throw new ArgumentException("Границы поля некорректны.");
        static double Cross((double X,double Y) a, (double X,double Y) b, (double X,double Y) c) => (b.X-a.X)*(c.Y-a.Y)-(b.Y-a.Y)*(c.X-a.X);
        static bool On((double X,double Y) a, (double X,double Y) b, (double X,double Y) p) => Math.Abs(Cross(a,b,p)) < 1e-12 && p.X >= Math.Min(a.X,b.X) && p.X <= Math.Max(a.X,b.X) && p.Y >= Math.Min(a.Y,b.Y) && p.Y <= Math.Max(a.Y,b.Y);
        for (var i = 0; i < points.Length - 1; i++)
        {
            if (points[i] == points[i+1]) throw new ArgumentException("Граница содержит повторные вершины.");
            for (var j = i + 1; j < points.Length - 1; j++)
            {
                if (j == i + 1 || (i == 0 && j == points.Length - 2)) continue;
                var a = points[i]; var b = points[i+1]; var c = points[j]; var d = points[j+1];
                var x = Cross(a,b,c); var y = Cross(a,b,d); var z = Cross(c,d,a); var w = Cross(c,d,b);
                if ((x*y < 0 && z*w < 0) || On(a,b,c) || On(a,b,d) || On(c,d,a) || On(c,d,b)) throw new ArgumentException("Граница поля пересекает сама себя.");
            }
        }
        double sum = 0; const double radians = Math.PI / 180;
        for (int i = 0; i < points.Length - 1; i++) sum += (points[i+1].X-points[i].X)*radians*(2+Math.Sin(points[i].Y*radians)+Math.Sin(points[i+1].Y*radians));
        var area = (decimal)(Math.Abs(sum) * 6371008.8 * 6371008.8 / 2 / 10000);
        if (area < 0.00005m) throw new ArgumentException("Площадь поля должна быть больше нуля.");
        return Math.Round(area, 4);
    }
}
