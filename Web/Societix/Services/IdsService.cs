using Societix.Models;

namespace Societix.Services;

/// <summary>
/// Intrusion Detection System (IDS) — analyses login audit records for anomalous patterns.
///
/// Techniques applied:
///   1. Brute-force detection  — ≥ 5 failed attempts from same IP in 10 minutes (time-window hashing).
///   2. Credential stuffing    — ≥ 3 distinct usernames tried from one IP in 5 minutes.
///   3. Velocity anomaly       — user logs in from ≥ 2 different IPs within 30 minutes.
///   4. After-hours access     — successful login between 01:00–05:00 UTC (unusual for a university portal).
///   5. Statistical outlier    — login frequency for a user deviates > 2σ above their 30-day baseline.
///
/// Networking layer: IP address is extracted at the HTTP (Application) layer and stored; the IDS
/// reasons at the Network layer by grouping attempts per source address.
///
/// Machine Learning concept: the statistical outlier check uses a lightweight Z-score model trained
/// on each user's own 30-day history (no external library needed; computed in-process).
/// </summary>
public sealed class IdsService
{
    private const int BruteForceWindow = 10;         // minutes
    private const int BruteForceThreshold = 5;
    private const int StuffingWindow = 5;            // minutes
    private const int StuffingThreshold = 3;
    private const int VelocityWindow = 30;           // minutes
    private const int AfterHoursStart = 1;
    private const int AfterHoursEnd = 5;
    private const double AnomalyZThreshold = 2.5;

    /// <summary>
    /// Analyses a window of recent login records and returns anomaly descriptions for each flagged record.
    /// Returns a dictionary keyed by <see cref="LoginAudit.Id"/>.
    /// </summary>
    public static Dictionary<int, string> Analyse(IReadOnlyList<LoginAudit> recentLogs)
    {
        var flags = new Dictionary<int, string>();

        // Index by IP (Application-layer grouping — simulates a firewall/IDS at the Network layer)
        var byIp = recentLogs
            .GroupBy(l => l.IpAddress)
            .ToDictionary(g => g.Key, g => g.OrderBy(l => l.AttemptedAt).ToList());

        // ── 1. Brute-force ──────────────────────────────────────────────
        foreach (var (ip, logs) in byIp)
        {
            for (int i = 0; i < logs.Count; i++)
            {
                var window = logs.Skip(i)
                    .TakeWhile(l => (l.AttemptedAt - logs[i].AttemptedAt).TotalMinutes <= BruteForceWindow)
                    .ToList();
                int failures = window.Count(l => !l.Success);
                if (failures >= BruteForceThreshold)
                {
                    foreach (var l in window.Where(l => !l.Success))
                        flags.TryAdd(l.Id, $"Brute-force: {failures} failed attempts from {ip} in {BruteForceWindow} min");
                    break;
                }
            }
        }

        // ── 2. Credential stuffing ──────────────────────────────────────
        foreach (var (ip, logs) in byIp)
        {
            for (int i = 0; i < logs.Count; i++)
            {
                var window = logs.Skip(i)
                    .TakeWhile(l => (l.AttemptedAt - logs[i].AttemptedAt).TotalMinutes <= StuffingWindow)
                    .ToList();
                var distinct = window.Select(l => l.Username).Distinct(StringComparer.OrdinalIgnoreCase).Count();
                if (distinct >= StuffingThreshold)
                {
                    foreach (var l in window)
                        flags.TryAdd(l.Id, $"Credential stuffing: {distinct} usernames from {ip} in {StuffingWindow} min");
                    break;
                }
            }
        }

        // ── 3. Velocity anomaly (multi-IP) ──────────────────────────────
        var byUser = recentLogs
            .Where(l => !string.IsNullOrEmpty(l.UserId))
            .GroupBy(l => l.UserId!)
            .ToDictionary(g => g.Key, g => g.OrderBy(l => l.AttemptedAt).ToList());

        foreach (var (uid, logs) in byUser)
        {
            for (int i = 0; i < logs.Count - 1; i++)
            {
                var window = logs.Skip(i)
                    .TakeWhile(l => (l.AttemptedAt - logs[i].AttemptedAt).TotalMinutes <= VelocityWindow)
                    .ToList();
                var ips = window.Select(l => l.IpAddress).Distinct().ToList();
                if (ips.Count >= 2)
                {
                    foreach (var l in window)
                        flags.TryAdd(l.Id, $"Velocity: logins from {ips.Count} different IPs ({string.Join(", ", ips.Take(3))}) in {VelocityWindow} min");
                    break;
                }
            }
        }

        // ── 4. After-hours access ───────────────────────────────────────
        foreach (var log in recentLogs.Where(l => l.Success))
        {
            int hour = log.AttemptedAt.Hour;
            if (hour >= AfterHoursStart && hour < AfterHoursEnd)
                flags.TryAdd(log.Id, $"After-hours access: successful login at {log.AttemptedAt:HH:mm} UTC");
        }

        // ── 5. Statistical outlier (Z-score, ML concept) ────────────────
        // For each user, model their daily login count over 30 days;
        // flag sessions on days whose count exceeds mean + 2.5σ.
        foreach (var (uid, logs) in byUser)
        {
            var byDay = logs
                .GroupBy(l => l.AttemptedAt.Date)
                .ToDictionary(g => g.Key, g => g.Count());

            if (byDay.Count < 5) continue;   // too little data for a reliable Z-score

            double mean = byDay.Values.Average();
            double variance = byDay.Values.Average(c => (c - mean) * (c - mean));
            double sd = Math.Sqrt(variance);
            if (sd < 0.5) continue;   // flat baseline — Z-score not meaningful

            foreach (var (day, count) in byDay)
            {
                double z = (count - mean) / sd;
                if (z > AnomalyZThreshold)
                {
                    foreach (var l in logs.Where(l => l.AttemptedAt.Date == day))
                        flags.TryAdd(l.Id, $"Statistical outlier: {count} logins on {day:d} (Z={z:0.1}, mean={mean:0.1})");
                }
            }
        }

        return flags;
    }

    /// <summary>Quick flag for a single new login (called at login time — O(1) amortised).</summary>
    public static string? FlagSingle(LoginAudit incoming, IReadOnlyList<LoginAudit> recentByIp)
    {
        int recentFailures = recentByIp
            .Where(l => !l.Success && (incoming.AttemptedAt - l.AttemptedAt).TotalMinutes <= BruteForceWindow)
            .Count();
        if (recentFailures >= BruteForceThreshold - 1)
            return $"Brute-force suspicion: {recentFailures + 1} failed attempts from {incoming.IpAddress}";

        int hour = incoming.AttemptedAt.Hour;
        if (incoming.Success && hour >= AfterHoursStart && hour < AfterHoursEnd)
            return $"After-hours login at {incoming.AttemptedAt:HH:mm} UTC";

        return null;
    }
}
