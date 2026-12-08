using System.Globalization;
using System.Text.RegularExpressions;

namespace BGAPI.Cosmic.Importer.Rules;

/// <summary>
/// The release date of an image page as yyyy-MM-dd (the time is dropped). Forms seen on 2026-11-28:
/// "27 July 2017, 12:00" (ESA/Hubble, ESA/Webb, ESO), "Jan. 28, 2025, 3:57 p.m." and "June 5, 2024" (NOIRLab),
/// "2015:10:30", "2015-10-30T00:00:00-04:00" and "10/30/2015" (NASA). A slash date that can be read two ways is null.
/// </summary>
public static partial class ReleaseDate
{
    [GeneratedRegex(@"^(\d{1,2}) ([A-Za-z]+)\.? (\d{4})")] private static partial Regex DayMonthYear();
    [GeneratedRegex(@"^([A-Za-z]+)\.? (\d{1,2}), (\d{4})")] private static partial Regex MonthDayYear();
    [GeneratedRegex(@"^(\d{4})[-:](\d{2})[-:](\d{2})")] private static partial Regex Iso();
    [GeneratedRegex(@"^(\d{1,2})/(\d{1,2})/(\d{4})$")] private static partial Regex Slash();

    private static readonly string[] Months = ["jan", "feb", "mar", "apr", "may", "jun", "jul", "aug", "sep", "oct", "nov", "dec"];

    public static string? Parse(string? text)
    {
        var t = text?.Trim();
        if (string.IsNullOrEmpty(t)) return null;
        if (DayMonthYear().Match(t) is { Success: true } a) return Make(a.Groups[3].Value, Month(a.Groups[2].Value), a.Groups[1].Value);
        if (MonthDayYear().Match(t) is { Success: true } b) return Make(b.Groups[3].Value, Month(b.Groups[1].Value), b.Groups[2].Value);
        if (Iso().Match(t) is { Success: true } c) return Make(c.Groups[1].Value, int.Parse(c.Groups[2].Value), c.Groups[3].Value);
        if (Slash().Match(t) is { Success: true } s)
        {
            int x = int.Parse(s.Groups[1].Value), y = int.Parse(s.Groups[2].Value);
            if (x > 12 && y <= 12) return Make(s.Groups[3].Value, y, x.ToString(CultureInfo.InvariantCulture));
            if (y > 12 && x <= 12) return Make(s.Groups[3].Value, x, y.ToString(CultureInfo.InvariantCulture));
            if (x == y) return Make(s.Groups[3].Value, x, y.ToString(CultureInfo.InvariantCulture));
        }
        return null;
    }

    private static int Month(string name) =>
        name.Length >= 3 ? Array.IndexOf(Months, name[..3].ToLowerInvariant()) + 1 : 0;

    private static string? Make(string year, int month, string day)
    {
        if (month < 1) return null;
        try { return new DateOnly(int.Parse(year), month, int.Parse(day)).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }
        catch (ArgumentOutOfRangeException) { return null; }
    }
}
