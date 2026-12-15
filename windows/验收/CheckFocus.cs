using System;
internal static class CheckFocus
{
    private static int checks;
    private static void Check(bool ok, string why)
    { if (!ok) throw new Exception(why); checks++; }
    private static void Main()
    {
        foreach (int minutes in new[] { 15, 25, 45 })
        {
            var s = new FocusSession();
            Check(s.Minutes == 25 && !s.Running && !s.Completed && !s.Paused, "default");
            s.Select(minutes);
            int duration = 60 * minutes;
            Check(s.RemainingSeconds == duration && s.Fraction == 0, "select");
            s.Select(0); s.Select(-1); s.Select(30);
            Check(s.Minutes == minutes, "reject invalid input");
            s.Toggle(10);
            s.Select(minutes == 15 ? 45 : 15);
            Check(s.Running && s.Minutes == minutes, "lock while running");
            Check(!s.Tick(10.4), "no jitter on first fraction");
            Check(s.Tick(11.125) && s.RemainingSeconds == duration - 1, "time independent of rendering");
            s.Toggle(12.5);
            Check(s.Paused && !s.Running, "pause");
            s.Select(minutes == 15 ? 45 : 15);
            Check(!s.Tick(4000) && s.RemainingSeconds == duration - 2 && s.Minutes == minutes, "pause retains fraction");
            s.Toggle(5000);
            double deadline = 5000 + duration - 2.5;
            s.Tick(deadline - .001);
            Check(s.Running && s.RemainingSeconds == 1, "no early completion");
            Check(s.Tick(deadline) && s.Completed && !s.Running && s.RemainingSeconds == 0 && s.Fraction == 1, "complete once");
            Check(s.NoticeOpacity(deadline + .1) > 0 && s.NoticeOpacity(deadline + .2) == 1
                && s.NoticeOpacity(deadline + 3.9) < 1 && s.NoticeOpacity(deadline + 4) == 0, "notice lifetime");
            Check(!s.Tick(deadline + 600) && s.CompletedRounds == 1 && s.CompletedMinutes == minutes, "summary stays after bubble");
            s.Toggle(deadline + 601);
            Check(s.Running && s.RemainingSeconds == duration && s.NoticeOpacity(deadline + 601) == 0, "repeat full duration");
            s.End();
            Check(!s.Running && !s.Paused && !s.Completed && s.CompletedRounds == 1 && s.RemainingSeconds == duration, "cancel, retain history");
            s.Toggle(20000);
            s.Toggle(20000 + duration);
            Check(s.CompletedRounds == 2 && s.CompletedMinutes == 2 * minutes && s.Completed, "deadline race");
            s.Select(minutes);
            s.Toggle(30000);
            s.Tick(40000);
            Check(s.NoticeOpacity(40000) == 0 && s.CompletedRounds == 3, "late wake no stale bubble");
            s.Toggle(50000);
            s.Toggle(50002);
            s.End();
            Check(s.RemainingSeconds == duration && s.Fraction == 0 && s.CompletedRounds == 3, "cancel from paused");
            for (int i = 0; i < 2; ++i)
            {
                int fps = i == 0 ? 30 : 60;
                s.Toggle(0);
                for (int f = 0; f < fps * duration; ++f)
                {
                    s.Tick((double)f / fps);
                    Check(s.Running && s.RemainingSeconds == duration - f / fps && s.Fraction >= 0 && s.Fraction < 1, "frame-by-frame continuity");
                }
                Check(s.Tick(duration) && s.Completed && s.CompletedRounds == 4 + i, "exact completion");
            }
        }
        Console.WriteLine("PASS: " + checks + " focus checks, 15/25/45 min at 30 & 60 fps, pause, continue, end, replay, late tick and completion.");
    }
}
