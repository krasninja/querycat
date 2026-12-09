using System.Globalization;
using QueryCat.Backend.Core.Types;

namespace QueryCat.Backend.Addons.Formatters;

/// <summary>
/// Parsers for the standard Grok date/time patterns that cannot be handled with
/// the .NET exact formats: month and day names, time zone abbreviations, missing year.
/// </summary>
internal static class GrokDateTimeParser
{
    private enum Part
    {
        DayName,
        MonthName,
        MonthDay,
        Year,
        Time,
        TimeZone,
    }

    /// <summary>
    /// DATE pattern formats. US formats go first, the same way they are ordered in the pattern.
    /// </summary>
    internal static readonly string[] DateFormats = ["M/d/yyyy", "M-d-yyyy", "d.M.yyyy", "d/M/yyyy", "d-M-yyyy"];

    // DATESTAMP_RFC822, "Wed Dec 9 2026 14:03:11 UTC".
    private static readonly Part[] _rfc822Layout =
        [Part.DayName, Part.MonthName, Part.MonthDay, Part.Year, Part.Time, Part.TimeZone];

    // DATESTAMP_OTHER, "Wed Dec 9 14:03:11 UTC 2026".
    private static readonly Part[] _otherLayout =
        [Part.DayName, Part.MonthName, Part.MonthDay, Part.Time, Part.TimeZone, Part.Year];

    // HTTPDERROR_DATE, "Wed Dec 09 14:03:11.123456 2026".
    private static readonly Part[] _httpdErrorLayout =
        [Part.DayName, Part.MonthName, Part.MonthDay, Part.Time, Part.Year];

    // SYSLOGTIMESTAMP, "Dec  9 14:03:11".
    private static readonly Part[] _syslogLayout =
        [Part.MonthName, Part.MonthDay, Part.Time];

    // English and German names accepted by the MONTH pattern.
    private static readonly Dictionary<string, int>.AlternateLookup<ReadOnlySpan<char>> _months =
        new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["Jan"] = 1, ["January"] = 1, ["Januar"] = 1,
            ["Feb"] = 2, ["February"] = 2, ["Februar"] = 2,
            ["Mar"] = 3, ["March"] = 3, ["Mär"] = 3, ["März"] = 3, ["Mrz"] = 3,
            ["Apr"] = 4, ["April"] = 4,
            ["May"] = 5, ["Mai"] = 5,
            ["Jun"] = 6, ["June"] = 6, ["Juni"] = 6,
            ["Jul"] = 7, ["July"] = 7, ["Juli"] = 7,
            ["Aug"] = 8, ["August"] = 8,
            ["Sep"] = 9, ["September"] = 9,
            ["Oct"] = 10, ["October"] = 10, ["Okt"] = 10, ["Oktober"] = 10,
            ["Nov"] = 11, ["November"] = 11,
            ["Dec"] = 12, ["December"] = 12, ["Dez"] = 12, ["Dezember"] = 12,
        }.GetAlternateLookup<ReadOnlySpan<char>>();

    // Abbreviations accepted by the TZ pattern, plus the RFC 822 universal time names.
    private static readonly Dictionary<string, TimeSpan>.AlternateLookup<ReadOnlySpan<char>> _timeZones =
        new Dictionary<string, TimeSpan>(StringComparer.OrdinalIgnoreCase)
        {
            ["UTC"] = TimeSpan.Zero, ["UT"] = TimeSpan.Zero, ["GMT"] = TimeSpan.Zero, ["Z"] = TimeSpan.Zero,
            ["AST"] = TimeSpan.FromHours(-4), ["ADT"] = TimeSpan.FromHours(-3),
            ["EST"] = TimeSpan.FromHours(-5), ["EDT"] = TimeSpan.FromHours(-4),
            ["CST"] = TimeSpan.FromHours(-6), ["CDT"] = TimeSpan.FromHours(-5),
            ["MST"] = TimeSpan.FromHours(-7), ["MDT"] = TimeSpan.FromHours(-6),
            ["PST"] = TimeSpan.FromHours(-8), ["PDT"] = TimeSpan.FromHours(-7),
        }.GetAlternateLookup<ReadOnlySpan<char>>();

    private struct DateTimeParts
    {
        public int Year;

        public int Month;

        public int Day;

        public TimeSpan Time;

        public TimeSpan Offset;
    }

    /// <summary>
    /// Parse DATESTAMP_RFC822 value, for example "Wed Dec 9 2026 14:03:11 UTC".
    /// </summary>
    /// <param name="input">Input string.</param>
    /// <returns>Timestamp or NULL.</returns>
    public static VariantValue ParseRfc822(ReadOnlySpan<char> input) => ParseWithLayout(input, _rfc822Layout);

    /// <summary>
    /// Parse DATESTAMP_OTHER value, for example "Wed Dec 9 14:03:11 UTC 2026".
    /// </summary>
    /// <param name="input">Input string.</param>
    /// <returns>Timestamp or NULL.</returns>
    public static VariantValue ParseOther(ReadOnlySpan<char> input) => ParseWithLayout(input, _otherLayout);

    /// <summary>
    /// Parse HTTPDERROR_DATE value (Apache error log), for example "Wed Dec 09 14:03:11.123456 2026".
    /// </summary>
    /// <param name="input">Input string.</param>
    /// <returns>Timestamp or NULL.</returns>
    public static VariantValue ParseHttpdError(ReadOnlySpan<char> input) => ParseWithLayout(input, _httpdErrorLayout);

    /// <summary>
    /// Parse SYSLOGTIMESTAMP value, for example "Dec  9 14:03:11". The value has no year, so the year
    /// of <paramref name="now" /> is used. If the date is ahead of <paramref name="now" /> (December logs
    /// read in January) the previous year is used.
    /// </summary>
    /// <param name="input">Input string.</param>
    /// <param name="now">Current time.</param>
    /// <returns>Timestamp or NULL.</returns>
    public static VariantValue ParseSyslogTimestamp(ReadOnlySpan<char> input, DateTimeOffset now)
    {
        if (!TryParseParts(input, _syslogLayout, out var parts))
        {
            return VariantValue.Null;
        }

        var nowUtc = now.ToUniversalTime();
        parts.Year = nowUtc.Year;
        // Allow one day ahead to tolerate clock skew and time zones differences.
        if (TryCreate(parts, out var result) && result <= nowUtc.AddDays(1))
        {
            return new VariantValue(result);
        }
        parts.Year--;
        if (TryCreate(parts, out result))
        {
            return new VariantValue(result);
        }
        return VariantValue.Null;
    }

    /// <summary>
    /// Parse DATESTAMP value (DATE and TIME separated by space or dash), for example "12/9/2026 14:03:11".
    /// </summary>
    /// <param name="input">Input string.</param>
    /// <returns>Timestamp or NULL.</returns>
    public static VariantValue ParseDateStamp(ReadOnlySpan<char> input)
    {
        input = input.Trim();
        var colonIndex = input.IndexOf(':');
        if (colonIndex < 0)
        {
            return VariantValue.Null;
        }
        var separatorIndex = input[..colonIndex].LastIndexOfAny(' ', '-');
        if (separatorIndex < 0)
        {
            return VariantValue.Null;
        }

        var datePart = input[..separatorIndex];
        if (!DateTime.TryParseExact(datePart, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            && !DateTime.TryParse(datePart, CultureInfo.InvariantCulture, DateTimeStyles.None, out date))
        {
            return VariantValue.Null;
        }
        if (!TryParseTime(input[(separatorIndex + 1)..], out var time))
        {
            return VariantValue.Null;
        }

        return new VariantValue(new DateTimeOffset(date.Date + time, TimeSpan.Zero));
    }

    private static VariantValue ParseWithLayout(ReadOnlySpan<char> input, ReadOnlySpan<Part> layout)
    {
        if (TryParseParts(input, layout, out var parts) && TryCreate(parts, out var result))
        {
            return new VariantValue(result);
        }
        return VariantValue.Null;
    }

    private static bool TryParseParts(ReadOnlySpan<char> input, ReadOnlySpan<Part> layout, out DateTimeParts parts)
    {
        parts = default;
        var index = 0;
        foreach (var range in input.Split(' '))
        {
            var token = input[range];
            // Syslog pads single digit days with an extra space: "Dec  9".
            if (token.IsEmpty)
            {
                continue;
            }
            if (index >= layout.Length)
            {
                return false;
            }

            var success = layout[index++] switch
            {
                Part.DayName => true,
                Part.MonthName => _months.TryGetValue(token, out parts.Month),
                Part.MonthDay => int.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out parts.Day),
                Part.Year => TryParseYear(token, out parts.Year),
                Part.Time => TryParseTime(token, out parts.Time),
                Part.TimeZone => _timeZones.TryGetValue(token, out parts.Offset),
                _ => false,
            };
            if (!success)
            {
                return false;
            }
        }
        return index == layout.Length;
    }

    private static bool TryParseYear(ReadOnlySpan<char> token, out int year)
    {
        if (!int.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out year))
        {
            return false;
        }
        if (token.Length == 2)
        {
            year = CultureInfo.InvariantCulture.Calendar.ToFourDigitYear(year);
        }
        return true;
    }

    /// <summary>
    /// Parse TIME pattern value: "H:m", "H:m:s" with optional fraction of a second separated by dot or comma.
    /// </summary>
    private static bool TryParseTime(ReadOnlySpan<char> token, out TimeSpan time)
    {
        time = default;
        Span<Range> ranges = stackalloc Range[4];
        var count = token.Split(ranges, ':');
        if (count is < 2 or > 3)
        {
            return false;
        }

        var seconds = 0;
        var ticks = 0L;
        if (count == 3)
        {
            var secondsToken = token[ranges[2]];
            var fractionIndex = secondsToken.IndexOfAny('.', ',');
            if (fractionIndex > -1)
            {
                var fraction = secondsToken[(fractionIndex + 1)..];
                // TimeSpan precision is 7 digits.
                if (fraction.Length > 7)
                {
                    fraction = fraction[..7];
                }
                if (!long.TryParse(fraction, NumberStyles.None, CultureInfo.InvariantCulture, out ticks))
                {
                    return false;
                }
                for (var i = fraction.Length; i < 7; i++)
                {
                    ticks *= 10;
                }
                secondsToken = secondsToken[..fractionIndex];
            }
            if (!int.TryParse(secondsToken, NumberStyles.None, CultureInfo.InvariantCulture, out seconds))
            {
                return false;
            }
        }

        if (!int.TryParse(token[ranges[0]], NumberStyles.None, CultureInfo.InvariantCulture, out var hours)
            || !int.TryParse(token[ranges[1]], NumberStyles.None, CultureInfo.InvariantCulture, out var minutes)
            || hours > 23 || minutes > 59 || seconds > 59)
        {
            return false;
        }

        time = new TimeSpan(hours, minutes, seconds) + TimeSpan.FromTicks(ticks);
        return true;
    }

    private static bool TryCreate(in DateTimeParts parts, out DateTimeOffset result)
    {
        result = default;
        // Keep a year margin so the time zone offset adjustment cannot overflow.
        if (parts.Year is < 2 or > 9998
            || parts.Month is < 1 or > 12
            || parts.Day < 1
            || parts.Day > DateTime.DaysInMonth(parts.Year, parts.Month))
        {
            return false;
        }

        var local = new DateTime(parts.Year, parts.Month, parts.Day) + parts.Time;
        result = new DateTimeOffset(local, parts.Offset).ToUniversalTime();
        return true;
    }
}
