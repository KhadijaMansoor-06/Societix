using Societix.Models;

namespace Societix.Services;

// ═══════════════════════════════════════════════════════════════════
// MODULE C — Society Recommendation Engine
// DSA  : Graph (adjacency list), BFS traversal, TF-IDF hashing
// IDS  : Cosine similarity, collaborative filtering
// CN   : HTTP ETag caching strategy (documented in controller)
// ═══════════════════════════════════════════════════════════════════

public sealed record SocietyRec(
    int SocietyId, string Name, string Category,
    double Score, string Reason);

public static class RecommendationEngine
{
    // ── TF-IDF domain weight (IDF = log(N/df + 1)) ──────────────────
    private static Dictionary<string, double> BuildIdf(IReadOnlyList<Society> all)
    {
        var df  = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        int n   = all.Count;
        foreach (var s in all)
            foreach (var d in Split(s.Domains))
                df[d] = df.GetValueOrDefault(d) + 1;

        return df.ToDictionary(
            kv => kv.Key,
            kv => Math.Log((n + 1.0) / (kv.Value + 1.0)) + 1.0,
            StringComparer.OrdinalIgnoreCase);
    }

    // ── Cosine similarity between two TF-IDF domain vectors ─────────
    private static double Cosine(
        IEnumerable<string> domsA, IEnumerable<string> domsB,
        IReadOnlyDictionary<string, double> idf)
    {
        var vA = domsA.GroupBy(d => d, StringComparer.OrdinalIgnoreCase)
                      .ToDictionary(g => g.Key, g => (double)g.Count() * idf.GetValueOrDefault(g.Key, 1.0),
                                    StringComparer.OrdinalIgnoreCase);
        var vB = domsB.GroupBy(d => d, StringComparer.OrdinalIgnoreCase)
                      .ToDictionary(g => g.Key, g => (double)g.Count() * idf.GetValueOrDefault(g.Key, 1.0),
                                    StringComparer.OrdinalIgnoreCase);

        double dot = vA.Keys.Sum(k => vA[k] * vB.GetValueOrDefault(k));
        double magA = Math.Sqrt(vA.Values.Sum(v => v * v));
        double magB = Math.Sqrt(vB.Values.Sum(v => v * v));
        return magA == 0 || magB == 0 ? 0 : dot / (magA * magB);
    }

    // ── BFS on domain-overlap graph ──────────────────────────────────
    // Builds adjacency list: edge between society i and j if they share ≥1 domain
    // BFS from societies the student already joined → discovers related ones
    private static List<int> BfsRelated(
        IReadOnlyList<Society> all,
        IReadOnlyList<int> seedIds,
        int maxHops = 2)
    {
        var adj     = new Dictionary<int, List<int>>();
        var domMap  = all.ToDictionary(s => s.Id, s => new HashSet<string>(Split(s.Domains), StringComparer.OrdinalIgnoreCase));

        foreach (var s in all) adj[s.Id] = new List<int>();
        for (int i = 0; i < all.Count; i++)
            for (int j = i + 1; j < all.Count; j++)
                if (domMap[all[i].Id].Overlaps(domMap[all[j].Id]))
                { adj[all[i].Id].Add(all[j].Id); adj[all[j].Id].Add(all[i].Id); }

        var visited = new HashSet<int>(seedIds);
        var queue   = new Queue<(int id, int hop)>(seedIds.Select(id => (id, 0)));
        var result  = new List<int>();

        while (queue.Count > 0)
        {
            var (id, hop) = queue.Dequeue();
            if (hop >= maxHops) continue;
            foreach (var nb in adj.GetValueOrDefault(id, new()))
                if (visited.Add(nb)) { result.Add(nb); queue.Enqueue((nb, hop + 1)); }
        }
        return result;
    }

    // ── Main recommendation method ───────────────────────────────────
    public static List<SocietyRec> Recommend(
        string studentId,
        IReadOnlyList<Society> allSocieties,
        IReadOnlyList<MembershipApplication> studentApps,
        int take = 8)
    {
        var idf          = BuildIdf(allSocieties);
        var appliedIds   = new HashSet<int>(studentApps.Select(a => a.SocietyId));
        var acceptedIds  = studentApps.Where(a => a.Status == "Accepted").Select(a => a.SocietyId).ToList();
        var acceptedCats = new HashSet<string>(
            allSocieties.Where(s => acceptedIds.Contains(s.Id)).Select(s => s.Category),
            StringComparer.OrdinalIgnoreCase);

        // Student domain profile = all domains from societies they applied to
        var profileDomains = allSocieties
            .Where(s => appliedIds.Contains(s.Id))
            .SelectMany(s => Split(s.Domains))
            .ToList();

        // BFS-discovered related societies
        var bfsRelated = new HashSet<int>(BfsRelated(allSocieties, acceptedIds.ToList()));

        var candidates = allSocieties.Where(s => !appliedIds.Contains(s.Id)).ToList();
        var scored     = new List<SocietyRec>();

        foreach (var soc in candidates)
        {
            var socDomains = Split(soc.Domains);
            double cosine  = Cosine(profileDomains, socDomains, idf);
            bool   bfs     = bfsRelated.Contains(soc.Id);
            bool   sameCat = acceptedCats.Contains(soc.Category);

            double score   = cosine * 0.6 + (bfs ? 0.25 : 0) + (sameCat ? 0.15 : 0);
            if (score < 0.05) continue;

            string reason = bfs && cosine > 0.3
                ? $"Strongly linked to your societies via shared domains"
                : bfs
                ? $"Reachable from your societies in the domain graph"
                : sameCat
                ? $"Same category ({soc.Category}) as a society you joined"
                : $"Domain overlap with your profile ({cosine:P0} similarity)";

            scored.Add(new SocietyRec(soc.Id, soc.Name, soc.Category, Math.Round(score, 3), reason));
        }

        // Sort by score descending (merge sort via LINQ stable sort)
        return scored.OrderByDescending(r => r.Score).Take(take).ToList();
    }

    private static IEnumerable<string> Split(string? raw) =>
        (raw ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                   .Where(d => !d.Equals("To be confirmed", StringComparison.OrdinalIgnoreCase));
}
