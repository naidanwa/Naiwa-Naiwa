using System;

// An in-memory, monotonic timer. No input events, timestamps, or preferences are stored on disk.
internal sealed class FocusSession
{
    private enum Phase { Ready, Working, Resting, Done }
    private Phase phase;
    private double deadline, remaining;
    internal int Minutes { get; private set; }
    internal int CompletedRounds { get; private set; }
    internal int CompletedMinutes { get; private set; }
    internal bool Running { get { return phase == Phase.Working; } }
    internal bool Paused { get { return phase == Phase.Resting; } }
    internal bool Completed { get { return phase == Phase.Done; } }
    internal int RemainingSeconds { get { return (int)Math.Ceiling(remaining); } }
    internal double Fraction { get { return 1 - remaining / (Minutes * 60); } }

    internal FocusSession() { Select(25); }

    internal void Select(int minutes)
    {
        if (Running || Paused || (minutes != 15 && minutes != 25 && minutes != 45)) return;
        Minutes = minutes;
        End();
    }

    internal void End()
    {
        phase = Phase.Ready;
        remaining = Minutes * 60;
    }

    internal void Toggle(double now)
    {
        if (Running)
        {
            // A click on the deadline should finish exactly once, not start another round.
            Tick(now);
            if (Running) phase = Phase.Resting;
            return;
        }
        if (!Paused) remaining = Minutes * 60;
        deadline = now + remaining;
        phase = Phase.Working;
    }

    // Repaint the panel only on displayed second changes. Don't accumulate dispatcher jitter.
    internal bool Tick(double now)
    {
        if (!Running) return false;
        int before = RemainingSeconds;
        remaining = Math.Min(remaining, Math.Max(0, deadline - now));
        if (remaining > 0) return before != RemainingSeconds;
        phase = Phase.Done;
        CompletedRounds++;
        CompletedMinutes += Minutes;
        return true;
    }

    internal double NoticeOpacity(double now)
    {
        double age = now - deadline;
        if (!Completed || age < 0 || age >= 4) return 0;
        return Math.Min(1, Math.Min(age / .16, (4 - age) / .4));
    }
}
