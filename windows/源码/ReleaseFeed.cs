using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Xml;

// Read-only notification feed. No URLs from the JSON are ever opened or executed.
// Only a user click may open a locally constructed HTTPS GitHub release page.
internal sealed class ReleaseFeed
{
    internal const string Page = "https://github.com/naidanwa/Naiwa-Naiwa/releases";
    internal const string Query = "https://api.github.com/repos/naidanwa/Naiwa-Naiwa/releases?per_page=30";
    internal const int MaxBytes = 1024 * 1024;
    private const long MaxSetupSize = 1024L * 1024 * 1024;
    private static readonly Regex VersionRule = new Regex(
        @"\Av(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})(-preview)?\z",
        RegexOptions.CultureInvariant);
    private static readonly Regex DigestRule = new Regex(@"\Asha256:[0-9a-fA-F]{64}\z", RegexOptions.CultureInvariant);

    [DataContract]
    private sealed class Release
    {
        [DataMember] internal string tag_name { get; set; }
        [DataMember] internal string html_url { get; set; }
        [DataMember] internal string body { get; set; }
        [DataMember(IsRequired = true)] internal bool draft { get; set; }
        [DataMember(IsRequired = true)] internal bool prerelease { get; set; }
        [DataMember] internal Asset[] assets { get; set; }
    }
    [DataContract]
    private sealed class Asset
    {
        [DataMember] internal string name { get; set; }
        [DataMember] internal string state { get; set; }
        [DataMember] internal string browser_download_url { get; set; }
        [DataMember] internal string digest { get; set; }
        [DataMember] internal long size { get; set; }
    }

    internal readonly string Tag, Notes, FileName, Sha256;
    internal string Link { get { return Page + "/tag/" + Tag; } }
    private ReleaseFeed(Release release, Asset asset)
    {
        Tag = release.tag_name;
        Notes = PlainNotes(release.body);
        FileName = asset.name;
        Sha256 = asset.digest.Substring(7).ToLowerInvariant();
    }

    // Only display a short, plain-text preview. Never interpret Markdown/HTML/XAML.
    private static string PlainNotes(string body)
    {
        var clean = new StringBuilder();
        foreach (var raw in (body ?? "").Split('\n'))
        {
            string line = raw.Trim().TrimStart('#', '-', '*', ' ').Trim();
            if (line == "" || line.Contains("://") || line.Contains("www.") || line.Contains("<")
                || line.Contains("](") || line.StartsWith("SHA", StringComparison.OrdinalIgnoreCase)) continue;
            if (clean.Length != 0) clean.Append(" · ");
            foreach (char c in line)
            {
                if (char.IsControl(c) || char.IsSurrogate(c) || char.GetUnicodeCategory(c) == UnicodeCategory.Format) continue;
                if (clean.Length == 110) return clean.Append("…").ToString();
                clean.Append(c);
            }
            if (clean.Length >= 107) break;
        }
        return clean.Length == 0 ? "请到官方发布页查看本次改动。" : clean.ToString();
    }

    // A stable release outranks the preview with the same numeric version.
    private static Version ParseTag(string tag, out bool preview)
    {
        preview = false;
        if (tag == null || tag.Length > 30) return null;
        Match match = VersionRule.Match(tag);
        if (!match.Success) return null;
        preview = match.Groups[4].Success;
        return new Version(int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture),
            int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture),
            int.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture), preview ? 0 : 1);
    }

    internal static ReleaseFeed Select(byte[] data, string current)
    {
        if (data == null || data.Length == 0 || data.Length > MaxBytes) throw new InvalidDataException();
        bool previews;
        var best = ParseTag("v" + current, out previews);
        if (best == null) throw new InvalidDataException();
        var limits = new XmlDictionaryReaderQuotas { MaxDepth = 24, MaxStringContentLength = 131072,
            MaxArrayLength = MaxBytes, MaxBytesPerRead = 4096, MaxNameTableCharCount = 16384 };
        Release[] releases;
        using (var reader = JsonReaderWriterFactory.CreateJsonReader(data, limits))
        {
            var parser = new DataContractJsonSerializer(typeof(Release[]),
                new DataContractJsonSerializerSettings { MaxItemsInObjectGraph = 48000 });
            releases = (Release[])parser.ReadObject(reader);
        }
        if (releases == null || releases.Length > 30) throw new InvalidDataException();
        ReleaseFeed found = null;
        foreach (var release in releases)
        {
            if (release == null || release.draft || release.assets == null) continue;
            bool preview;
            Version candidate = ParseTag(release.tag_name, out preview);
            if (candidate == null || candidate <= best || preview != release.prerelease || (preview && !previews)) continue;
            string tag = release.tag_name;
            if (release.html_url != Page + "/tag/" + tag) continue;
            string file = "Naidanwa-" + tag.Substring(1) + "-Windows-x64-setup.exe";
            Asset selected = null;
            foreach (var asset in release.assets)
            {
                if (asset == null || asset.name != file) continue;
                if (selected != null) throw new InvalidDataException();
                selected = asset;
            }
            if (selected == null || selected.state != "uploaded"
                || selected.browser_download_url != Page + "/download/" + tag + "/" + file
                || selected.size <= 0 || selected.size > MaxSetupSize
                || !DigestRule.IsMatch(selected.digest ?? "")) continue;
            best = candidate;
            found = new ReleaseFeed(release, selected);
        }
        return found;
    }

    // Called only on a worker. The OS supplies TLS and certificate validation.
    internal static ReleaseFeed Fetch(string current, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        HttpWebRequest request = (HttpWebRequest)WebRequest.Create(Query);
        request.Method = "GET";
        request.UserAgent = "Naiwa-Naidan/" + current;
        request.Accept = "application/vnd.github+json";
        request.AllowAutoRedirect = false;
        request.UseDefaultCredentials = false;
        request.Timeout = request.ReadWriteTimeout = 12000;
        using (token.Register(request.Abort))
        using (var response = (HttpWebResponse)request.GetResponse())
        {
            string media = (response.ContentType ?? "").Split(';')[0].Trim();
            if (response.StatusCode != HttpStatusCode.OK || response.ResponseUri.AbsoluteUri != Query
                || response.ContentLength > MaxBytes ||
                (!media.Equals("application/json", StringComparison.OrdinalIgnoreCase)
                    && !media.Equals("application/vnd.github+json", StringComparison.OrdinalIgnoreCase))) throw new InvalidDataException();
            using (var input = response.GetResponseStream())
                return Select(ReadBounded(input, token), current);
        }
    }

    internal static byte[] ReadBounded(Stream input, CancellationToken token)
    {
        var buffer = new byte[8192];
        using (var memory = new MemoryStream())
        {
            int count;
            while ((count = input.Read(buffer, 0, buffer.Length)) > 0)
            {
                token.ThrowIfCancellationRequested();
                if (memory.Length + count > MaxBytes) throw new InvalidDataException();
                memory.Write(buffer, 0, count);
            }
            return memory.ToArray();
        }
    }
}

