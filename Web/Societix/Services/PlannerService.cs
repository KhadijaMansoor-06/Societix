namespace Societix.Services;

// ═══════════════════════════════════════════════════════════════════
// MODULE B — Student Academic Planner Service
// DSA  : Min-Heap (Priority Queue), AVL Tree for activity lookup
// IDS  : Poisson probability (event attendance likelihood)
// ═══════════════════════════════════════════════════════════════════

public sealed record PlannerTask(
    int Id, string Title, string Category, DateTime DueDate,
    int Priority, bool IsDone, string? Note);

public sealed record PlannerGoal(
    string Title, int TargetCount, int CurrentCount, string Unit);

// ── Min-Heap (Priority Queue) keyed on (Priority, DueDate) ────────
// Lower priority number = more urgent (1 = Critical, 5 = Low)
public sealed class TaskMinHeap
{
    private readonly List<PlannerTask> _heap = new();

    public int Count => _heap.Count;

    public void Insert(PlannerTask t)
    {
        _heap.Add(t);
        BubbleUp(_heap.Count - 1);
    }

    public PlannerTask? PeekMin() => _heap.Count > 0 ? _heap[0] : null;

    public PlannerTask? ExtractMin()
    {
        if (_heap.Count == 0) return null;
        var min = _heap[0];
        int last = _heap.Count - 1;
        _heap[0] = _heap[last];
        _heap.RemoveAt(last);
        if (_heap.Count > 0) SiftDown(0);
        return min;
    }

    // Returns ALL tasks sorted by urgency (heap-sort via repeated extract)
    public List<PlannerTask> DrainSorted()
    {
        // Work on a copy so the heap is not destroyed
        var copy = new TaskMinHeap();
        foreach (var t in _heap) copy.Insert(t);
        var result = new List<PlannerTask>();
        while (copy.Count > 0) result.Add(copy.ExtractMin()!);
        return result;
    }

    private static int Compare(PlannerTask a, PlannerTask b)
    {
        int c = a.Priority.CompareTo(b.Priority);
        return c != 0 ? c : a.DueDate.CompareTo(b.DueDate);
    }

    private void BubbleUp(int i)
    {
        while (i > 0)
        {
            int parent = (i - 1) / 2;
            if (Compare(_heap[i], _heap[parent]) >= 0) break;
            (_heap[i], _heap[parent]) = (_heap[parent], _heap[i]);
            i = parent;
        }
    }

    private void SiftDown(int i)
    {
        int n = _heap.Count;
        while (true)
        {
            int smallest = i, l = 2 * i + 1, r = 2 * i + 2;
            if (l < n && Compare(_heap[l], _heap[smallest]) < 0) smallest = l;
            if (r < n && Compare(_heap[r], _heap[smallest]) < 0) smallest = r;
            if (smallest == i) break;
            (_heap[i], _heap[smallest]) = (_heap[smallest], _heap[i]);
            i = smallest;
        }
    }
}

// ── AVL Tree keyed on task Category for O(log n) category lookup ──
public sealed class CategoryAvlTree
{
    private sealed class Node
    {
        public string Key; public List<PlannerTask> Items = new();
        public Node? L, R; public int H = 1;
        public Node(string k) => Key = k;
    }

    private Node? _root;

    private static int H(Node? n) => n?.H ?? 0;
    private static int Bal(Node? n) => n is null ? 0 : H(n.L) - H(n.R);
    private static void Upd(Node n) => n.H = 1 + Math.Max(H(n.L), H(n.R));

    private static Node RotR(Node y) { var x = y.L!; y.L = x.R; x.R = y; Upd(y); Upd(x); return x; }
    private static Node RotL(Node x) { var y = x.R!; x.R = y.L; y.L = x; Upd(x); Upd(y); return y; }

    private static Node? Balance(Node? n)
    {
        if (n is null) return null;
        Upd(n);
        int b = Bal(n);
        if (b > 1)  { if (Bal(n.L) < 0) n.L = RotL(n.L!); return RotR(n); }
        if (b < -1) { if (Bal(n.R) > 0) n.R = RotR(n.R!); return RotL(n); }
        return n;
    }

    private static Node Insert(Node? n, string key, PlannerTask task)
    {
        if (n is null) { var nd = new Node(key); nd.Items.Add(task); return nd; }
        int c = string.Compare(key, n.Key, StringComparison.OrdinalIgnoreCase);
        if (c < 0) n.L = Insert(n.L, key, task);
        else if (c > 0) n.R = Insert(n.R, key, task);
        else n.Items.Add(task);
        return Balance(n)!;
    }

    public void Add(PlannerTask t) => _root = Insert(_root, t.Category, t);

    public List<PlannerTask> Get(string category)
    {
        var n = _root;
        while (n != null)
        {
            int c = string.Compare(category, n.Key, StringComparison.OrdinalIgnoreCase);
            if (c == 0) return n.Items;
            n = c < 0 ? n.L : n.R;
        }
        return new();
    }

    public List<string> AllCategories()
    {
        var list = new List<string>();
        void Traverse(Node? n) { if (n is null) return; Traverse(n.L); list.Add(n.Key); Traverse(n.R); }
        Traverse(_root);
        return list;
    }
}

// ── Poisson model: P(X >= k) for event attendance ─────────────────
// λ = student's average monthly event attendance
public static class PoissonModel
{
    public static double ProbAtLeast(double lambda, int k)
    {
        if (lambda <= 0) return 0;
        // P(X < k) = Σ e^-λ * λ^i / i! for i=0..k-1
        double cumulative = 0, term = Math.Exp(-lambda);
        for (int i = 0; i < k; i++)
        {
            cumulative += term;
            term *= lambda / (i + 1);
        }
        return Math.Max(0, Math.Min(1, 1 - cumulative));
    }

    public static string Narrative(double lambda, int k)
    {
        double p = ProbAtLeast(lambda, k);
        return $"Based on your attendance rate (λ={lambda:0.1} events/month), " +
               $"probability of attending ≥{k} events next month: {p:P0}.";
    }
}
