// Put this file in: Services/DashboardInsights.cs
// If your project's root namespace is not "Societix", change the namespace below and the
// "@using Societix.Services" line at the top of Index.cshtml to match.

namespace Societix.Services;

/* ------------------------------------------------------------------ */
/*  Plain data shapes. They are independent of your ViewModel, so     */
/*  nothing in your database or controllers has to change.            */
/* ------------------------------------------------------------------ */

public sealed record DashEventItem(string Title, DateTime Date, string Venue, string Description);
public sealed record DashAnnouncementItem(string Title, string Message, DateTime Date, string Category);
public sealed record DashActivityItem(string Icon, string Text, string Time, string Tone);

/// <summary>One line of the recent-activity feed. Count is greater than 1 when identical consecutive entries were merged.</summary>
public sealed record DashActivityEntry(string Icon, string Text, string Time, string Tone, int Count);

public sealed record DashCategoryCount(string Name, int Count);

public enum DashAttentionTarget { Events, Announcements, Applications }

/// <summary>A time-sensitive item shown in "Needs your attention".</summary>
public sealed record DashAttentionItem(DashAttentionTarget Target, string Icon, string Title, string Detail, int Priority, DateTime When);

public enum DashTrendDirection { Up, Down, Steady }

public sealed record DashApplicationSummary(int Pending, int Accepted, int Rejected)
{
    public int Total => Pending + Accepted + Rejected;
    public int Decided => Accepted + Rejected;

    /// <summary>Share of decided applications that were accepted. Null until at least one decision exists.</summary>
    public double? AcceptanceRate => Decided == 0 ? null : (double)Accepted / Decided;

    /// <summary>
    /// Smoothed estimate for the next application, (accepted + 1) / (decided + 2).
    /// Smoothing stops one early result from reading as 0% or 100%. Null until there are 3 decisions.
    /// </summary>
    public double? NextAcceptanceChance => Decided < 3 ? null : (Accepted + 1.0) / (Decided + 2.0);

    public bool IsEarlyEstimate => Decided < 5;
}

public sealed record DashParticipationSummary(
    bool HasData,
    int Months,
    string LatestLabel,
    double Latest,
    double? ChangePercent,
    double Average,
    string PeakLabel,
    double Peak,
    DashTrendDirection Direction,
    string Narrative)
{
    public static readonly DashParticipationSummary Empty =
        new(false, 0, "", 0, null, 0, "", 0, DashTrendDirection.Steady, "");
}

/* ------------------------------------------------------------------ */
/*  Algorithms                                                         */
/* ------------------------------------------------------------------ */

internal static class Sorting
{
    /// <summary>
    /// Stable merge sort. Items that compare equal keep the order the database returned them in,
    /// which keeps lists from "jumping around" between page loads.
    /// </summary>
    public static T[] MergeSort<T>(IEnumerable<T> source, Comparison<T> compare)
    {
        var a = source.ToArray();
        if (a.Length < 2) return a;
        var buffer = new T[a.Length];
        Sort(a, buffer, 0, a.Length, compare);
        return a;
    }

    private static void Sort<T>(T[] a, T[] buf, int lo, int hi, Comparison<T> cmp)
    {
        if (hi - lo < 2) return;
        int mid = lo + (hi - lo) / 2;
        Sort(a, buf, lo, mid, cmp);
        Sort(a, buf, mid, hi, cmp);

        int i = lo, j = mid, k = lo;
        while (i < mid && j < hi) buf[k++] = cmp(a[j], a[i]) < 0 ? a[j++] : a[i++];
        while (i < mid) buf[k++] = a[i++];
        while (j < hi) buf[k++] = a[j++];
        Array.Copy(buf, lo, a, lo, hi - lo);
    }
}

internal static class Searching
{
    /// <summary>
    /// Binary search over a list sorted by date. Returns the index of the first item whose key
    /// is on or after <paramref name="target"/> (or Count if there is none).
    /// </summary>
    public static int LowerBound<T>(IReadOnlyList<T> sorted, DateTime target, Func<T, DateTime> key)
    {
        int lo = 0, hi = sorted.Count;
        while (lo < hi)
        {
            int mid = lo + (hi - lo) / 2;
            if (key(sorted[mid]) < target) lo = mid + 1; else hi = mid;
        }
        return lo;
    }
}

/// <summary>
/// Doubly linked list used to build the activity feed in one pass.
/// Appending looks back at the tail, so repeated identical actions collapse into one entry with a count.
/// </summary>
internal sealed class ActivityFeed
{
    private sealed class Node
    {
        public Node(DashActivityEntry value, Node? prev) { Value = value; Prev = prev; }
        public DashActivityEntry Value { get; set; }
        public Node? Prev { get; }
        public Node? Next { get; set; }
    }

    private Node? _head, _tail;

    public void Append(DashActivityItem item)
    {
        if (_tail is not null && _tail.Value.Text == item.Text && _tail.Value.Tone == item.Tone)
        {
            _tail.Value = _tail.Value with { Count = _tail.Value.Count + 1 };
            return;
        }

        var node = new Node(new DashActivityEntry(item.Icon, item.Text, item.Time, item.Tone, 1), _tail);
        if (_tail is null) _head = node; else _tail.Next = node;
        _tail = node;
    }

    public List<DashActivityEntry> Take(int max)
    {
        var result = new List<DashActivityEntry>();
        for (var n = _head; n is not null && result.Count < max; n = n.Next) result.Add(n.Value);
        return result;
    }
}

/* ------------------------------------------------------------------ */
/*  Dashboard model                                                    */
/* ------------------------------------------------------------------ */

public sealed class DashboardInsights
{
    private const int NewAnnouncementDays = 3;
    private const int EventAlertDays = 3;
    private const int MaxAttention = 5;
    private const int MaxActivity = 12;

    public DateTime Today { get; private init; }

    public IReadOnlyList<DashEventItem> UpcomingEvents { get; private init; } = Array.Empty<DashEventItem>();
    public DashEventItem? NextEvent => UpcomingEvents.Count > 0 ? UpcomingEvents[0] : null;
    public int EventsNext7Days { get; private init; }

    public IReadOnlyList<DashAnnouncementItem> Announcements { get; private init; } = Array.Empty<DashAnnouncementItem>();
    public IReadOnlyList<DashCategoryCount> Categories { get; private init; } = Array.Empty<DashCategoryCount>();

    public IReadOnlyList<DashActivityEntry> Activity { get; private init; } = Array.Empty<DashActivityEntry>();
    public IReadOnlyList<DashAttentionItem> Attention { get; private init; } = Array.Empty<DashAttentionItem>();

    public DashApplicationSummary Applications { get; private init; } = new(0, 0, 0);
    public DashParticipationSummary Participation { get; private init; } = DashParticipationSummary.Empty;

    public bool IsNew(DashAnnouncementItem a) => (Today - a.Date.Date).Days is >= 0 and < NewAnnouncementDays;

    public static string RelativeDay(DateTime date, DateTime today)
    {
        int d = (date.Date - today.Date).Days;
        return d switch
        {
            < 0 => "Past",
            0 => "Today",
            1 => "Tomorrow",
            _ => $"In {d} days"
        };
    }

    public static DashboardInsights Build(
        DateTime today,
        IEnumerable<DashEventItem> events,
        IEnumerable<DashAnnouncementItem> announcements,
        IEnumerable<DashActivityItem> activity,
        IEnumerable<string> monthLabels,
        IEnumerable<double> monthValues,
        int pending, int accepted, int rejected)
    {
        today = today.Date;

        /* Events: sort by date, then binary-search the first event that is not in the past.
           Everything from that index onward is upcoming, and a second search gives the 7-day count. */
        var sorted = Sorting.MergeSort(
            events.Where(e => e is not null).Select(e => e with { Title = e.Title ?? "", Venue = e.Venue ?? "", Description = e.Description ?? "" }),
            (a, b) =>
            {
                int c = a.Date.CompareTo(b.Date);
                return c != 0 ? c : string.Compare(a.Title, b.Title, StringComparison.OrdinalIgnoreCase);
            });
        int first = Searching.LowerBound(sorted, today, e => e.Date.Date);
        int weekEnd = Searching.LowerBound(sorted, today.AddDays(7), e => e.Date.Date);
        var upcoming = sorted[first..];

        /* Announcements: normalise categories (case-insensitive), newest first, count per category. */
        var casing = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var cleaned = new List<DashAnnouncementItem>();
        foreach (var a in announcements.Where(x => x is not null))
        {
            var raw = string.IsNullOrWhiteSpace(a.Category) ? "General" : a.Category.Trim();
            if (!casing.TryGetValue(raw, out var cat)) casing[raw] = cat = raw;
            cleaned.Add(a with { Title = a.Title ?? "", Message = a.Message ?? "", Category = cat });
        }
        var news = Sorting.MergeSort(cleaned, (a, b) => b.Date.CompareTo(a.Date));

        var counts = new List<DashCategoryCount>();
        foreach (var group in news.GroupBy(n => n.Category, StringComparer.OrdinalIgnoreCase))
            counts.Add(new DashCategoryCount(group.First().Category, group.Count()));
        var categories = Sorting.MergeSort(counts, (a, b) => b.Count.CompareTo(a.Count));

        /* Activity: single pass through a linked list that merges repeated entries. */
        var feed = new ActivityFeed();
        foreach (var item in activity.Where(x => x is not null)) feed.Append(item);

        /* Application and participation statistics. */
        var apps = new DashApplicationSummary(Math.Max(0, pending), Math.Max(0, accepted), Math.Max(0, rejected));
        var participation = Summarise(monthLabels.ToArray(), monthValues.ToArray());

        /* "Needs your attention": the most urgent real items, ranked by priority then date. */
        var attention = new List<DashAttentionItem>();
        foreach (var e in upcoming)
        {
            int days = (e.Date.Date - today).Days;
            if (days > EventAlertDays) break;                     // list is sorted, so we can stop early
            var where = string.IsNullOrWhiteSpace(e.Venue) ? "" : $" at {e.Venue}";
            attention.Add(new DashAttentionItem(DashAttentionTarget.Events, "bi-calendar-event", e.Title,
                RelativeDay(e.Date, today) + where, days, e.Date));
        }
        if (apps.Pending > 0)
        {
            attention.Add(new DashAttentionItem(DashAttentionTarget.Applications, "bi-hourglass-split",
                apps.Pending == 1 ? "1 application awaiting a decision" : $"{apps.Pending} applications awaiting a decision",
                "Check the latest status", 2, today));
        }
        foreach (var n in news)
        {
            int age = (today - n.Date.Date).Days;
            if (age < 0 || age >= NewAnnouncementDays) continue;
            attention.Add(new DashAttentionItem(DashAttentionTarget.Announcements, "bi-megaphone", n.Title,
                (age == 0 ? "Posted today" : age == 1 ? "Posted yesterday" : $"Posted {age} days ago") + ", " + n.Category,
                3 + age, n.Date));
        }
        var ranked = Sorting.MergeSort(attention, (a, b) =>
        {
            int c = a.Priority.CompareTo(b.Priority);
            return c != 0 ? c : a.When.CompareTo(b.When);
        }).Take(MaxAttention).ToList();

        return new DashboardInsights
        {
            Today = today,
            UpcomingEvents = upcoming,
            EventsNext7Days = weekEnd - first,
            Announcements = news,
            Categories = categories,
            Activity = feed.Take(MaxActivity),
            Attention = ranked,
            Applications = apps,
            Participation = participation
        };
    }

    private static DashParticipationSummary Summarise(string[] labels, double[] v)
    {
        int n = v.Length;
        if (n == 0) return DashParticipationSummary.Empty;

        string Label(int i) => i < labels.Length && !string.IsNullOrWhiteSpace(labels[i]) ? labels[i] : $"Month {i + 1}";

        double avg = v.Average();
        int peakIdx = 0;
        for (int i = 1; i < n; i++) if (v[i] > v[peakIdx]) peakIdx = i;

        double? change = n >= 2 && v[n - 2] > 0 ? (v[n - 1] - v[n - 2]) / v[n - 2] * 100.0 : null;

        // Least-squares slope across the whole window: more stable than comparing two months.
        var direction = DashTrendDirection.Steady;
        if (n >= 3 && avg > 0)
        {
            double mx = (n + 1) / 2.0, sxy = 0, sxx = 0;
            for (int i = 0; i < n; i++) { sxy += (i + 1 - mx) * (v[i] - avg); sxx += (i + 1 - mx) * (i + 1 - mx); }
            double relSlope = sxy / sxx / avg;                   // change per month relative to the average
            direction = relSlope > 0.02 ? DashTrendDirection.Up : relSlope < -0.02 ? DashTrendDirection.Down : DashTrendDirection.Steady;
        }
        else if (change is double c)
        {
            direction = c > 2 ? DashTrendDirection.Up : c < -2 ? DashTrendDirection.Down : DashTrendDirection.Steady;
        }

        string trend = direction switch
        {
            DashTrendDirection.Up => "trending upward",
            DashTrendDirection.Down => "trending downward",
            _ => "holding steady"
        };

        string narrative;
        if (n < 2)
            narrative = "There is only one month of data so far. Trends appear once a second month is recorded.";
        else if (change is double ch)
            narrative = $"{Label(n - 1)} participation is {(ch >= 0 ? "up" : "down")} {Math.Abs(ch):0}% on {Label(n - 2)} and {trend} over the last {n} months.";
        else
            narrative = $"Participation is {trend} over the last {n} months.";

        return new DashParticipationSummary(true, n, Label(n - 1), v[n - 1], change, avg, Label(peakIdx), v[peakIdx], direction, narrative);
    }
}