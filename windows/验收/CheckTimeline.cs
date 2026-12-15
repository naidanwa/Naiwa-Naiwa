using System;

internal static class CheckTimeline
{
    private static int frames, checks;
    static void Check(bool ok, string why)
    {
        checks++;
        if (!ok) throw new Exception(why);
    }
    static void CheckActor(ShiftTimeline.Actor a, double left, double right, double extent, string label)
    {
        Check(!double.IsNaN(a.X) && !double.IsNaN(a.Y) && !double.IsNaN(a.Close), label + " non-finite");
        Check(a.Scale > 0 && a.Scale <= 1.001, label + " scale bounds");
        Check(a.Work >= 0 && a.Work <= 1, label + " work bounds");
        double x = Naidan.BodyCenter + ShiftTimeline.X(a, extent, left, right), r = a.Scale * extent;
        Check(x - r >= left - .0001 && x + r <= right + .0001, label + " stage edge");
    }
    private static void Main()
    {
        foreach (bool toEgg in new[] {false, true})
        {
            double eggCue = ShiftTimeline.EggCue(toEgg), frogCue = ShiftTimeline.FrogCue(toEgg);
            Check(eggCue + ShiftTimeline.EggDuration <= frogCue || frogCue + ShiftTimeline.FrogDuration <= eggCue,
                "voice schedule overlap");
            Check(Math.Max(eggCue + ShiftTimeline.EggDuration, frogCue + ShiftTimeline.FrogDuration) <= ShiftTimeline.Duration,
                "complete audio fits");
            foreach (bool desk in new[] {false, true})
            foreach (int fps in new[] {30, 60})
            foreach (double size in new[] {.4, 1, 3})
            foreach (int edge in new[] {-1, 0, 1})
            {
                // Simulate available units at center and tray/monitor edges at each scale.
                double left = edge == -1 ? 0 : -Math.Min(120, 70 / size);
                double right = (edge == 1 ? 0 : Math.Min(120, 70 / size)) + Naidan.SceneSize;
                int count = (int)Math.Round(ShiftTimeline.Duration * fps);
                var previousFrog = ShiftTimeline.Sample(toEgg, true, 0, desk);
                var previousEgg = ShiftTimeline.Sample(toEgg, false, 0, desk);
                Check(previousFrog.Visible == toEgg && previousEgg.Visible != toEgg, "initial single actor");
                Check(Math.Abs((toEgg ? previousFrog : previousEgg).X) < .001, "initial actor centered");
                for (int i = 0; i <= count; i++)
                {
                    double t = i / (double)fps;
                    var frog = ShiftTimeline.Sample(toEgg, true, t, desk);
                    var egg = ShiftTimeline.Sample(toEgg, false, t, desk);
                    CheckActor(frog, left, right, 78, "frog");
                    CheckActor(egg, left, right, 84, "egg");
                    CheckActor(egg, left, right, 102, "egg with wings");
                    if (i > 0 && i < count)
                    {
                        Check(Math.Abs(frog.X - previousFrog.X) * fps < 690, "frog horizontal discontinuity");
                        Check(Math.Abs(egg.X - previousEgg.X) * fps < 390, "egg horizontal discontinuity");
                        Check(Math.Abs(frog.Scale - previousFrog.Scale) * fps < 6.5, "frog perspective discontinuity");
                        Check(Math.Abs(egg.Scale - previousEgg.Scale) * fps < 6.5, "egg perspective discontinuity");
                    }
                    if (t >= .35 && t <= 1.60) Check(frog.Visible && egg.Visible, "both actors should overlap in time");
                    if ((toEgg && t > .245) || (!toEgg && t < 2.02))
                        Check(frog.Work < 1e-9, "retracted frog hands");
                    if (!desk) Check(frog.Seat == 0 && egg.Seat == 0, "no desk means no seat");
                    previousFrog = frog; previousEgg = egg; frames++;
                }
                var end = toEgg ? previousEgg : previousFrog;
                Check(previousFrog.Visible != toEgg && previousEgg.Visible == toEgg, "final single actor");
                double expectedY = !toEgg && !desk ? Naidan.FrogFreeStandOffset : 0;
                Check(Math.Abs(end.X) < .001 && Math.Abs(end.Y - expectedY) < .001 && Math.Abs(end.Scale - 1) < .001, "final role native rest pose");
                if (!toEgg) Check(previousFrog.Work == 1, "frog finishes hand return");
            }
        }
        Console.WriteLine("PASS: " + frames + " timeline samples, " + checks + " assertions; two directions x 30/60fps x desk states x 20/50/150% x horizontal screen edges.");
        Console.WriteLine("Geometry timeline only; not a WPF or audio playback test.");
    }
}
