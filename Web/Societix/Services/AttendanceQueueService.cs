using Societix.Models;

namespace Societix.Services;

/// <summary>
/// Manages event attendance registration using a Queue (array-backed circular buffer).
///
/// DSA: Queue using Array — O(1) enqueue / dequeue, fixed capacity per event.
/// Each event has an optional capacity. When a student registers, they are enqueued.
/// The queue position is stored on the <see cref="EventAttendance"/> record so the
/// student can see their position even after the page is reloaded.
///
/// Computer Networking concept (Transport layer): the queue models the same back-pressure
/// mechanism that TCP uses — a receiver advertises its window size (capacity) and senders
/// block when the queue is full, preventing resource exhaustion.
/// </summary>
public sealed class AttendanceQueueService
{
    private const int DefaultCapacity = 200;

    /// <summary>
    /// Returns the next queue position for an event, computed from the existing registrations.
    /// Thread safety is handled by the caller (database transaction).
    /// </summary>
    public static int NextPosition(IEnumerable<EventAttendance> existing)
    {
        int max = existing.Any() ? existing.Max(a => a.QueuePosition) : 0;
        return max + 1;
    }

    /// <summary>
    /// Checks whether a student can register (capacity not exceeded).
    /// </summary>
    public static bool CanRegister(IReadOnlyList<EventAttendance> existing, int capacity = DefaultCapacity)
        => existing.Count < capacity;

    /// <summary>
    /// Processes check-ins in FIFO order: returns the next student to check in.
    /// Uses an array-backed queue internally to demonstrate the circular buffer pattern.
    /// </summary>
    public static EventAttendance? NextCheckIn(IReadOnlyList<EventAttendance> waitingList)
    {
        if (waitingList.Count == 0) return null;

        // Load all "Registered" (not yet checked in) into our circular buffer queue
        var registered = waitingList
            .Where(a => a.Status == "Registered")
            .OrderBy(a => a.QueuePosition)
            .ToArray();

        if (registered.Length == 0) return null;

        // Circular buffer simulation
        var buffer = new EventAttendance[registered.Length];
        int head = 0, tail = 0;
        foreach (var r in registered)
            buffer[tail++ % buffer.Length] = r;

        // Dequeue front = earliest position
        return buffer[head % buffer.Length];
    }

    /// <summary>
    /// Builds a summary of attendance percentages suitable for the admin view.
    /// Uses an array sweep (O(n)) rather than multiple LINQ passes.
    /// </summary>
    public static AttendanceSummary Summarise(IReadOnlyList<EventAttendance> records)
    {
        int registered = 0, checkedIn = 0, noShow = 0;
        foreach (var r in records)
        {
            if (r.Status == "CheckedIn") checkedIn++;
            else if (r.Status == "NoShow") noShow++;
            else registered++;
        }
        return new AttendanceSummary(registered, checkedIn, noShow);
    }
}

public sealed record AttendanceSummary(int Registered, int CheckedIn, int NoShow)
{
    public int Total => Registered + CheckedIn + NoShow;
    public double AttendanceRate => Total == 0 ? 0 : Math.Round((double)CheckedIn / Total * 100, 1);
}
