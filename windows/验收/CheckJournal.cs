using System;
using System.Globalization;
using System.IO;

internal static class CheckJournal
{
    private static int checks;
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        checks++;
    }
    private static int Unlocked(CompanionProgress data)
    {
        return Array.FindAll(JournalMilestone.All, x => x.Earned(data.Days, data.Pats)).Length;
    }
    internal static void Main(string[] args)
    {
        string path = Path.Combine(args[0], "synthetic.companion");
        var stamps = JournalMilestone.All;
        int[] thresholds = { 1, 7, 30, 1, 25, 100 };
        Check(stamps.Length == thresholds.Length, "six stickers");
        for (int i = 0; i < stamps.Length; i++)
        {
            var stamp = stamps[i];
            int n = thresholds[i];
            bool byDays = i < 3;
            Check(stamp.Goal == n && stamp.ByDays == byDays, "threshold");
            Check(!stamp.Earned(byDays ? n - 1 : int.MaxValue, byDays ? long.MaxValue : n - 1), "unrelated counter");
            Check(stamp.Caption(n - 1, n - 1) == (n - 1) + "/" + n + (byDays ? "天" : "次"), "locked progress");
            Check(stamp.Earned(byDays ? n : 0, byDays ? 0 : n), "exact threshold");
            Check(stamp.Earned(int.MaxValue, long.MaxValue), "large totals");
            Check(stamp.Caption(int.MaxValue, long.MaxValue) == (byDays ? "陪伴" : "抚摸") + n + (byDays ? "天" : "次"),
                "unlocked caption");
        }
        var blank = new CompanionProgress(path);
        Check(blank.Days == 1 && blank.Pats == 0 && Unlocked(blank) == 1, "new empty profile");
        blank.Pat(1);
        blank.Pat(1.1);
        Check(blank.Pats == 1 && Unlocked(blank) == 2, "one continuous pet");
        blank.Save();
        Check(File.ReadAllLines(path).Length == 5, "compatible format");
        var today = DateTime.Today;
        File.WriteAllLines(path, new[] { today.ToString("yyyyMMdd", CultureInfo.InvariantCulture), "6", "612", "5000000000", "24" });
        var current = new CompanionProgress(path);
        Check(current.TodayMinutes == 10 && current.Days == 6 && current.Keys == 5000000000 && current.Pats == 24, "old data");
        Check(Unlocked(current) == 2, "only two unlocked");
        current.Pat(1);
        Check(Unlocked(current) == 3 && current.Pats == 25, "threshold reached during session");
        current.Save();
        var saved = File.ReadAllLines(path);
        Check(saved.Length == 5 && saved[3] == "5000000000" && saved[4] == "25", "legacy saved values");
        saved[0] = today.AddDays(-21).ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        File.WriteAllLines(path, saved);
        var returned = new CompanionProgress(path);
        Check(returned.Days == 7 && returned.Pats == 25 && returned.TodayMinutes == 0 && Unlocked(returned) == 4,
            "gap adds one active day, earned stickers retained");
        returned.Save();
        Check(Unlocked(new CompanionProgress(path)) == 4, "same day restart");
        File.WriteAllLines(path, new[] { saved[0], "29", "0", "0", "100" });
        Check(Unlocked(new CompanionProgress(path)) == 6, "complete collection");
        Console.WriteLine("PASS: " + checks + " journal checks, synthetic five-line saves only.");
    }
}
