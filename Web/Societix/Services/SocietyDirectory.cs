// Put this file in: Services/SocietyDirectory.cs
// It reuses the stable merge sort (Sorting) from Services/DashboardInsights.cs, so keep both files.
using Societix.Models;

namespace Societix.Services;

public sealed record SocietyStats(int Total, int Accepted, int Rejected, int Pending, int Recent30);

/// <summary>Everything the directory needs, already loaded from the database.</summary>
public sealed class SocietyDirectoryData
{
    public IReadOnlyList<Society> Societies { get; init; } = Array.Empty<Society>();
    public IReadOnlyDictionary<int, SocietyStats> Stats { get; init; } = new Dictionary<int, SocietyStats>();
    public IReadOnlyDictionary<int, (DateTime Next, int Count)> Events { get; init; } = new Dictionary<int, (DateTime Next, int Count)>();
    public IReadOnlyDictionary<int, string> MyStatus { get; init; } = new Dictionary<int, string>();
}

public static class SocietyDirectory
{
    public const int PageSize = 12;
    private const int MaxDomainFacets = 24;

    private static readonly string[] StopWords = { "society", "club", "guild", "and", "of", "the" };

    private static readonly Dictionary<string, string> Colors = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Technology"] = "#4F46E5", ["Artificial Intelligence"] = "#7C3AED", ["Data Science"] = "#0284C7",
        ["Robotics"] = "#EA580C", ["Engineering"] = "#D97706", ["Business"] = "#059669",
        ["Debating"] = "#DC2626", ["Media"] = "#DB2777", ["Photography"] = "#0F766E",
        ["Arts & Culture"] = "#C026D3", ["Literature"] = "#92400E", ["Sports"] = "#15803D",
        ["Social Work"] = "#E11D48", ["Environment"] = "#4D7C0F", ["Science"] = "#2563EB",
        ["Gaming"] = "#6D28D9", ["Community"] = "#0D9488"
    };

    /* ---------------- small helpers ---------------- */

    public static string NormaliseCategory(string? c) => string.IsNullOrWhiteSpace(c) ? "General" : c.Trim();

    public static string ColorFor(string category) => Colors.TryGetValue(category, out var c) ? c : "#64748B";

    /// <summary>Splits the comma-separated Domains column, dropping blanks, duplicates and the "To be confirmed" placeholder.</summary>
    public static List<string> SplitDomains(string? raw)
    {
        var list = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var part in (raw ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (part.Equals("To be confirmed", StringComparison.OrdinalIgnoreCase)) continue;
            if (seen.Add(part)) list.Add(part);
        }
        return list;
    }

    public static List<string> SplitList(string? raw) =>
        (raw ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

    /// <summary>Two-letter monogram used as the society's logo.</summary>
    public static string Initials(string name)
    {
        var words = name.Split(new[] { ' ', '&', '-' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(w => !StopWords.Contains(w, StringComparer.OrdinalIgnoreCase)).ToArray();
        if (words.Length == 0) return name.Length > 0 ? name[..1].ToUpperInvariant() : "?";
        if (words.Length == 1)
        {
            var w = words[0];
            return (w.All(char.IsUpper) && w.Length <= 3 ? w : w[..Math.Min(2, w.Length)]).ToUpperInvariant();
        }
        return (words[0][..1] + words[1][..1]).ToUpperInvariant();
    }

    private const double MinOverlap = 0.12;

    /// <summary>Rare domains carry more weight than domains almost every society has (such as Events or Management).</summary>
    private static Dictionary<string, double> DomainWeights(IEnumerable<IReadOnlyList<string>> domainLists)
    {
        var df = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        int n = 0;
        foreach (var list in domainLists)
        {
            n++;
            foreach (var d in new HashSet<string>(list, StringComparer.OrdinalIgnoreCase)) df[d] = df.GetValueOrDefault(d) + 1;
        }
        return df.ToDictionary(kv => kv.Key, kv => Math.Log((n + 1.0) / (kv.Value + 1.0)) + 0.1, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Weighted overlap between two domain sets, from 0 (nothing shared) to 1 (identical).</summary>
    private static double Overlap(IEnumerable<string> a, HashSet<string> b, IReadOnlyDictionary<string, double> w)
    {
        var sa = new HashSet<string>(a, StringComparer.OrdinalIgnoreCase);
        if (sa.Count == 0 || b.Count == 0) return 0;
        double W(string d) => w.TryGetValue(d, out var x) ? x : 1.0;
        double inter = sa.Where(b.Contains).Sum(W);
        double union = sa.Union(b, StringComparer.OrdinalIgnoreCase).Sum(W);
        return union <= 0 ? 0 : inter / union;
    }

    /* ---------------- cards ---------------- */

    public static List<SocietyCard> BuildCards(SocietyDirectoryData data)
    {
        var all = data.Societies;

        // A society is "trending" when its applications in the last 30 days sit clearly above the average society.
        var recent = all.Select(s => data.Stats.TryGetValue(s.Id, out var st) ? st.Recent30 : 0).ToArray();
        double mean = recent.Length > 0 ? recent.Average() : 0;
        double sd = recent.Length > 0 ? Math.Sqrt(recent.Average(x => (x - mean) * (x - mean))) : 0;

        // Interest profile of the signed-in student, built from the societies they applied to.
        var byId = all.GroupBy(s => s.Id).ToDictionary(g => g.Key, g => g.First());
        var profileDomains = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var profileCategories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var id in data.MyStatus.Keys)
        {
            if (!byId.TryGetValue(id, out var applied)) continue;
            foreach (var d in SplitDomains(applied.Domains)) profileDomains.Add(d);
            profileCategories.Add(NormaliseCategory(applied.Category));
        }

        var weights = DomainWeights(all.Select(x => (IReadOnlyList<string>)SplitDomains(x.Domains)));

        var cards = new List<SocietyCard>(all.Count);
        foreach (var s in all)
        {
            data.Stats.TryGetValue(s.Id, out var st);
            st ??= new SocietyStats(0, 0, 0, 0, 0);
            data.Events.TryGetValue(s.Id, out var ev);
            data.MyStatus.TryGetValue(s.Id, out var status);

            var category = NormaliseCategory(s.Category);
            var domains = SplitDomains(s.Domains);
            int decided = st.Accepted + st.Rejected;

            double similarity = 0;
            string reason = "";
            if (string.IsNullOrEmpty(status) && profileDomains.Count > 0)
            {
                double overlap = Overlap(domains, profileDomains, weights);
                bool sameCategory = profileCategories.Contains(category);
                if (sameCategory || overlap >= MinOverlap)
                {
                    similarity = overlap + (sameCategory ? 0.25 : 0);
                    var shared = domains.Where(profileDomains.Contains)
                        .OrderByDescending(d => weights.GetValueOrDefault(d)).Take(2).ToList();
                    reason = shared.Count > 0
                        ? "Shares " + string.Join(" and ", shared) + " with societies you applied to"
                        : "Same category as a society you applied to";
                }
            }

            cards.Add(new SocietyCard
            {
                Society = s,
                Category = category,
                Initials = Initials(s.Name ?? ""),
                Color = ColorFor(category),
                Domains = domains,
                Status = status ?? "",
                Applications = st.Total,
                Members = st.Accepted,
                AcceptanceRate = decided >= 3 ? (double)st.Accepted / decided : null,
                NextEvent = ev.Count > 0 ? ev.Next : null,
                UpcomingEvents = ev.Count,
                Trending = st.Recent30 >= 2 && st.Recent30 - mean > sd,
                Similarity = similarity,
                Reason = reason
            });
        }
        return cards;
    }

    /// <summary>Societies that share the most domains (and category) with the given one.</summary>
    public static List<SocietyCard> Similar(IReadOnlyList<SocietyCard> cards, SocietyCard target, int take = 3)
    {
        var targetDomains = new HashSet<string>(target.Domains, StringComparer.OrdinalIgnoreCase);
        var weights = DomainWeights(cards.Select(c => c.Domains));
        var scored = new List<(SocietyCard Card, double Score)>();
        foreach (var c in cards)
        {
            if (c.Society.Id == target.Society.Id) continue;
            double overlap = Overlap(c.Domains, targetDomains, weights);
            bool sameCategory = c.Category.Equals(target.Category, StringComparison.OrdinalIgnoreCase);
            if (!sameCategory && overlap < MinOverlap) continue;
            scored.Add((c, overlap + (sameCategory ? 0.25 : 0)));
        }
        var sorted = Sorting.MergeSort(scored, (a, b) =>
        {
            int c = b.Score.CompareTo(a.Score);
            return c != 0 ? c : string.Compare(a.Card.Society.Name, b.Card.Society.Name, StringComparison.OrdinalIgnoreCase);
        });
        return sorted.Take(take).Select(x => x.Card).ToList();
    }

    /* ---------------- search, filter, sort, paginate ---------------- */

    private static string[] Tokenize(string? text) =>
        (text ?? "").ToLowerInvariant().Split(new[] { ' ', ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>
    /// Every word typed must match somewhere. Name matches count most, then domains, category, and finally
    /// description and activities, so the best matches float to the top.
    /// </summary>
    private static bool Score(SocietyCard c, string[] tokens, out double score)
    {
        score = 0;
        if (tokens.Length == 0) return true;

        var name = (c.Society.Name ?? "").ToLowerInvariant();
        var category = c.Category.ToLowerInvariant();
        var text = ((c.Society.Description ?? "") + " " + (c.Society.Activities ?? "")).ToLowerInvariant();

        foreach (var t in tokens)
        {
            double s = 0;
            if (name.StartsWith(t)) s += 8;
            else if (name.Contains(" " + t)) s += 6;
            else if (name.Contains(t)) s += 5;
            if (c.Domains.Any(d => d.Contains(t, StringComparison.OrdinalIgnoreCase))) s += 3;
            if (category.Contains(t)) s += 2;
            if (text.Contains(t)) s += 1;
            if (s == 0) { score = 0; return false; }
            score += s;
        }
        return true;
    }

    private static List<FacetCount> Count(IEnumerable<string> values, int? max = null)
    {
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var display = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var v in values)
        {
            counts[v] = counts.GetValueOrDefault(v) + 1;
            display.TryAdd(v, v);
        }
        var list = counts.Select(kv => new FacetCount(display[kv.Key], kv.Value)).ToList();
        var sorted = Sorting.MergeSort(list, (a, b) =>
        {
            int c = b.Count.CompareTo(a.Count);
            return c != 0 ? c : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
        });
        return (max is int m ? sorted.Take(m) : sorted).ToList();
    }

    public static SocietyDirectoryResult Query(SocietyDirectoryData data, SocietyQuery q)
    {
        var cards = BuildCards(data);
        var tokens = Tokenize(q.Search);

        var searched = new List<SocietyCard>();
        foreach (var c in cards)
        {
            if (!Score(c, tokens, out var score)) continue;
            c.Relevance = score;
            searched.Add(c);
        }

        bool CatOk(SocietyCard c) => string.IsNullOrWhiteSpace(q.Category) || c.Category.Equals(q.Category.Trim(), StringComparison.OrdinalIgnoreCase);
        bool DomOk(SocietyCard c) => string.IsNullOrWhiteSpace(q.Domain) || c.Domains.Any(d => d.Equals(q.Domain.Trim(), StringComparison.OrdinalIgnoreCase));

        // Facet counts: each filter is counted with the other filters applied, so the numbers always add up.
        var categories = Count(searched.Where(DomOk).Select(c => c.Category));
        var domains = Count(searched.Where(CatOk).SelectMany(c => c.Domains), MaxDomainFacets);

        var matched = searched.Where(c => CatOk(c) && DomOk(c)).ToList();

        var sort = (q.Sort ?? "").Trim().ToLowerInvariant();
        if (sort is not ("match" or "az" or "za" or "popular" or "recent" or "event"))
            sort = tokens.Length > 0 ? "match" : "az";

        Comparison<SocietyCard> byName = (a, b) => string.Compare(a.Society.Name, b.Society.Name, StringComparison.OrdinalIgnoreCase);
        Comparison<SocietyCard> cmp = sort switch
        {
            "za" => (a, b) => byName(b, a),
            "popular" => (a, b) => { int c = b.Applications.CompareTo(a.Applications); return c != 0 ? c : byName(a, b); },
            "recent" => (a, b) => b.Society.Id.CompareTo(a.Society.Id),
            "event" => (a, b) =>
            {
                if (a.NextEvent == b.NextEvent) return byName(a, b);
                if (a.NextEvent is null) return 1;
                if (b.NextEvent is null) return -1;
                return a.NextEvent.Value.CompareTo(b.NextEvent.Value);
            },
            "match" => (a, b) =>
            {
                int c = b.Relevance.CompareTo(a.Relevance);
                if (c != 0) return c;
                c = b.Similarity.CompareTo(a.Similarity);
                if (c != 0) return c;
                c = b.Applications.CompareTo(a.Applications);
                return c != 0 ? c : byName(a, b);
            },
            _ => byName
        };
        var ordered = Sorting.MergeSort(matched, cmp);

        int pages = Math.Max(1, (int)Math.Ceiling(ordered.Length / (double)PageSize));
        int page = Math.Clamp(q.Page, 1, pages);
        var pageItems = ordered.Skip((page - 1) * PageSize).Take(PageSize).ToList();

        // "Suggested for you": only on the unfiltered first page, and only when the student has history to learn from.
        var suggested = new List<SocietyCard>();
        bool unfiltered = tokens.Length == 0 && string.IsNullOrWhiteSpace(q.Category) && string.IsNullOrWhiteSpace(q.Domain);
        if (unfiltered && page == 1)
        {
            var candidates = cards.Where(c => c.Similarity > 0).ToList();
            suggested = Sorting.MergeSort(candidates, (a, b) =>
            {
                int c = b.Similarity.CompareTo(a.Similarity);
                if (c != 0) return c;
                c = b.Applications.CompareTo(a.Applications);
                return c != 0 ? c : byName(a, b);
            }).Take(3).ToList();
        }

        return new SocietyDirectoryResult
        {
            Query = new SocietyQuery { Search = q.Search?.Trim(), Category = q.Category?.Trim(), Domain = q.Domain?.Trim(), Sort = sort, Page = page },
            Sort = sort,
            Items = pageItems,
            Suggested = suggested,
            Categories = categories,
            Domains = domains,
            TotalSocieties = cards.Count,
            TotalCategories = cards.Select(c => c.Category).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
            MatchCount = ordered.Length,
            Page = page,
            Pages = pages,
            PageSize = PageSize
        };
    }
}