using System;
using System.Globalization;
using System.IO;

// Only calendar day, elapsed seconds and totals are persisted. No input history.
internal sealed class CompanionProgress
{
    private readonly string path;
    private string day;
    private double seconds, previous, lastSave, lastPat = -10;
    internal int TodayMinutes { get { return (int)(seconds / 60); } }
    internal int Days { get; private set; }
    internal long Keys, Pats;

    internal CompanionProgress(string path)
    {
        this.path = path;
        if (File.Exists(path))
        {
            var data = File.ReadAllLines(path);
            if (data.Length == 5)
            {
                day = data[0];
                int count, elapsed;
                if (int.TryParse(data[1], out count)) Days = count;
                if (int.TryParse(data[2], out elapsed)) seconds = elapsed;
                long.TryParse(data[3], out Keys);
                long.TryParse(data[4], out Pats);
            }
        }
        CheckDay();
    }

    private void CheckDay()
    {
        var today = DateTime.Today.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        if (today == day) return;
        day = today;
        seconds = 0;
        Days++;
    }

    internal bool Tick(double now, bool active)
    {
        double elapsed = now - previous;
        if (elapsed < 1) return false;
        previous = now;
        if (!active) return false;
        CheckDay();
        if (elapsed < 5) seconds += elapsed;
        if (now - lastSave >= 30)
        {
            Save();
            lastSave = now;
        }
        return true;
    }

    internal void Pat(double now)
    {
        if (now - lastPat > .6) Pats++;
        lastPat = now;
    }

    internal void Save()
    {
        // Keep the last good totals if a temporary file lock blocks this periodic save.
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            var temp = path + ".tmp";
            File.WriteAllLines(temp, new[] { day, Days.ToString(), ((int)seconds).ToString(), Keys.ToString(), Pats.ToString() });
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}

// Stickers are a projection of the two existing totals, not a second save file.
// No streaks or daily claims: an earned sticker never needs to be earned again.
internal sealed class JournalMilestone
{
    internal static readonly JournalMilestone[] All =
    {
        new JournalMilestone("FirstHello", "初见", true, 1),
        new JournalMilestone("LittleSprout", "萌芽", true, 7),
        new JournalMilestone("MoonBoat", "月亮船", true, 30),
        new JournalMilestone("WarmHeart", "心动", false, 1),
        new JournalMilestone("PalmFlower", "掌心花", false, 25),
        new JournalMilestone("Sunshine", "小暖阳", false, 100)
    };

    internal readonly string Art, Title;
    internal readonly bool ByDays;
    internal readonly int Goal;

    private JournalMilestone(string art, string title, bool byDays, int goal)
    {
        Art = art;
        Title = title;
        ByDays = byDays;
        Goal = goal;
    }

    internal bool Earned(int days, long pats)
    {
        return (ByDays ? days : pats) >= Goal;
    }

    internal string Caption(int days, long pats)
    {
        var prefix = Earned(days, pats) ? (ByDays ? "陪伴" : "抚摸")
            : Math.Max(0L, ByDays ? days : pats).ToString(CultureInfo.InvariantCulture) + "/";
        return prefix + Goal + (ByDays ? "天" : "次");
    }
}
