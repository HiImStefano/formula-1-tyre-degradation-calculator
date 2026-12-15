using System.Globalization;
using System.Net;
using Microsoft.AspNetCore.Components;

namespace TyreDeg.Web.Components;

public partial class LineChart
{
    private static MarkupString Text(string cls, double x, double y, string anchor, string content, string? transform = null)
    {
        var t = transform is null ? "" : $" transform=\"{transform}\"";
        return new MarkupString(
            $"<text class=\"{cls}\" x=\"{F(x)}\" y=\"{F(y)}\" text-anchor=\"{anchor}\"{t}>{WebUtility.HtmlEncode(content)}</text>");
    }

    /// <summary>Points up to and including the first one above the clip, so a cliff line stops at the chart edge.</summary>
    private IEnumerable<(double X, double Y)> Visible(IReadOnlyList<(double X, double Y)> points)
    {
        foreach (var p in points)
        {
            yield return p;
            if (YMaxClip is { } clip && p.Y > clip) yield break;
        }
    }

    private static string F(double v) => v.ToString("0.#", CultureInfo.InvariantCulture);

    private static List<double> Ticks(double min, double max, int count)
    {
        var raw = (max - min) / count;
        var mag = Math.Pow(10, Math.Floor(Math.Log10(raw)));
        var step = new[] { 1, 2, 2.5, 5, 10 }.Select(m => m * mag).First(s => s >= raw);
        var list = new List<double>();
        for (var v = Math.Ceiling(min / step) * step; v <= max + 1e-9; v += step)
        {
            var tick = Math.Round(v, 6);
            list.Add(tick == 0 ? 0 : tick); // avoid "-0"
        }
        return list;
    }
}
