using Societix.Models;

namespace Societix.Services;

/// <summary>
/// Finance module backend services.
///
/// DSA: Binary Search Tree (BST) — implemented as an in-memory BST keyed on
/// <see cref="BudgetTransaction.TransactionDate"/> for O(log n) range lookups.
/// Insertion is by date; in-order traversal yields sorted transactions.
///
/// Machine Learning: Lightweight anomaly detection using per-category Z-scores.
/// Each new transaction is compared against the mean ± 2σ of its category.
/// This is a univariate Gaussian anomaly detector (same conceptual model as
/// Isolation Forest for a single feature).
/// </summary>
public sealed class FinanceService
{
    // ── BST node ──────────────────────────────────────────────────────
    private sealed class BstNode
    {
        public BudgetTransaction Data { get; set; }
        public BstNode? Left { get; set; }
        public BstNode? Right { get; set; }
        public BstNode(BudgetTransaction d) => Data = d;
    }

    private BstNode? _root;

    public void Insert(BudgetTransaction tx)
    {
        _root = InsertNode(_root, tx);
    }

    private static BstNode InsertNode(BstNode? node, BudgetTransaction tx)
    {
        if (node is null) return new BstNode(tx);
        if (tx.TransactionDate < node.Data.TransactionDate)
            node.Left = InsertNode(node.Left, tx);
        else
            node.Right = InsertNode(node.Right, tx);
        return node;
    }

    /// <summary>In-order traversal returns all transactions sorted by date.</summary>
    public List<BudgetTransaction> InOrder()
    {
        var result = new List<BudgetTransaction>();
        InOrderTraversal(_root, result);
        return result;
    }

    private static void InOrderTraversal(BstNode? node, List<BudgetTransaction> result)
    {
        if (node is null) return;
        InOrderTraversal(node.Left, result);
        result.Add(node.Data);
        InOrderTraversal(node.Right, result);
    }

    /// <summary>O(log n) range query: all transactions in [from, to] by date.</summary>
    public List<BudgetTransaction> RangeQuery(DateTime from, DateTime to)
    {
        var result = new List<BudgetTransaction>();
        RangeSearch(_root, from, to, result);
        return result;
    }

    private static void RangeSearch(BstNode? node, DateTime from, DateTime to, List<BudgetTransaction> result)
    {
        if (node is null) return;
        if (node.Data.TransactionDate >= from)
            RangeSearch(node.Left, from, to, result);
        if (node.Data.TransactionDate >= from && node.Data.TransactionDate <= to)
            result.Add(node.Data);
        if (node.Data.TransactionDate <= to)
            RangeSearch(node.Right, from, to, result);
    }

    // ── Anomaly Detection (ML concept: univariate Gaussian) ──────────

    private const double AnomalyZThreshold = 2.0;
    private const int MinSampleSize = 3;   // need at least 3 transactions in a category

    /// <summary>
    /// Flags transactions whose amount deviates more than 2σ from their category mean.
    /// Returns the same list with <see cref="BudgetTransaction.IsAnomalous"/> and
    /// <see cref="BudgetTransaction.AnomalyReason"/> populated.
    /// </summary>
    public static List<BudgetTransaction> DetectAnomalies(List<BudgetTransaction> transactions)
    {
        // Group by (Type + Category)
        var groups = transactions
            .GroupBy(t => $"{t.Type}:{t.Category}", StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        foreach (var tx in transactions)
        {
            var key = $"{tx.Type}:{tx.Category}";
            if (!groups.TryGetValue(key, out var group) || group.Count < MinSampleSize)
                continue;

            var amounts = group.Select(t => (double)t.Amount).ToArray();
            double mean = amounts.Average();
            double sd = Math.Sqrt(amounts.Average(a => (a - mean) * (a - mean)));
            if (sd < 1) continue;   // near-constant category — Z-score not meaningful

            double z = ((double)tx.Amount - mean) / sd;
            if (Math.Abs(z) > AnomalyZThreshold)
            {
                tx.IsAnomalous = true;
                tx.AnomalyReason = z > 0
                    ? $"Amount (Rs {tx.Amount:N0}) is {z:0.1}σ above the {tx.Category} average (Rs {mean:N0})"
                    : $"Amount (Rs {tx.Amount:N0}) is {Math.Abs(z):0.1}σ below the {tx.Category} average (Rs {mean:N0})";
            }
        }
        return transactions;
    }

    // ── Monthly summary helpers ───────────────────────────────────────

    public static (string[] Labels, decimal[] Income, decimal[] Expense) MonthlyTotals(
        IEnumerable<BudgetTransaction> transactions, int months = 6)
    {
        var now = DateTime.UtcNow;
        var start = new DateTime(now.Year, now.Month, 1).AddMonths(-(months - 1));
        var labels = new string[months];
        var income = new decimal[months];
        var expense = new decimal[months];

        for (int i = 0; i < months; i++)
        {
            var m = start.AddMonths(i);
            labels[i] = m.ToString("MMM");
            foreach (var tx in transactions)
            {
                if (tx.TransactionDate.Year != m.Year || tx.TransactionDate.Month != m.Month) continue;
                if (tx.Type == "Income") income[i] += tx.Amount;
                else expense[i] += tx.Amount;
            }
        }
        return (labels, income, expense);
    }
}
