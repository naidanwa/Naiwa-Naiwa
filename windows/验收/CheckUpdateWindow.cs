using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Standalone harness compiled with COMPANION_QA. Off-screen only, no live updater, hooks or profile.
internal static class CheckUpdateWindow
{
    [STAThread]
    private static int Main()
    {
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var file = Path.Combine(Path.GetTempPath(), "NaiwaQA-" + Guid.NewGuid().ToString("N"), "position.txt");
        var pet = new PetWindow(new Artwork(), file);
        if (pet.Updates.Supported) throw new Exception("QA must start offline");
        var session = new UpdateSession(Path.ChangeExtension(file, "updates"), true);
        typeof(PetWindow).GetProperty("Updates", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(pet, session, null);
        var panel = new PetSettings(pet);
        var root = (FrameworkElement)panel.Content;
        panel.ShowUpdates();
        if (((StackPanel)root.FindName("SystemPage")).Visibility != Visibility.Visible) throw new Exception("system tab");
        var check = (Button)root.FindName("CheckNow");
        if (!check.IsEnabled || !session.Begin(true, 0, false)) throw new Exception("manual check");
        panel.RefreshUpdate();
        if (check.IsEnabled) throw new Exception("busy");
        session.Complete(CheckUpdates.Select(CheckUpdates.Row("0.4.1-preview")), true, false, 1);
        panel.RefreshUpdate();
        var details = (TextBlock)root.FindName("UpdateDetails");
        if (details.Visibility != Visibility.Visible || !details.Text.Contains("0.4.1-preview")
            || !details.Text.Contains("修复位置") || !check.IsEnabled) throw new Exception("update details");
        root.Measure(new Size(344, 516));
        root.Arrange(new Rect(0, 0, 344, 516));
        root.UpdateLayout();
        var bitmap = new RenderTargetBitmap(344, 516, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(root);
        if (pet.IsVisible || panel.IsVisible || details.ActualHeight <= 0) throw new Exception("render failed");
        panel.Close();
        pet.Close();
        app.Shutdown();
        Console.WriteLine("PASS: WPF control panel off-screen preview. Synthetic release; no download, installer or live update.");
        return 0;
    }
}

