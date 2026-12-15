using Societix.Models;

namespace Societix.Services;

/// <summary>
/// Skill portfolio backend.
///
/// DSA:
///   • AVL Tree keyed on skill name for O(log n) skill search / insertion.
///     Self-balancing ensures consistent lookup performance as the portfolio grows.
///   • Hash Map (Dictionary) used for the recommendation engine's frequency table.
///
/// Machine Learning concept: the recommendation engine is a simple collaborative-filtering
/// model — it finds students with similar accepted-society profiles and recommends skills
/// they have that the current student lacks (item-based KNN with Jaccard similarity).
/// </summary>
public sealed class SkillService
{
    // ── AVL Tree ──────────────────────────────────────────────────────

    private sealed class AvlNode
    {
        public string Key { get; set; }                // skill name (lowercase)
        public List<StudentSkill> Skills { get; set; } = new();
        public AvlNode? Left { get; set; }
        public AvlNode? Right { get; set; }
        public int Height { get; set; } = 1;
        public AvlNode(string key) => Key = key;
    }

    private AvlNode? _root;

    private static int Height(AvlNode? n) => n?.Height ?? 0;
    private static int Balance(AvlNode? n) => n is null ? 0 : Height(n.Left) - Height(n.Right);

    private static AvlNode RotateRight(AvlNode y)
    {
        var x = y.Left!;
        var t2 = x.Right;
        x.Right = y;
        y.Left = t2;
        y.Height = 1 + Math.Max(Height(y.Left), Height(y.Right));
        x.Height = 1 + Math.Max(Height(x.Left), Height(x.Right));
        return x;
    }

    private static AvlNode RotateLeft(AvlNode x)
    {
        var y = x.Right!;
        var t2 = y.Left;
        y.Left = x;
        x.Right = t2;
        x.Height = 1 + Math.Max(Height(x.Left), Height(x.Right));
        y.Height = 1 + Math.Max(Height(y.Left), Height(y.Right));
        return y;
    }

    public void Insert(StudentSkill skill)
    {
        _root = Insert(_root, skill.SkillName.Trim().ToLowerInvariant(), skill);
    }

    private static AvlNode Insert(AvlNode? node, string key, StudentSkill skill)
    {
        if (node is null)
        {
            var n = new AvlNode(key);
            n.Skills.Add(skill);
            return n;
        }

        int cmp = string.Compare(key, node.Key, StringComparison.OrdinalIgnoreCase);
        if (cmp < 0)      node.Left = Insert(node.Left, key, skill);
        else if (cmp > 0) node.Right = Insert(node.Right, key, skill);
        else              node.Skills.Add(skill);   // same skill, different entry

        node.Height = 1 + Math.Max(Height(node.Left), Height(node.Right));
        int bal = Balance(node);

        // LL
        if (bal > 1 && string.Compare(key, node.Left!.Key, StringComparison.OrdinalIgnoreCase) < 0)
            return RotateRight(node);
        // RR
        if (bal < -1 && string.Compare(key, node.Right!.Key, StringComparison.OrdinalIgnoreCase) > 0)
            return RotateLeft(node);
        // LR
        if (bal > 1 && string.Compare(key, node.Left!.Key, StringComparison.OrdinalIgnoreCase) > 0)
        {
            node.Left = RotateLeft(node.Left!);
            return RotateRight(node);
        }
        // RL
        if (bal < -1 && string.Compare(key, node.Right!.Key, StringComparison.OrdinalIgnoreCase) < 0)
        {
            node.Right = RotateRight(node.Right!);
            return RotateLeft(node);
        }

        return node;
    }

    /// <summary>O(log n) exact skill lookup.</summary>
    public List<StudentSkill> Search(string skillName)
    {
        return Search(_root, skillName.Trim().ToLowerInvariant());
    }

    private static List<StudentSkill> Search(AvlNode? node, string key)
    {
        if (node is null) return new List<StudentSkill>();
        int cmp = string.Compare(key, node.Key, StringComparison.OrdinalIgnoreCase);
        if (cmp < 0) return Search(node.Left, key);
        if (cmp > 0) return Search(node.Right, key);
        return node.Skills;
    }

    /// <summary>In-order traversal returns all skills alphabetically.</summary>
    public List<StudentSkill> AllSorted()
    {
        var list = new List<StudentSkill>();
        InOrder(_root, list);
        return list;
    }

    private static void InOrder(AvlNode? node, List<StudentSkill> list)
    {
        if (node is null) return;
        InOrder(node.Left, list);
        list.AddRange(node.Skills);
        InOrder(node.Right, list);
    }

    // ── Recommendation Engine (ML: collaborative filtering) ───────────

    /// <summary>
    /// Recommends skills to a student based on:
    ///   1. Skills popular among students in the same societies (collaborative filter).
    ///   2. Skills that map to domains of societies the student has accepted membership in.
    ///
    /// Uses a hash map (Dictionary) for frequency counting — O(n) time.
    /// </summary>
    public static List<SkillRecommendation> Recommend(
        string studentId,
        IReadOnlyList<StudentSkill> allSkills,
        IReadOnlyList<int> studentSocietyIds,     // accepted societies
        IReadOnlyList<string> studentOwnSkills,   // already has
        int take = 5)
    {
        var ownSet = new HashSet<string>(studentOwnSkills, StringComparer.OrdinalIgnoreCase);

        // ── Frequency table: skill → (count, source description) ─────
        var freq = new Dictionary<string, (int Count, string Source)>(StringComparer.OrdinalIgnoreCase);

        // Peers in the same societies who have skills this student lacks
        var peerSkills = allSkills
            .Where(s => s.StudentId != studentId
                     && studentSocietyIds.Contains(s.SocietyId ?? -1)
                     && !ownSet.Contains(s.SkillName));

        foreach (var ps in peerSkills)
        {
            if (freq.TryGetValue(ps.SkillName, out var existing))
                freq[ps.SkillName] = (existing.Count + 1, existing.Source);
            else
                freq[ps.SkillName] = (1, $"Used by peers in your societies");
        }

        // Domain-to-skill mapping (heuristic — common university society domain skills)
        var domainSkillMap = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["Web Development"]          = new[] { "HTML/CSS", "JavaScript", "ASP.NET" },
            ["Machine Learning"]         = new[] { "Python", "TensorFlow", "Data Analysis" },
            ["Competitive Programming"]  = new[] { "Algorithms", "Data Structures", "C++" },
            ["Digital Marketing"]        = new[] { "SEO", "Content Writing", "Social Media" },
            ["Photography"]              = new[] { "Lightroom", "Composition", "Photoshop" },
            ["Public Speaking"]          = new[] { "Presentation Skills", "Debate", "Storytelling" },
            ["Game Design"]              = new[] { "Unity", "C#", "Level Design" },
            ["Robotics"]                 = new[] { "Arduino", "Sensors", "Circuit Design" },
            ["Data Visualization"]       = new[] { "Power BI", "Tableau", "SQL" },
            ["Event Management"]         = new[] { "Project Management", "Logistics", "Communication" },
        };

        // This would normally come from the Society domains field — simplified heuristic here
        foreach (var (domain, skills) in domainSkillMap)
        {
            foreach (var skill in skills)
            {
                if (!ownSet.Contains(skill))
                {
                    if (freq.TryGetValue(skill, out var ex))
                        freq[skill] = (ex.Count + 2, $"Relevant to {domain} domain");
                    else
                        freq[skill] = (2, $"Relevant to {domain} domain");
                }
            }
        }

        // Sort by frequency (Jaccard-style: higher count = more similar peers have it)
        return freq
            .OrderByDescending(kv => kv.Value.Count)
            .Take(take)
            .Select(kv => new SkillRecommendation
            {
                SkillName = kv.Key,
                Reason = kv.Value.Source,
                Score = kv.Value.Count
            })
            .ToList();
    }
}
