using System;
using System.IO;
using System.Threading;
using System.Windows.Threading;

internal sealed partial class PetWindow
{
    private readonly DispatcherTimer updatePoll = new DispatcherTimer(DispatcherPriority.Background);
    private CancellationTokenSource updateRequest;
    private bool updatesClosed;
    internal UpdateSession Updates { get; private set; }

    private void ConfigureUpdates(bool ordinaryLaunch)
    {
#if COMPANION_QA
        ordinaryLaunch = false;
#endif
        bool supported = ordinaryLaunch && Environment.Is64BitProcess
            && Environment.OSVersion.Platform == PlatformID.Win32NT && Environment.OSVersion.Version.Major >= 10;
        Updates = new UpdateSession(Path.ChangeExtension(positionFile, "updates"), supported);
        if (!supported) return;
        updatePoll.Interval = TimeSpan.FromSeconds(30);
        updatePoll.Tick += (s, e) =>
        {
            if (!Updates.Automatic) return;
            TryAnnounceUpdate();
            CheckRelease(false);
        };
        Loaded += (s, e) => { if (Updates.Automatic) updatePoll.Start(); };
        Closed += (s, e) =>
        {
            updatesClosed = true;
            updatePoll.Stop();
            CancelReleaseCheck();
        };
    }

    private void CancelReleaseCheck()
    {
        if (updateRequest != null) updateRequest.CancelAfter(1);
    }

    internal void EnableReleaseChecks(bool enabled)
    {
        Updates.SetAutomatic(enabled, clock.Elapsed.TotalSeconds);
        if (Updates.Automatic) updatePoll.Start();
        else
        {
            updatePoll.Stop();
            CancelReleaseCheck();
        }
        if (settings != null) settings.RefreshUpdate();
    }

    internal void CheckRelease(bool manual)
    {
        if (updatesClosed) return;
        if (!manual && (paused || FullscreenHidden || passwordFocused || !IsVisible)) return;
        bool start = Updates.Begin(manual, clock.Elapsed.TotalSeconds, PrivacyMode);
        if ((manual || start) && settings != null) settings.RefreshUpdate();
        if (!start) return;
        var request = updateRequest = new CancellationTokenSource(12000);
        ThreadPool.QueueUserWorkItem(ignored =>
        {
            ReleaseFeed found = null;
            bool success = false;
            try
            {
                found = ReleaseFeed.Fetch(Naidan.Version, request.Token);
                success = !request.IsCancellationRequested;
            }
            catch (Exception) { /* Offline, malformed payload and timeout must not affect the pet. */ }
            if (Dispatcher.HasShutdownStarted) return;
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
            {
                if (updatesClosed) return;
                updateRequest = null;
                bool accepted = success && !request.IsCancellationRequested;
                request.Dispose();
                Updates.Complete(found, accepted, PrivacyMode, clock.Elapsed.TotalSeconds);
                if (settings != null) settings.RefreshUpdate();
                if (!manual && accepted) TryAnnounceUpdate();
            }));
        });
    }

    private void TryAnnounceUpdate()
    {
        if (!Updates.CanAnnounce || FocusTimer.Running || FocusTimer.Paused) return;
        double now = clock.Elapsed.TotalSeconds;
        if (FocusTimer.NoticeOpacity(now) > 0 || !CanPaintNotice(now)) return;
        Updates.ShowNotice(now);
        if (settings != null) settings.RefreshUpdate();
    }

    private bool CanPaintNotice(double now)
    {
        return source != null && IsVisible && !FullscreenHidden
            && !PrivacyMode && !passwordFocused && !paused && !dragging && handoff == null
            && !motion.Laughing(now) && latestFocusKind == 0 && latestFocusWindow != IntPtr.Zero
            && now - latestFocusAt <= .35 && latestFocusWindow == KeyBubble.Foreground()
            && !ForegroundCoversDisplay();
    }
}

