using System;
using System.IO;
using System.Text;
using System.Threading;

// Offline fixtures only. Does not invoke the network, UI, or the installer.
internal static class CheckUpdates
{
    private const string Current = "0.4.0-preview";
    private static int count;
    private static void Check(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException(name);
        ++count;
    }
    internal static string Row(string version)
    {
        string tag = "v" + version;
        string file = "Naidanwa-" + version + "-Windows-x64-setup.exe";
        return "{\"tag_name\":\"" + tag + "\",\"prerelease\":" + (version.EndsWith("-preview") ? "true" : "false") +
            ",\"draft\":false,\"html_url\":\"" + ReleaseFeed.Page + "/tag/" + tag +
            "\",\"author\":{\"id\":1},\"body\":\"## 新版\\n- 修复位置\\nhttps://example.invalid\\n\\u202e\","
            + "\"assets\":[{\"name\":\"mac.zip\"},{\"name\":\"" + file +
            "\",\"state\":\"uploaded\",\"size\":123456,\"browser_download_url\":\"" + ReleaseFeed.Page +
            "/download/" + tag + "/" + file + "\",\"digest\":\"sha256:" + new string('a',64) + "\"}]}";
    }
    internal static ReleaseFeed Select(string rows, string current = Current)
    {
        return ReleaseFeed.Select(Encoding.UTF8.GetBytes("[" + rows + "]"), current);
    }
    private static void Reject(string input)
    {
        bool rejected;
        try { rejected = ReleaseFeed.Select(Encoding.UTF8.GetBytes(input), Current) == null; }
        catch (Exception) { rejected = true; }
        Check(rejected, "Unexpected acceptance: " + input.Substring(0, Math.Min(80, input.Length)));
    }
    internal static int Main(string[] args)
    {
        if (args.Length != 1 || !Path.IsPathRooted(args[0]) || Directory.Exists(args[0])) return 2;
        Directory.CreateDirectory(args[0]);
        var newer = Row("0.4.1-preview");
        var candidate = Select(newer);
        Check(candidate != null && candidate.Tag == "v0.4.1-preview", "preview");
        Check(candidate.Link == "https://github.com/naidanwa/Naiwa-Naiwa/releases/tag/v0.4.1-preview", "canonical origin");
        Check(candidate.Sha256 == new string('a', 64), "digest");
        Check(candidate.Notes.Contains("修复位置") && !candidate.Notes.Contains("://") && !candidate.Notes.Contains("\u202e"), "plain notes");
        Check(Select(Row("0.4.0")).Tag == "v0.4.0", "promote");
        Check(Select(Row("0.4.0"), "0.4.0") == null, "already stable");
        Check(Select(newer, "0.4.0") == null, "stable rejects preview");
        Check(Select(newer + "," + Row("0.5.0") + "," + Row("2.0.0-preview"), "0.4.0").Tag == "v0.5.0", "stable selection");
        Check(Select(Row("0.10.0-preview") + "," + Row("0.9.0") + "," + newer).Tag == "v0.10.0-preview", "numeric ordering");
        Check(Select(Row("0.5.0") + "," + Row("0.5.0-preview")).Tag == "v0.5.0", "stable outranks preview");
        Check(Select("") == null, "empty");
        Check(Select(Row("0.2.0-preview") + "," + Row("0.1.0-preview")) == null, "old bridge");
        Check(Select(newer.Replace("修复位置", new string('x', 512))).Notes.Length <= 111, "bounded summary");
        foreach (var version in new[]{ "0.4.0-preview", "0.3.0", "1", "1.2", "1.1.9-alpha", "1.1.0+build",
            "0.5.0-preview.2", "../7.0.0", "1.2.3/evil", "0.09.0", "0.0.0", "999999.1.1", "0.5.0%20" })
            Check(Select(Row(version)) == null, "invalid or old " + version);
        foreach (var row in new[]{
            newer.Replace("\"draft\":false", "\"draft\":true"),
            newer.Replace("\"prerelease\":true", "\"prerelease\":false"),
            newer.Replace("github.com", "github.com.example.invalid"),
            newer.Replace("/tag/", "/evil/"), newer.Replace("/download/", "/bad/"),
            newer.Replace("-Windows-x64-", "-Windows-x86-"), newer.Replace("-setup.exe", "-portable.zip"),
            newer.Replace("state\":\"uploaded", "state\":\"open"),
            newer.Replace("123456", "0"), newer.Replace("123456", "2147483648"),
            newer.Replace("https:", "http:"), newer.Replace("sha256:", "md5:"), newer.Replace(new string('a',64), "abc"),
            newer.Replace("Naiwa-Naiwa", "Naiwa-Naiwa-fork"), newer.Replace("Naidanwa-", "NAIDANWA-") })
            Check(Select(row) == null, "reject invalid candidate");
        Reject("null");
        Reject("{}");
        Reject("[{\"tag_name\":\"v1.0.0\"}]");
        Reject("<html>Rate limited</html>");
        Reject("[" + newer.Replace("\"draft\":false,", "") + "]");
        Reject(new string('x', ReleaseFeed.MaxBytes + 1));
        Reject("[" + new string('[', 400) + "1" + new string(']', 400) + "]");
        bool bounded = false;
        try { ReleaseFeed.ReadBounded(new MemoryStream(new byte[ReleaseFeed.MaxBytes + 1]), CancellationToken.None); }
        catch (InvalidDataException) { bounded = true; }
        Check(bounded, "stream bounded");
        bool cancelled = false;
        try { ReleaseFeed.ReadBounded(new MemoryStream(new byte[1]), new CancellationToken(true)); }
        catch (OperationCanceledException) { cancelled = true; }
        Check(cancelled, "cancelled");
        string prefs = Path.Combine(args[0], "position.updates");
        var state = new UpdateSession(prefs, true);
        Check(state.Automatic && !state.Begin(false, 59, false), "warmup");
        Check(!state.Begin(false, 60, true), "privacy");
        Check(state.Begin(false, 61, false), "auto check");
        Check(!state.Begin(true, 90, false), "coalesce");
        state.Complete(candidate, true, false, 91);
        Check(state.CanAnnounce && !state.Checking, "ready for nudge");
        state.ShowNotice(92);
        Check(!state.CanAnnounce && state.NoticeOpacity(93) == 1 && state.NoticeOpacity(98) == 0, "6 second bubble");
        Check(!state.Begin(false, 91 + 6*3600 - 1, false) && state.Begin(false, 91 + 6*3600, false), "6h window");
        state.Complete(null, false, false, 21700);
        Check(state.Available == candidate && !state.CanAnnounce && state.Status.Contains("暂时"), "offline");
        Check(!state.Begin(false, 23499, false) && state.Begin(false, 23500, false), "30min backoff");
        state.SetAutomatic(false, 23501);
        state.Complete(Select(Row("0.7.0")), true, false, 23502);
        Check(state.Available == candidate && !state.CanAnnounce, "opt-out in flight");
        state = new UpdateSession(prefs, true);
        Check(!state.Automatic && !state.Begin(false, 50000, false), "persistent opt-out");
        Check(state.Begin(true, 0, false), "manual while off");
        state.Complete(candidate, true, false, 1);
        Check(state.Available == candidate && !state.CanAnnounce, "manual");
        Check(!state.Begin(true, 2, false), "rapid repeat");
        state.SetAutomatic(true, 10);
        Check(!state.CanAnnounce && state.Begin(false, 70, false), "dedup across restart");
        state.Complete(Select(Row("0.7.0")), true, true, 71);
        Check(state.Available == candidate, "private in flight");
        Check(state.Begin(true, 90, false), "after privacy");
        state.Complete(null, true, false, 91);
        Check(state.Available == null, "release withdrawn");
        var legacy = new UpdateSession(prefs, false);
        Check(!legacy.Automatic && !legacy.Begin(false, 120, false) && !legacy.Begin(true, 120, false), "unsupported");
        File.WriteAllText(prefs, "corrupt");
        state = new UpdateSession(prefs, true);
        Check(!state.Automatic && state.SaveWarning != null, "bad prefs fail closed");
        state = new UpdateSession(Path.Combine(prefs, "read-only"), true);
        state.SetAutomatic(true, 0);
        state.SetAutomatic(false, 1);
        Check(!state.Automatic && state.SaveWarning != null, "unwritable");
        Check(Directory.GetFiles(args[0]).Length == 1, "no position or companion changes");
        Console.WriteLine("PASS: " + count + " offline update checks.");
        return 0;
    }
}

