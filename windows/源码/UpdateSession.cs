using System;
using System.IO;

// All transitions run on the UI dispatcher. Times are from the pet's monotonic clock.
internal sealed class UpdateSession
{
    private readonly string path;
    private readonly bool supported;
    private bool automaticRequest;
    private string announced = "";
    private double nextCheck = 60;
    private double nextClick;
    private double noticeAt = double.NegativeInfinity;

    internal bool Automatic { get; private set; }
    internal bool Checking { get; private set; }
    internal ReleaseFeed Available { get; private set; }
    internal string Status { get; private set; }
    internal string SaveWarning { get; private set; }
    internal bool Supported { get { return supported; } }
    internal bool CanAnnounce { get { return Automatic && Available != null && Available.Tag != announced; } }

    internal UpdateSession(string path, bool supported)
    {
        this.path = path;
        this.supported = supported;
        Status = supported ? "有新版时会提醒你，不会自动安装。" : "此环境不检查更新。";
        if (!supported) return;
        try
        {
            using (var stream = File.OpenRead(path))
            {
                if (stream.Length > 128) throw new InvalidDataException();
                using (var reader = new StreamReader(stream))
                {
                    string mode = reader.ReadLine();
                    if (mode != "on" && mode != "off") throw new InvalidDataException();
                    Automatic = mode == "on";
                    announced = reader.ReadLine() ?? "";
                }
            }
        }
        catch (FileNotFoundException) { Automatic = true; }
        catch (DirectoryNotFoundException) { Automatic = true; }
        catch (Exception) { Automatic = false; SaveWarning = "未能读取更新偏好，已暂停自动检查。"; }
    }

    private void Save()
    {
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var output = new StreamWriter(stream))
            {
                output.WriteLine(Automatic ? "on" : "off");
                output.WriteLine(announced);
            }
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
            SaveWarning = null;
        }
        catch (Exception)
        {
            SaveWarning = "更新偏好未写入，仅本次生效。";
            try { File.Delete(temp); } catch (Exception) { }
        }
    }

    internal void SetAutomatic(bool value, double now)
    {
        if (!supported || Automatic == value) return;
        Automatic = value;
        if (!value) noticeAt = double.NegativeInfinity;
        else nextCheck = now + 60;
        Save();
    }

    internal bool Begin(bool manual, double now, bool privacy)
    {
        if (!supported || Checking || !manual && (!Automatic || now < nextCheck)) return false;
        if (privacy)
        {
            if (manual) Status = "隐私模式下暂停检查，请先关闭隐私模式。";
            return false;
        }
        if (now < nextClick)
        {
            if (manual) Status = "刚刚检查过，请稍后重试。";
            return false;
        }
        automaticRequest = !manual;
        Checking = true;
        Status = "正在检查更新…";
        nextClick = now + 15;
        return true;
    }

    internal void Complete(ReleaseFeed result, bool success, bool privacy, double now)
    {
        if (!Checking) return;
        Checking = false;
        if (privacy || (automaticRequest && !Automatic))
        {
            Status = "已停止检查。";
            return;
        }
        nextCheck = now + (success ? 6 * 3600 : 30 * 60);
        if (!success)
        {
            Status = "暂时无法检查。可稍后重试或查看发布页。";
            return;
        }
        Available = result;
        noticeAt = double.NegativeInfinity;
        Status = result == null ? "没有发现可升级的 Windows 安装包。" : "发现新版 " + result.Tag;
        // The panel already shows a successful manual result, including when automatic
        // checks are off. Acknowledge the tag without changing the user's preference.
        if (!automaticRequest && Available != null && Available.Tag != announced) MarkAnnounced();
    }

    private void MarkAnnounced()
    {
        announced = Available.Tag;
        Save();
    }

    internal void ShowNotice(double now)
    {
        if (!CanAnnounce) return;
        MarkAnnounced();
        noticeAt = now;
    }

    internal double NoticeOpacity(double now)
    {
        double age = now - noticeAt;
        return age >= 0 && age < 6 ? Math.Min(1, Math.Min(age / .2, (6 - age) / .45)) : 0;
    }
}

