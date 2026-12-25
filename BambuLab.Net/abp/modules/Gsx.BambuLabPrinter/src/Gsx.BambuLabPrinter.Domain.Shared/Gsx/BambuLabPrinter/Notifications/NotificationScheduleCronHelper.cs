using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Gsx.BambuLabPrinter.Notifications;

public static class NotificationScheduleCronHelper
{
    public const int MaxClauses = 16;

    private static readonly Dictionary<string, int> MonthAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["JAN"] = 1,
        ["FEB"] = 2,
        ["MAR"] = 3,
        ["APR"] = 4,
        ["MAY"] = 5,
        ["JUN"] = 6,
        ["JUL"] = 7,
        ["AUG"] = 8,
        ["SEP"] = 9,
        ["OCT"] = 10,
        ["NOV"] = 11,
        ["DEC"] = 12
    };

    private static readonly Dictionary<string, int> DayOfWeekAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["SUN"] = 0,
        ["MON"] = 1,
        ["TUE"] = 2,
        ["WED"] = 3,
        ["THU"] = 4,
        ["FRI"] = 5,
        ["SAT"] = 6
    };

    public readonly struct ParsedCronClause
    {
        public ulong MinuteMask { get; init; }
        public uint HourMask { get; init; }
        public uint DayOfMonthMask { get; init; }
        public ushort MonthMask { get; init; }
        public byte DayOfWeekMask { get; init; }
        public bool IsDayOfMonthWildcard { get; init; }
        public bool IsMonthWildcard { get; init; }
        public bool IsDayOfWeekWildcard { get; init; }

        public bool IsMatch(DateTime localTime)
        {
            if ((MinuteMask & (1UL << localTime.Minute)) == 0)
            {
                return false;
            }

            if ((HourMask & (1U << localTime.Hour)) == 0)
            {
                return false;
            }

            if ((MonthMask & (1 << localTime.Month)) == 0)
            {
                return false;
            }

            var domMatch = (DayOfMonthMask & (1U << localTime.Day)) != 0;
            var dowMatch = (DayOfWeekMask & (1 << (int)localTime.DayOfWeek)) != 0;

            if (IsDayOfMonthWildcard && IsDayOfWeekWildcard)
            {
                return true;
            }

            if (IsDayOfMonthWildcard)
            {
                return dowMatch;
            }

            if (IsDayOfWeekWildcard)
            {
                return domMatch;
            }

            // Standard Vixie Cron semantics: when both DOM and DOW are restricted, match if either matches.
            return domMatch || dowMatch;
        }
    }

    public static bool TryParseSchedule(
        string? rawScheduleCron,
        out List<ParsedCronClause> clauses,
        out string normalizedScheduleCron)
    {
        clauses = new List<ParsedCronClause>();
        normalizedScheduleCron = string.Empty;

        if (string.IsNullOrWhiteSpace(rawScheduleCron))
        {
            return false;
        }

        var rawParts = rawScheduleCron.Split(
            new[] { ';', '\r', '\n' },
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (rawParts.Length == 0 || rawParts.Length > MaxClauses)
        {
            return false;
        }

        var normalizedClauses = new List<string>(rawParts.Length);
        foreach (var rawClause in rawParts)
        {
            var fields = rawClause.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (fields.Length != 5)
            {
                clauses.Clear();
                return false;
            }

            if (!TryParseField(fields[0], 0, 59, null, mapSevenToZero: false, out var minMask, out _) ||
                !TryParseField(fields[1], 0, 23, null, mapSevenToZero: false, out var hourMask, out _) ||
                !TryParseField(fields[2], 1, 31, null, mapSevenToZero: false, out var domMask, out var domWild) ||
                !TryParseField(fields[3], 1, 12, MonthAliases, mapSevenToZero: false, out var monthMask, out var monthWild) ||
                !TryParseField(fields[4], 0, 7, DayOfWeekAliases, mapSevenToZero: true, out var dowMask, out var dowWild))
            {
                clauses.Clear();
                return false;
            }

            clauses.Add(new ParsedCronClause
            {
                MinuteMask = minMask,
                HourMask = (uint)hourMask,
                DayOfMonthMask = (uint)domMask,
                MonthMask = (ushort)monthMask,
                DayOfWeekMask = (byte)dowMask,
                IsDayOfMonthWildcard = domWild,
                IsMonthWildcard = monthWild,
                IsDayOfWeekWildcard = dowWild
            });

            normalizedClauses.Add(string.Join(' ', fields));
        }

        normalizedScheduleCron = string.Join("; ", normalizedClauses);
        return normalizedScheduleCron.Length <= DeviceNotificationConsts.MaxActiveScheduleCronLength;
    }

    public static bool IsMatch(string? scheduleCron, DateTime localDateTime)
    {
        if (string.IsNullOrWhiteSpace(scheduleCron))
        {
            return true;
        }

        if (!TryParseSchedule(scheduleCron, out var clauses, out _))
        {
            return true;
        }

        foreach (var clause in clauses)
        {
            if (clause.IsMatch(localDateTime))
            {
                return true;
            }
        }

        return false;
    }

    public static bool TryBuildDailyWindowCron(
        string? rawStartTime,
        string? rawEndTime,
        out string cronExpression)
    {
        cronExpression = string.Empty;
        if (!TryParseTimeOfDay(rawStartTime, out var start) ||
            !TryParseTimeOfDay(rawEndTime, out var end))
        {
            return false;
        }

        if (start == end)
        {
            return false;
        }

        var startMin = start.Hour * 60 + start.Minute;
        var endMin = end.Hour * 60 + end.Minute;

        var activeMinutes = new bool[1440];
        if (startMin < endMin)
        {
            for (var m = startMin; m < endMin; m++)
            {
                activeMinutes[m] = true;
            }
        }
        else
        {
            for (var m = startMin; m < 1440; m++)
            {
                activeMinutes[m] = true;
            }

            for (var m = 0; m < endMin; m++)
            {
                activeMinutes[m] = true;
            }
        }

        var fullHours = new List<int>();
        var partialClauses = new List<(int Order, string Clause)>();

        for (var h = 0; h < 24; h++)
        {
            var hourMinutes = new List<int>(60);
            for (var m = 0; m < 60; m++)
            {
                if (activeMinutes[h * 60 + m])
                {
                    hourMinutes.Add(m);
                }
            }

            if (hourMinutes.Count == 0)
            {
                continue;
            }

            if (hourMinutes.Count == 60)
            {
                fullHours.Add(h);
            }
            else
            {
                partialClauses.Add((h, $"{FormatCompactIntList(hourMinutes)} {h} * * *"));
            }
        }

        var resultClauses = new List<string>();
        var startHourPartial = partialClauses.Find(p => p.Order == start.Hour);
        if (!string.IsNullOrEmpty(startHourPartial.Clause))
        {
            resultClauses.Add(startHourPartial.Clause);
        }

        if (fullHours.Count > 0)
        {
            resultClauses.Add($"* {FormatCompactIntList(fullHours)} * * *");
        }

        foreach (var partial in partialClauses)
        {
            if (partial.Order != start.Hour)
            {
                resultClauses.Add(partial.Clause);
            }
        }

        cronExpression = string.Join("; ", resultClauses);
        return resultClauses.Count > 0;
    }

    public static bool TryExtractDailyWindow(
        string? scheduleCron,
        out string startHhMm,
        out string endHhMm)
    {
        startHhMm = string.Empty;
        endHhMm = string.Empty;

        if (!TryParseSchedule(scheduleCron, out var clauses, out _))
        {
            return false;
        }

        var active = new bool[1440];
        foreach (var clause in clauses)
        {
            if (!clause.IsDayOfMonthWildcard || !clause.IsMonthWildcard || !clause.IsDayOfWeekWildcard)
            {
                return false;
            }

            for (var h = 0; h < 24; h++)
            {
                if ((clause.HourMask & (1U << h)) == 0)
                {
                    continue;
                }

                for (var m = 0; m < 60; m++)
                {
                    if ((clause.MinuteMask & (1UL << m)) != 0)
                    {
                        active[h * 60 + m] = true;
                    }
                }
            }
        }

        var transitions = 0;
        var startMin = -1;
        var endMin = -1;

        for (var i = 0; i < 1440; i++)
        {
            var prev = active[(i + 1439) % 1440];
            var curr = active[i];
            if (prev != curr)
            {
                transitions++;
                if (!prev && curr)
                {
                    startMin = i;
                }
                else
                {
                    endMin = i;
                }
            }
        }

        if (transitions != 2 || startMin < 0 || endMin < 0)
        {
            return false;
        }

        startHhMm = $"{startMin / 60:D2}:{startMin % 60:D2}";
        endHhMm = $"{endMin / 60:D2}:{endMin % 60:D2}";
        return true;
    }

    public static bool IsValidTimeZoneId(string? timeZoneId, out string normalizedTimeZoneId)
    {
        normalizedTimeZoneId = string.Empty;
        if (string.IsNullOrWhiteSpace(timeZoneId))
        {
            return false;
        }

        var trimmed = timeZoneId.Trim();
        if (trimmed.Length > DeviceNotificationConsts.MaxTimeZoneIdLength)
        {
            return false;
        }

        if (!TimeZoneInfo.TryFindSystemTimeZoneById(trimmed, out _))
        {
            return false;
        }

        normalizedTimeZoneId = trimmed;
        return true;
    }

    private static bool TryParseTimeOfDay(string? raw, out TimeOnly parsed)
    {
        parsed = default;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        return TimeOnly.TryParseExact(
                   raw.Trim(),
                   new[] { "HH:mm", "H:mm", "HH:mm:ss", "H:mm:ss" },
                   CultureInfo.InvariantCulture,
                   DateTimeStyles.None,
                   out parsed) &&
               parsed.Second == 0 &&
               parsed.Millisecond == 0;
    }

    private static string FormatCompactIntList(IReadOnlyList<int> sortedValues)
    {
        if (sortedValues.Count == 0)
        {
            return string.Empty;
        }

        var sb = new StringBuilder();
        var rangeStart = sortedValues[0];
        var prev = sortedValues[0];

        for (var i = 1; i <= sortedValues.Count; i++)
        {
            if (i < sortedValues.Count && sortedValues[i] == prev + 1)
            {
                prev = sortedValues[i];
                continue;
            }

            if (sb.Length > 0)
            {
                sb.Append(',');
            }

            if (rangeStart == prev)
            {
                sb.Append(rangeStart.ToString(CultureInfo.InvariantCulture));
            }
            else
            {
                sb.Append(rangeStart.ToString(CultureInfo.InvariantCulture));
                sb.Append('-');
                sb.Append(prev.ToString(CultureInfo.InvariantCulture));
            }

            if (i < sortedValues.Count)
            {
                rangeStart = sortedValues[i];
                prev = sortedValues[i];
            }
        }

        return sb.ToString();
    }

    private static bool TryParseField(
        string token,
        int min,
        int max,
        IReadOnlyDictionary<string, int>? aliases,
        bool mapSevenToZero,
        out ulong mask,
        out bool isUnrestrictedWildcard)
    {
        mask = 0;
        isUnrestrictedWildcard = token == "*";

        if (string.IsNullOrWhiteSpace(token))
        {
            return false;
        }

        var segments = token.Split(',');
        foreach (var seg in segments)
        {
            if (string.IsNullOrWhiteSpace(seg))
            {
                return false;
            }

            var step = 1;
            var rangePart = seg;
            var slashIdx = seg.IndexOf('/');
            if (slashIdx >= 0)
            {
                if (seg.IndexOf('/', slashIdx + 1) >= 0)
                {
                    return false;
                }

                rangePart = seg[..slashIdx];
                var stepPart = seg[(slashIdx + 1)..];
                if (!int.TryParse(stepPart, NumberStyles.None, CultureInfo.InvariantCulture, out step) || step <= 0)
                {
                    return false;
                }
            }

            int start;
            int end;

            if (rangePart == "*")
            {
                start = min;
                end = max;
            }
            else
            {
                var dashIdx = rangePart.IndexOf('-');
                if (dashIdx >= 0)
                {
                    if (rangePart.IndexOf('-', dashIdx + 1) >= 0)
                    {
                        return false;
                    }

                    if (!TryParseValue(rangePart[..dashIdx], min, max, aliases, out start) ||
                        !TryParseValue(rangePart[(dashIdx + 1)..], min, max, aliases, out end) ||
                        start > end)
                    {
                        return false;
                    }
                }
                else
                {
                    if (!TryParseValue(rangePart, min, max, aliases, out start))
                    {
                        return false;
                    }

                    end = slashIdx >= 0 ? max : start;
                }
            }

            for (var v = start; v <= end; v += step)
            {
                var bit = mapSevenToZero && v == 7 ? 0 : v;
                mask |= 1UL << bit;
            }
        }

        return mask != 0;
    }

    private static bool TryParseValue(
        string text,
        int min,
        int max,
        IReadOnlyDictionary<string, int>? aliases,
        out int value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        if (aliases != null && aliases.TryGetValue(text, out var aliasVal))
        {
            value = aliasVal;
            return value >= min && value <= max;
        }

        if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value))
        {
            return false;
        }

        return value >= min && value <= max;
    }
}
