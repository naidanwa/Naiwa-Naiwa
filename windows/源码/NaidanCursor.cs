using System;
using System.ComponentModel;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Xml.Linq;
using Microsoft.Win32;

internal static class NaidanCursor
{
    private const string Key = @"Control Panel\Cursors";
    private static readonly string[] Roles = { "Arrow", "Hand", "AppStarting", "Wait", "IBeam", "SizeWE", "SizeNS" };
    private static readonly string[] Values = Roles.Concat(new[] { "", "Scheme Source" }).ToArray();
    private static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NaidanDesktopPet", "Cursors");

    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)]
    internal static extern bool Reload(uint action, uint param, IntPtr data, uint flags);

    // Windows persists the selection. Read it directly so the standalone switcher can change it too.
    private static string ActiveBackup(RegistryKey key)
    {
        var arrow = key.GetValue("Arrow") as string;
        if (string.IsNullOrEmpty(arrow)) return null;
        var folder = Path.GetDirectoryName(arrow);
        if (string.IsNullOrEmpty(folder) || !Roles.All(r => string.Equals(key.GetValue(r) as string,
            Path.Combine(folder, r + ".ani"), StringComparison.OrdinalIgnoreCase))) return null;
        if (string.Equals(folder, Folder, StringComparison.OrdinalIgnoreCase))
            return Path.Combine(Folder, "Original.xml");
        if ((string)key.GetValue("") == "奶蛋 · 动态指针" && Path.GetFileName(folder) == "Naidan")
            return Path.Combine(Path.GetDirectoryName(folder), "Original.xml");
        return null;
    }

    internal static bool CanChangeSystem
    {
        get
        {
#if COMPANION_PREVIEW || MODERN_PREVIEW
            return false;
#else
            return true;
#endif
        }
    }

    private static bool PackExists { get { return File.Exists(Path.Combine(Naidan.Home, "素材", "naidan-cursors.zip")); } }
    internal static bool CanToggle { get { return CanChangeSystem && (PackExists || Enabled); } }

    internal static string CurrentFile(string role)
    {
        if (!CanChangeSystem) return null;
        using (var key = Registry.CurrentUser.OpenSubKey(Key))
            return key != null && ActiveBackup(key) != null ? key.GetValue(role) as string : null;
    }

    internal static bool Enabled { get { return CurrentFile("Arrow") != null; } }

    private static XElement Snapshot(RegistryKey key)
    {
        var saved = new XElement("Cursors");
        foreach (var name in Values)
        {
            var value = key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            if (value != null) saved.Add(new XElement("Item", new XAttribute("name", name),
                new XAttribute("type", key.GetValueKind(name)), value));
        }
        return saved;
    }

    private static void Restore(RegistryKey key, XElement saved)
    {
        foreach (var name in Values)
        {
            var item = saved.Elements("Item").SingleOrDefault(e => (string)e.Attribute("name") == name);
            if (item == null) key.DeleteValue(name, false);
            else key.SetValue(name, item.Value, (RegistryValueKind)Enum.Parse(typeof(RegistryValueKind), (string)item.Attribute("type")));
        }
    }

    internal static void SetEnabled(bool enabled)
    {
        if (!CanChangeSystem || (enabled && !PackExists))
            throw new InvalidOperationException("当前版本没有授权的奶蛋指针素材，或为隔离预览。");
        using (var key = Registry.CurrentUser.OpenSubKey(Key, true))
        {
            if (key == null) throw new IOException("无法读取 Windows 指针设置。");
            var backup = ActiveBackup(key);
            if (enabled == (backup != null)) return;
            var before = Snapshot(key);
            XElement original = null;
            if (enabled)
            {
                // Keep Windows' cursor paths valid if the portable pet folder moves.
                Directory.CreateDirectory(Folder);
                using (var zip = ZipFile.OpenRead(Path.Combine(Naidan.Home, "素材", "naidan-cursors.zip")))
                {
                    foreach (var role in Roles)
                    {
                        var entry = zip.GetEntry(role + ".ani");
                        if (entry == null) throw new InvalidDataException("奶蛋指针素材不完整。");
                        entry.ExtractToFile(Path.Combine(Folder, entry.Name), true);
                    }
                }
                before.Save(Path.Combine(Folder, "Original.xml"));
            }
            else
            {
                if (!File.Exists(backup)) throw new IOException("找不到原指针备份，请在 Windows 鼠标设置中选择指针方案。");
                original = XElement.Load(backup);
                if (original.Name != "Cursors" || !original.Elements("Item").Any())
                    throw new InvalidDataException("原指针备份无效。");
            }
            try
            {
                if (enabled)
                {
                    foreach (var role in Roles)
                        key.SetValue(role, Path.Combine(Folder, role + ".ani"), RegistryValueKind.ExpandString);
                    key.SetValue("", "");
                    key.SetValue("Scheme Source", 0, RegistryValueKind.DWord);
                }
                else Restore(key, original);
                if (!Reload(0x57, 0, IntPtr.Zero, 2)) throw new Win32Exception(Marshal.GetLastWin32Error());
            }
            catch
            {
                Restore(key, before);
                Reload(0x57, 0, IntPtr.Zero, 2);
                throw;
            }
        }
    }
}
