namespace Societix.Services;

/// <summary>
/// Undirected graph over societies. Two societies share an edge when they have at least one domain in common.
/// Used by the Super Admin portal to visualise society clusters via BFS.
///
/// DSA: Adjacency-list graph + BFS traversal (FIFO Queue using an array-backed circular buffer).
/// </summary>
public sealed class SocietyGraph
{
    private readonly Dictionary<int, HashSet<int>> _adj = new();
    private readonly Dictionary<int, string> _names = new();
    private readonly Dictionary<int, List<string>> _domains = new();

    public void AddSociety(int id, string name, IEnumerable<string> domains)
    {
        _names[id] = name;
        _domains[id] = domains.ToList();
        if (!_adj.ContainsKey(id)) _adj[id] = new HashSet<int>();
    }

    public void BuildEdges()
    {
        var ids = _names.Keys.ToArray();
        for (int i = 0; i < ids.Length; i++)
        {
            for (int j = i + 1; j < ids.Length; j++)
            {
                int a = ids[i], b = ids[j];
                bool share = _domains[a].Any(d =>
                    _domains[b].Contains(d, StringComparer.OrdinalIgnoreCase));
                if (share)
                {
                    _adj[a].Add(b);
                    _adj[b].Add(a);
                }
            }
        }
    }

    /// <summary>
    /// BFS from every unvisited node to discover connected components (clusters).
    /// Uses a circular-buffer queue (array-backed) instead of <see cref="Queue{T}"/>.
    /// </summary>
    public List<SocietyCluster> FindClusters()
    {
        var visited = new HashSet<int>();
        var clusters = new List<SocietyCluster>();
        int clusterId = 0;

        foreach (var start in _names.Keys)
        {
            if (visited.Contains(start)) continue;

            // Array-backed circular queue for BFS
            var queue = new int[_names.Count + 1];
            int head = 0, tail = 0;
            queue[tail++ % queue.Length] = start;
            visited.Add(start);

            var members = new List<int>();
            while (head != tail)
            {
                int node = queue[head++ % queue.Length];
                members.Add(node);
                foreach (var neighbour in _adj[node])
                {
                    if (!visited.Contains(neighbour))
                    {
                        visited.Add(neighbour);
                        queue[tail++ % queue.Length] = neighbour;
                    }
                }
            }

            // shared domains = intersection across all members
            var sharedDomains = members
                .SelectMany(m => _domains[m])
                .GroupBy(d => d, StringComparer.OrdinalIgnoreCase)
                .Where(g => g.Count() >= 2)
                .OrderByDescending(g => g.Count())
                .Take(5)
                .Select(g => g.Key)
                .ToList();

            clusters.Add(new SocietyCluster
            {
                ClusterId = ++clusterId,
                SocietyIds = members,
                SocietyNames = members.Select(m => _names[m]).ToList(),
                SharedDomains = sharedDomains
            });
        }

        return clusters.OrderByDescending(c => c.SocietyIds.Count).ToList();
    }

    /// <summary>DFS-based reachability: all societies reachable from a given source (for "related societies" queries).</summary>
    public List<string> DfsReachable(int sourceId, int maxDepth = 2)
    {
        var visited = new HashSet<int>();
        var result = new List<string>();
        DfsVisit(sourceId, 0, maxDepth, visited, result);
        result.Remove(_names.GetValueOrDefault(sourceId, ""));
        return result;
    }

    private void DfsVisit(int node, int depth, int maxDepth, HashSet<int> visited, List<string> result)
    {
        if (depth > maxDepth || visited.Contains(node)) return;
        visited.Add(node);
        if (_names.TryGetValue(node, out var name)) result.Add(name);
        foreach (var n in _adj.GetValueOrDefault(node, new HashSet<int>()))
            DfsVisit(n, depth + 1, maxDepth, visited, result);
    }
}

public sealed class SocietyCluster
{
    public int ClusterId { get; set; }
    public List<int> SocietyIds { get; set; } = new();
    public List<string> SocietyNames { get; set; } = new();
    public List<string> SharedDomains { get; set; } = new();
}
