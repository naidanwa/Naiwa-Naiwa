using System;
using System.IO;
using System.IO.Compression;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;

internal sealed class PetSettings : Window
{
    private readonly PetWindow pet;
    private readonly FrameworkElement layout;
    private readonly RadioButton[] roles;
    private readonly Slider scale, opacity, keyboardVolume, mouseVolume;
    private readonly CheckBox autoUpdates;
    private readonly CheckBox keyboard, bubbles, sound, quickSound, pause, pass, privacy, topmost, autoHide, dock, liquidCursor;
    private readonly CheckBox clickEffects;
    private readonly RadioButton eco, smooth;
    private readonly ComboBox screens;
    private static readonly string[] OutfitNames = { "无服装", "圣诞奶蛋", "云朵天使", "奶油蝴蝶结", "晚安奶蛋", "温泉蛋" };
    private static readonly string[] ColorNames = { "奶黄", "樱花粉", "薄荷绿", "芋泥紫", "天空蓝" };
    private const int ThumbSize = Naidan.SceneSize / 2;
    private const string WardrobeSheet = "wardrobe-previews.pbgra.gz";
    private static readonly int SheetWidth = OutfitNames.Length * ThumbSize, SheetHeight = ColorNames.Length * ThumbSize;
    private BitmapSource outfitPreviews;
    private EggColor? thumbColor;
    private readonly Image[] outfitThumbs = new Image[OutfitNames.Length];
    private readonly TryOnView preview;
    private readonly RadioButton[] outfitChoices, colorChoices;
    private EggOutfit previewOutfit;
    private EggColor previewColor;
    private bool refreshing;
    private bool cursorSwitching, quitAfterCursorSwitch;
    private const double PanelWidth = 344, PanelHeight = 516;

    // Keep click and work-area coordinates in the same native pixel space.
    [StructLayout(LayoutKind.Sequential)]
    private struct WindowRect { internal int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hwnd, out WindowRect rect);
    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y,
        int width, int height, uint flags);

    internal static System.Drawing.Point PopupOrigin(System.Drawing.Rectangle work,
        System.Drawing.Point click, System.Drawing.Size size, int gap)
    {
        int x = click.X + gap + size.Width <= work.Right ? click.X + gap : click.X - gap - size.Width;
        int y = click.Y + gap + size.Height <= work.Bottom ? click.Y + gap : click.Y - gap - size.Height;
        return new System.Drawing.Point(
            Math.Max(work.Left, Math.Min(x, work.Right - size.Width)),
            Math.Max(work.Top, Math.Min(y, work.Bottom - size.Height)));
    }

    internal static Drawing.Point PopupOriginAvoidingPet(Drawing.Rectangle work,
        Drawing.Point click, Drawing.Size size, int gap, Drawing.Rectangle petBounds)
    {
        var origin = PopupOrigin(work, click, size, gap);
        if (!work.IntersectsWith(petBounds)) return origin;
        int centeredTop = Math.Max(work.Top,
            Math.Min(petBounds.Top + (petBounds.Height - size.Height) / 2, work.Bottom - size.Height));
        int leftRoom = petBounds.Left - work.Left, rightRoom = work.Right - petBounds.Right;
        // Anchor to the pet, not the clicked pixel. Try either side before falling back above or below.
        if (Math.Max(leftRoom, rightRoom) >= size.Width)
        {
            int padding = Math.Min(gap, Math.Max(leftRoom, rightRoom) - size.Width);
            return new Drawing.Point(rightRoom >= leftRoom ? petBounds.Right + padding
                : petBounds.Left - size.Width - padding, centeredTop);
        }

        var best = origin;

        // Prefer a gap; on a tight display, try again without it before allowing any overlap.
        foreach (int padding in new[] { gap, 0 })
        {
            var avoid = petBounds;
            avoid.Inflate(padding, padding);
            if (!avoid.IntersectsWith(new Drawing.Rectangle(origin, size))) return origin;
            var candidates = new[]
            {
                new Drawing.Point(avoid.Right, origin.Y),
                new Drawing.Point(avoid.Left - size.Width, origin.Y),
                new Drawing.Point(origin.X, avoid.Top - size.Height),
                new Drawing.Point(origin.X, avoid.Bottom),
                origin
            };
            long bestOverlap = long.MaxValue;
            double bestDistance = double.MaxValue;
            foreach (var candidate in candidates)
            {
                var p = new Drawing.Point(
                    Math.Max(work.Left, Math.Min(candidate.X, work.Right - size.Width)),
                    Math.Max(work.Top, Math.Min(candidate.Y, work.Bottom - size.Height)));
                var overlap = Drawing.Rectangle.Intersect(avoid, new Drawing.Rectangle(p, size));
                long area = (long)overlap.Width * overlap.Height;
                double dx = p.X - (double)origin.X, dy = p.Y - (double)origin.Y;
                double distance = dx * dx + dy * dy;
                if (area > bestOverlap || (area == bestOverlap && distance >= bestDistance)) continue;
                best = p;
                bestOverlap = area;
                bestDistance = distance;
            }
            if (bestOverlap == 0) return best;
        }
        return best;
    }

    internal void PlaceNear(System.Drawing.Point? click)
    {
        var work = Forms.Screen.FromPoint(click ?? Forms.Cursor.Position).WorkingArea;
        var petBounds = Drawing.Rectangle.Empty;
        var petHandle = new WindowInteropHelper(pet).Handle;
        WindowRect petRect;
        if (click.HasValue && pet.IsVisible && petHandle != IntPtr.Zero && GetWindowRect(petHandle, out petRect))
        {
            petBounds = Drawing.Rectangle.FromLTRB(petRect.Left, petRect.Top, petRect.Right, petRect.Bottom);
            // Ignore the transparent side padding, but keep the existing vertical alignment.
            var view = pet.Content as PetView;
            if (view != null && PresentationSource.FromVisual(view) != null)
            {
                var drawn = view.PanelBounds();
                if (!drawn.IsEmpty && drawn.Width > 0)
                {
                    int left = Math.Max(petBounds.Left, (int)Math.Floor(view.PointToScreen(drawn.TopLeft).X));
                    int right = Math.Min(petBounds.Right, (int)Math.Ceiling(view.PointToScreen(drawn.TopRight).X));
                    if (right > left)
                        petBounds = Drawing.Rectangle.FromLTRB(left, petBounds.Top, right, petBounds.Bottom);
                }
            }
        }
        // Keep the panel above its pet even when the display has no room for both side by side.
        if (Owner == null && petHandle != IntPtr.Zero) Owner = pet;
        var hwnd = new WindowInteropHelper(this).EnsureHandle();
        var source = HwndSource.FromHwnd(hwnd);
        // The first move may switch monitors and change the DPI. Re-read it before the final clamp.
        for (int pass = 0; pass < 2; pass++)
        {
            WindowRect rect;
            if (!GetWindowRect(hwnd, out rect) || source == null || source.CompositionTarget == null) return;
            var dpi = source.CompositionTarget.TransformToDevice;
            Width = Math.Min(PanelWidth, Math.Floor(work.Width / dpi.M11));
            Height = Math.Min(PanelHeight, Math.Floor(work.Height / dpi.M22));
            var size = new System.Drawing.Size(Math.Min(work.Width, (int)Math.Ceiling(Width * dpi.M11)),
                Math.Min(work.Height, (int)Math.Ceiling(Height * dpi.M22)));
            var position = click.HasValue
                ? PopupOriginAvoidingPet(work, click.Value, size, Math.Max(2, (int)Math.Round(4 * dpi.M11)), petBounds)
                : new Drawing.Point(work.Left + (work.Width - size.Width) / 2, work.Top + (work.Height - size.Height) / 2);
            SetWindowPos(hwnd, IntPtr.Zero, position.X, position.Y, size.Width, size.Height,
                0x0004 | 0x0010 | 0x0200); // NOZORDER, NOACTIVATE, NOOWNERZORDER
        }
    }

    internal bool OwnsClickTarget(IntPtr target)
    {
        if (target == IntPtr.Zero) return false;
        if (target == new WindowInteropHelper(this).Handle) return true;
        var popup = screens.IsDropDownOpen && screens.Template != null
            ? screens.Template.FindName("PART_Popup", screens) as Popup : null;
        var popupSource = popup != null && popup.Child != null
            ? PresentationSource.FromVisual(popup.Child) as HwndSource : null;
        return popupSource != null && popupSource.Handle == target;
    }

    internal PetSettings(PetWindow pet)
    {
        this.pet = pet;
#if COMPANION_PREVIEW
        Title = Naidan.AppName;
#else
        Title = Naidan.AppName + "控制面板";
#endif
        WindowStartupLocation = WindowStartupLocation.Manual;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        ResizeMode = ResizeMode.NoResize;
        Width = Math.Min(PanelWidth, SystemParameters.WorkArea.Width);
        Height = Math.Min(PanelHeight, SystemParameters.WorkArea.Height);
        FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI");
        FontSize = 13;
        Background = Brushes.Transparent;
        UseLayoutRounding = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        layout = (FrameworkElement)XamlReader.Parse(Layout);
        Content = layout;
        var brand = Find<Image>("BrandLogo");
        brand.Source = LoadBrandLogo();
        brand.Visibility = brand.Source == null ? Visibility.Collapsed : Visibility.Visible;
        Find<Grid>("HeaderGrip").MouseLeftButtonDown += (s, e) => {
            if (Find<Button>("PanelClose").IsMouseOver) return;
            if (e.ButtonState == MouseButtonState.Pressed) DragMove();
        };
        Find<Button>("PanelClose").Click += (s, e) => Dismiss();
        Find<Button>("QuitPet").Click += (s, e) => pet.Close();
#if COMPANION_PREVIEW
        Find<Button>("QuitPet").Content = "退出预览";
#endif
        PreviewKeyDown += (s, e) => {
            if (e.Key != Key.Escape) return;
            e.Handled = true;
            if (Find<StackPanel>("WardrobePage").IsVisible) CloseWardrobe();
            else Dismiss();
        };

        var rolePanel = Find<UniformGrid>("Roles");
        roles = new RadioButton[pet.Art.Roles.Length];
        for (int i = 0; i < roles.Length; i++)
        {
            int index = i;
            var art = pet.Art.Roles[i];
            var tile = new StackPanel();
            var portrait = Portrait(art);
            tile.Children.Add(new Image { Source = portrait, Width = 43, Height = 38,
                Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Center });
            tile.Children.Add(new TextBlock { Text = art.Name, FontSize = 11,
                TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(2, 3, 2, 0) });
            var role = new RadioButton { GroupName = "Character", Height = 64, Padding = new Thickness(2),
                Margin = new Thickness(2), Content = tile, ToolTip = art.Name, Tag = portrait,
                Style = (Style)layout.FindResource("Choice") };
            AutomationProperties.SetName(role, art.Name);
            role.Checked += (s, e) => { if (!refreshing) pet.SelectRole(index); };
            roles[i] = role;
            rolePanel.Children.Add(role);
        }

        Find<Button>("OpenWardrobe").Click += (s, e) => OpenWardrobe();
        Find<Button>("WardrobeBack").Click += (s, e) => CloseWardrobe();
        preview = new TryOnView(pet.Art.Roles);
        Find<Border>("PreviewHost").Child = preview;
        Find<Button>("TryTyping").Click += (s, e) => preview.TryTyping();
        outfitChoices = new RadioButton[OutfitNames.Length];
        colorChoices = new[] { Find<RadioButton>("OriginalColor"), Find<RadioButton>("StrawberryColor"),
            Find<RadioButton>("MintColor"), Find<RadioButton>("TaroColor"), Find<RadioButton>("SkyColor") };
        for (int i = 0; i < outfitChoices.Length; i++)
        {
            var choice = (EggOutfit)i;
            var tile = new StackPanel { Width = 76 };
            outfitThumbs[i] = new Image { Height = 36, Stretch = Stretch.Uniform };
            RenderOptions.SetBitmapScalingMode(outfitThumbs[i], BitmapScalingMode.HighQuality);
            tile.Children.Add(outfitThumbs[i]);
            tile.Children.Add(new TextBlock { Text = OutfitNames[i], FontSize = 11, TextAlignment = TextAlignment.Center });
            var button = new RadioButton { GroupName = "Outfit", Content = tile, Margin = new Thickness(2),
                Padding = new Thickness(2), Style = (Style)layout.FindResource("Choice") };
            AutomationProperties.SetName(button, OutfitNames[i]);
            button.Checked += (s, e) => { previewOutfit = choice; if (preview.IsVisible) RefreshWardrobePreview(); };
            outfitChoices[i] = button;
            Find<UniformGrid>("Outfits").Children.Add(button);
        }
        for (int i = 0; i < colorChoices.Length; i++)
        {
            var choice = (EggColor)i;
            var swatch = new System.Windows.Shapes.Ellipse { Width = 11, Height = 11, Margin = new Thickness(0, 0, 3, 0),
                Fill = new SolidColorBrush(CharacterPalette.MacaronColor(choice) ?? CharacterPalette.FrogBase),
                Stroke = new SolidColorBrush(Color.FromArgb(42, 89, 72, 51)) };
            var label = new StackPanel { Orientation = Orientation.Horizontal };
            label.Children.Add(swatch);
            label.Children.Add(new TextBlock { Text = ColorNames[i], FontSize = 11 });
            colorChoices[i].Content = label;
            AutomationProperties.SetName(colorChoices[i], ColorNames[i]);
            colorChoices[i].Checked += (s, e) => { previewColor = choice; if (preview.IsVisible) RefreshWardrobePreview(); };
        }
        Find<Button>("WearOutfit").Click += (s, e) => pet.SetWardrobe(previewOutfit, previewColor);

        autoUpdates = AddSwitch(Find<StackPanel>("UpdateSwitch"), "自动检查更新",
            "启动约 1 分钟后及每 6 小时查询 GitHub。仅提醒，不自动安装。", pet.EnableReleaseChecks);
        Find<Button>("CheckNow").Click += (s, e) => pet.CheckRelease(true);
        Find<Button>("ReleasePage").Click += (s, e) =>
        {
            var next = pet.Updates.Available;
            string url = next == null ? ReleaseFeed.Page : next.Link;
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch (Exception) { Find<TextBlock>("UpdateStatus").Text = "无法打开浏览器。请访问 github.com/naidanwa/Naiwa-Naiwa/releases"; }
        };
        Find<TextBlock>("VersionLabel").Text = "当前版本 " + Naidan.Version;
        RefreshUpdate();

        scale = Find<Slider>("Scale");
        opacity = Find<Slider>("OpacitySlider");
        scale.ValueChanged += (s, e) => { if (!refreshing) pet.SetScale(e.NewValue); };
        opacity.ValueChanged += (s, e) => { if (!refreshing) pet.SetPetOpacity(e.NewValue); };
        Find<Button>("ResetScale").Click += (s, e) => pet.SetScale(PetWindow.StandardScale);
        Find<Button>("ResetOpacity").Click += (s, e) => pet.SetPetOpacity(100);

        keyboard = AddSwitch(Find<StackPanel>("AppearanceRows"), "显示键盘和鼠标", "收起时停用键鼠气泡和打击声，角色动作原声仍可播放。", pet.SetPeripherals);
        quickSound = AddSwitch(Find<StackPanel>("QuickAudio"), "桌宠音效", "控制角色原声和键鼠打击声，可在「互动」调音量。", pet.SetStrikeSound);
        var inputs = Find<StackPanel>("InputRows");
        pause = AddSwitch(inputs, "暂停同步", "暂时停止键鼠动画、气泡和桌宠音效。", pet.SetPaused);
        bubbles = AddSwitch(inputs, "显示键鼠气泡", "在角色旁短暂显示按键和中文鼠标气泡。", pet.SetBubbles);
        sound = AddSwitch(inputs, "桌宠音效", "角色动作和换班原声不受键鼠显示影响。", pet.SetStrikeSound);
        keyboardVolume = Find<Slider>("KeyboardVolume");
        mouseVolume = Find<Slider>("MouseVolume");
        keyboardVolume.ValueChanged += (s, e) => { if (!refreshing) pet.SetKeyboardVolume((int)e.NewValue); };
        mouseVolume.ValueChanged += (s, e) => { if (!refreshing) pet.SetMouseVolume((int)e.NewValue); };
        privacy = AddSwitch(Find<StackPanel>("PrivacyRows"), "隐私模式", "隐藏键名和真实落点，暂停气泡与音效。", pet.SetPrivacy);

        var pointer = Find<StackPanel>("PointerRows");
        liquidCursor = AddSwitch(inputs, "奶蛋液态指针", "退出桌宠后仍生效；卸载前请关闭开关，恢复原指针。开发预览不可用。", SetLiquidCursor);
        clickEffects = AddSwitch(inputs, "点击特效", "奶蛋指针按下变软，松开溅出奶滴。", pet.SetClickEffects);
        RefreshCursor();
        Activated += (s, e) => RefreshCursor();
        // Keep the window and its mutex alive until the system cursor transaction ends.
        pet.Closing += DeferQuitDuringCursorSwitch;
        Closed += (s, e) => pet.Closing -= DeferQuitDuringCursorSwitch;
        Closing += (s, e) => {
            if (cursorSwitching)
            {
                e.Cancel = true;
                Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(Dismiss));
            }
        };
        topmost = AddSwitch(pointer, "桌宠置顶", "让角色保持在普通窗口上方。", pet.SetAlwaysOnTop);
        pass = AddSwitch(pointer, "鼠标穿透", "点桌宠的位置时，操作下方窗口。", pet.SetPassthrough);
        autoHide = AddSwitch(pointer, "全屏时隐藏", "进入全屏后暂时隐藏并静音，退出后恢复。", pet.SetAutoHideFullscreen);
        dock = AddSwitch(pointer, "边缘停靠", "拖到任务栏或窗口上沿附近，松手停靠。", pet.SetDockEnabled);
        eco = Find<RadioButton>("Eco");
        smooth = Find<RadioButton>("Smooth");
        eco.Checked += (s, e) => { if (!refreshing) pet.SetFrameMode(false); };
        smooth.Checked += (s, e) => { if (!refreshing) pet.SetFrameMode(true); };
        screens = Find<ComboBox>("Displays");
        screens.DropDownOpened += (s, e) => RefreshDisplays(true);
        Find<Button>("MoveDisplay").Click += (s, e) => {
            var choice = screens.SelectedItem as DisplayChoice;
            if (choice != null) pet.MoveToDisplay(choice.Screen);
        };
        Find<Button>("ResetPosition").Click += (s, e) => pet.MoveToDisplay(Forms.Screen.PrimaryScreen);

        Find<RadioButton>("Focus" + pet.FocusTimer.Minutes).IsChecked = true;
        RefreshFocus();
        foreach (int duration in new[] { 15, 25, 45 })
        {
            int minutes = duration;
            Find<RadioButton>("Focus" + minutes).Checked += (s, e) =>
            {
                pet.FocusTimer.Select(minutes);
                RefreshFocus();
            };
        }
        Find<Button>("FocusToggle").Click += (s, e) => { pet.ToggleFocus(); RefreshFocus(); };
        Find<Button>("FocusEnd").Click += (s, e) => { pet.FocusTimer.End(); RefreshFocus(); };
        Find<StackPanel>("ProgressPage").IsVisibleChanged += (s, e) =>
        {
            if ((bool)e.NewValue) RefreshFocus();
        };

        var tabs = new[] { Find<RadioButton>("LookTab"), Find<RadioButton>("InputTab"),
            Find<RadioButton>("ProgressTab"), Find<RadioButton>("SystemTab") };
        var pages = new[] { Find<StackPanel>("Appearance"), Find<StackPanel>("Interaction"),
            Find<StackPanel>("ProgressPage"), Find<StackPanel>("SystemPage") };
        for (int i = 0; i < tabs.Length; i++)
        {
            int selected = i;
            tabs[i].Checked += (s, e) => {
                Find<StackPanel>("WardrobePage").Visibility = Visibility.Collapsed;
                for (int j = 0; j < pages.Length; j++)
                    pages[j].Visibility = j == selected ? Visibility.Visible : Visibility.Collapsed;
                if (selected == 2) RefreshProgress();
                if (selected == 1 || selected == 3) RefreshCursor();
                if (selected == 3) RefreshDisplays();
                Find<ScrollViewer>("PageScroll").ScrollToHome();
            };
        }
        RefreshState();
        // Instantiate the visible tab's templates after the pet's first frame, without showing a window.
        Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
        {
            if (!IsVisible) layout.Measure(new Size(Width, Height));
        }));
    }

#if COMPANION_PREVIEW
    internal void SelectCompanionPage()
    {
        Find<RadioButton>("ProgressTab").IsChecked = true;
    }
#endif

    internal void ShowUpdates()
    {
        Find<RadioButton>("SystemTab").IsChecked = true;
        Find<ScrollViewer>("PageScroll").ScrollToHome();
    }

    internal void RefreshUpdate()
    {
        var state = pet.Updates;
        var next = state.Available;
        bool prior = refreshing;
        refreshing = true;
        try { autoUpdates.IsChecked = state.Automatic; }
        finally { refreshing = prior; }
        autoUpdates.IsEnabled = state.Supported;
        Find<RadioButton>("SystemTab").Content = next == null ? "通用" : "通用 · 新";
        Find<Button>("CheckNow").IsEnabled = state.Supported && !state.Checking && !pet.PrivacyMode;
        Find<Button>("ReleasePage").Content = next == null ? "查看发布页" : "前往新版发布页";
        Find<TextBlock>("UpdateStatus").Text = (pet.PrivacyMode ? "隐私模式下暂停检查。" : state.Status)
            + (string.IsNullOrEmpty(state.SaveWarning) ? "" : " " + state.SaveWarning);
        var detail = Find<TextBlock>("UpdateDetails");
        detail.Visibility = next == null ? Visibility.Collapsed : Visibility.Visible;
        detail.Text = next == null ? "" : next.Tag + " · " + next.Notes +
            "\n在发布页下载 " + next.FileName + "，退出桌宠后手动安装。";
    }

    private void Dismiss()
    {
        Hide();
        if (Find<StackPanel>("WardrobePage").Visibility == Visibility.Visible) CloseWardrobe();
        Find<RadioButton>("LookTab").IsChecked = true;
        Find<ScrollViewer>("PageScroll").ScrollToHome();
    }

    // The fitting room has its own pose and clock. Test keys only animate this view.
    private sealed class TryOnView : FrameworkElement
    {
        private readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Background);
        private readonly System.Diagnostics.Stopwatch clock = new System.Diagnostics.Stopwatch();
        private readonly Motion pose = new Motion();
        private readonly CharacterArt[] roles;
        private Artwork Art;
        private int beat;
        private double typingAt = -10;

        internal TryOnView(CharacterArt[] roles)
        {
            this.roles = roles;
            ClipToBounds = true;
            timer.Interval = TimeSpan.FromMilliseconds(1000d / 30);
            timer.Tick += (s, e) => InvalidateVisual();
            IsVisibleChanged += (s, e) => {
                if (IsVisible) { clock.Start(); timer.Start(); }
                else { timer.Stop(); clock.Reset(); pose.ChangeRole(0); typingAt = -10; Art = null; }
            };
        }

        internal void Select(EggOutfit outfit, EggColor color)
        {
            if (Art == null) Art = new Artwork(roles) { RoleIndex = Array.FindIndex(roles, r => r.Id == "standard") };
            Art.Outfit = outfit;
            Art.ShellColor = color;
            InvalidateVisual();
        }

        internal void TryTyping()
        {
            typingAt = clock.Elapsed.TotalSeconds;
            beat = 0;
        }

        protected override void OnRender(DrawingContext dc)
        {
            if (Art == null || ActualWidth <= 0 || ActualHeight <= 0) return;
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
            double time = clock.Elapsed.TotalSeconds;
            double elapsed = time - typingAt;
            Art.ShowPeripherals = elapsed < 2.15;
            if (Art.ShowPeripherals && beat < 8 && elapsed >= beat * .21)
                pose.Key(time, beat++ % 2 == 0 ? DeskKeys.HomeLeft : DeskKeys.HomeRight);
            double scale = Math.Min(ActualWidth / 245, ActualHeight / (Art.ShowPeripherals ? 255 : 225));
            double x = ActualWidth * .5 - Naidan.BodyCenter * scale, y = 22 * scale;
            var pointer = Mouse.GetPosition(this);
            var point = new Point((pointer.X - x) / scale, (pointer.Y - y) / scale);
            var gaze = IsMouseOver ? new Vector((point.X - Naidan.BodyCenter) / 110, (point.Y - Art.EyeLevel) / 110) : new Vector();
            gaze /= Math.Max(1, gaze.Length);
            System.Windows.Media.Media3D.Point3D contact;
            bool petting = IsMouseOver && (Art.ClothingHit(point, true) ||
                (Art.BodyContact(point, out contact) && contact.Y >= 0));
            pose.SetPettingContact(time, petting, gaze.X < 0 ? -1 : 1);
            pose.Update(time, gaze.X, gaze.Y, 1, gaze, false, Art.ShowPeripherals);
            dc.PushTransform(new MatrixTransform(scale, 0, 0, scale, x, y));
            Art.Paint(dc, pose, time);
            dc.Pop();
        }
    }

    // Generated by --preview. Only the large, interactive try-on needs a live 3D scene.
    internal static void RenderWardrobeSheet(Artwork art, string directory)
    {
        var pixels = new byte[SheetWidth * SheetHeight * 4];
        art.RoleIndex = Array.FindIndex(art.Roles, r => r.Id == "standard");
        art.ShowPeripherals = false;
        for (int row = 0; row < ColorNames.Length; row++)
        for (int col = 0; col < OutfitNames.Length; col++)
        {
            art.ShellColor = (EggColor)row;
            art.Outfit = (EggOutfit)col;
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                dc.PushTransform(new TranslateTransform(Naidan.SceneSize * .5 - Naidan.BodyCenter, 26));
                art.Paint(dc, new Motion(), 0);
                dc.Pop();
            }
            var tile = new RenderTargetBitmap(ThumbSize, ThumbSize, 48, 48, PixelFormats.Pbgra32);
            tile.Render(visual);
            tile.CopyPixels(pixels, SheetWidth * 4, (row * SheetWidth + col) * ThumbSize * 4);
        }
        // Keep WPF's premultiplied pixels intact, including the translucent edges.
        using (var file = File.Create(Path.Combine(directory, WardrobeSheet)))
        using (var zip = new GZipStream(file, CompressionMode.Compress))
            zip.Write(pixels, 0, pixels.Length);
    }

    private static BitmapSource LoadWardrobeSheet()
    {
        using (var file = File.OpenRead(Path.Combine(Naidan.Home, "素材", WardrobeSheet)))
        using (var zip = new GZipStream(file, CompressionMode.Decompress))
        using (var reader = new BinaryReader(zip))
            return BitmapSource.Create(SheetWidth, SheetHeight, 96, 96, PixelFormats.Pbgra32,
                null, reader.ReadBytes(SheetWidth * SheetHeight * 4), SheetWidth * 4);
    }

    private void OpenWardrobe()
    {
        previewOutfit = pet.Art.Outfit;
        previewColor = pet.Art.ShellColor;
        var selected = outfitChoices[(int)previewOutfit];
        selected.IsChecked = true;
        colorChoices[(int)previewColor].IsChecked = true;
        RefreshWardrobePreview();
        Find<StackPanel>("Appearance").Visibility = Visibility.Collapsed;
        Find<StackPanel>("WardrobePage").Visibility = Visibility.Visible;
        Find<ScrollViewer>("PageScroll").ScrollToHome();
        selected.Focus();
    }

    private void CloseWardrobe()
    {
        Find<StackPanel>("WardrobePage").Visibility = Visibility.Collapsed;
        Find<StackPanel>("Appearance").Visibility = Visibility.Visible;
        Find<ScrollViewer>("PageScroll").ScrollToHome();
        Find<Button>("OpenWardrobe").Focus();
    }

    private static string LookName(EggOutfit outfit, EggColor color)
    {
        return ColorNames[(int)color] + " · " + OutfitNames[(int)outfit];
    }

    private void RefreshWardrobePreview()
    {
        if (thumbColor != previewColor)
        {
            if (outfitPreviews == null) outfitPreviews = LoadWardrobeSheet();
            for (int i = 0; i < outfitThumbs.Length; i++)
                outfitThumbs[i].Source = new CroppedBitmap(outfitPreviews,
                    new Int32Rect(i * ThumbSize, (int)previewColor * ThumbSize, ThumbSize, ThumbSize));
            thumbColor = previewColor;
        }
        preview.Select(previewOutfit, previewColor);
        Find<TextBlock>("PreviewTitle").Text = OutfitNames[(int)previewOutfit];
        AutomationProperties.SetName(preview, LookName(previewOutfit, previewColor) + "试穿预览");
        var apply = Find<Button>("WearOutfit");
        apply.IsEnabled = previewOutfit != pet.Art.Outfit || previewColor != pet.Art.ShellColor;
        apply.Content = apply.IsEnabled ? "应用搭配" : "已应用";
    }

    internal void RefreshFocus()
    {
        var timer = pet.FocusTimer;
        bool active = timer.Running || timer.Paused;
        int left = timer.RemainingSeconds;
        Find<TextBlock>("FocusCountdown").Text = string.Format("{0:00}:{1:00}", left / 60, left % 60);
        Find<System.Windows.Shapes.Rectangle>("FocusFill").Width = 260 * timer.Fraction;
        Find<UniformGrid>("FocusLengths").IsEnabled = !active;
        Find<UniformGrid>("FocusLengths").Opacity = active ? .65 : 1;
        Find<Button>("FocusEnd").Visibility = active ? Visibility.Visible : Visibility.Collapsed;
        Find<Button>("FocusToggle").Content = timer.Running ? "暂停" : timer.Paused ? "继续" :
            timer.Completed ? "再来一轮" : "开始专注";
        Find<TextBlock>("FocusHint").Text = timer.Running ? "关掉面板也会计时，键鼠气泡和敲击声已暂停。" :
            timer.Paused ? "已暂停，准备好再继续。" :
            timer.Completed ? "完成 " + timer.Minutes + " 分钟啦，起来伸个懒腰吧。" :
            "专注时收起键鼠气泡和敲击声，到点静音提醒。";
        var total = Find<TextBlock>("FocusSummary");
        total.Visibility = timer.CompletedRounds == 0 ? Visibility.Collapsed : Visibility.Visible;
        total.Text = "本次启动已完成 " + timer.CompletedRounds + " 轮 · " + timer.CompletedMinutes + " 分钟";
    }

    internal void RefreshCompanion()
    {
        if (Find<StackPanel>("ProgressPage").IsVisible) RefreshProgress();
    }

    private void RefreshProgress()
    {
        var progress = pet.Progress;
        int minutes = progress.TodayMinutes;
        Find<TextBlock>("TodayTime").Text = minutes < 60 ? minutes + " 分钟" :
            string.Format("{0} 小时 {1} 分钟", minutes / 60, minutes % 60);
        Find<TextBlock>("Days").Text = progress.Days.ToString("N0");
        Find<TextBlock>("Keys").Text = progress.Keys.ToString("N0");
        Find<TextBlock>("Pats").Text = progress.Pats.ToString("N0");
        RefreshJournal();
    }

    private long journalPats = -1;
    private int journalDays = -1;
    private readonly Image[] journalArt = new Image[JournalMilestone.All.Length];
    private readonly TextBlock[] journalCaption = new TextBlock[JournalMilestone.All.Length];

    private void RefreshJournal()
    {
        var progress = pet.Progress;
        if (journalDays == progress.Days && journalPats == progress.Pats && journalArt[0] != null) return;
        journalDays = progress.Days;
        journalPats = progress.Pats;
        int unlocked = 0;
        var grid = Find<UniformGrid>("JournalStickers");
        for (int i = 0; i < JournalMilestone.All.Length; i++)
        {
            var stamp = JournalMilestone.All[i];
            if (journalArt[i] == null)
            {
                journalArt[i] = new Image { Source = (ImageSource)grid.FindResource(stamp.Art),
                    Width = 32, Height = 32, Margin = new Thickness(0, 0, 4, 0) };
                journalCaption[i] = new TextBlock { FontSize = 10.5, Foreground = (Brush)layout.FindResource("Muted") };
                var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                words.Children.Add(new TextBlock { Text = stamp.Title, FontSize = 12, FontWeight = FontWeights.SemiBold });
                words.Children.Add(journalCaption[i]);
                var pair = new StackPanel { Orientation = Orientation.Horizontal, Width = 88 };
                pair.Children.Add(journalArt[i]);
                pair.Children.Add(words);
                grid.Children.Add(new Viewbox { StretchDirection = StretchDirection.DownOnly, Child = pair,
                    Margin = new Thickness(1, 3, 1, 3), Height = 34 });
            }
            bool earned = stamp.Earned(journalDays, journalPats);
            if (earned) unlocked++;
            journalArt[i].Opacity = earned ? 1 : .31;
            journalCaption[i].Text = stamp.Caption(journalDays, journalPats);
            string detail = stamp.Title + (earned ? " · 已收集，" : " · 未解锁，累计")
                + (stamp.ByDays ? "陪伴 " : "抚摸 ") + stamp.Goal + (stamp.ByDays ? " 天" : " 次");
            grid.Children[i].SetValue(ToolTipService.ToolTipProperty, detail);
            AutomationProperties.SetName(journalArt[i], detail);
        }
        Find<TextBlock>("JournalCount").Text = "已收集 " + unlocked + "/" + JournalMilestone.All.Length;
    }

    private sealed class DisplayChoice
    {
        internal Forms.Screen Screen;
        internal string Title;
        public override string ToString() { return Title; }
    }

    internal void RefreshDisplays(bool keepSelection = false)
    {
        var all = Forms.Screen.AllScreens;
        var selected = screens.SelectedItem as DisplayChoice;
        string id = keepSelection && selected != null ? selected.Screen.DeviceName : pet.CurrentDisplay.DeviceName;
        int index = 0;
        screens.Items.Clear();
        for (int i = 0; i < all.Length; i++)
        {
            var screen = all[i];
            if (screen.DeviceName == id) index = i;
            screens.Items.Add(new DisplayChoice { Screen = screen, Title = string.Format(
                "显示器 {0}{1} · {2}×{3}", i + 1, screen.Primary ? "（主屏）" : "", screen.Bounds.Width, screen.Bounds.Height) });
        }
        if (all.Length > 0) screens.SelectedIndex = index;
        Find<TextBlock>("DisplayCount").Text = string.Format("已连接 {0} 块屏幕", all.Length);
        Find<Button>("MoveDisplay").IsEnabled = all.Length > 0;
    }

    // The shipped wordmark and the optional open-source placeholder are different art.
    // Only overlay the known wordmark. Keep third-party/custom logos entirely intact.
    private static bool IsStockPanelWordmark()
    {
        var path = Path.Combine(Naidan.Home, "素材", "panel-brand.png");
        try
        {
            var file = new FileInfo(path);
            if (!file.Exists || file.Length != 219746) return false;
            using (var stream = file.OpenRead())
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return Convert.ToBase64String(sha.ComputeHash(stream))
                    == "W02NJdHsqzABqbMg3HOU2HRXP/oIvX2fbR2q6usw7dM=";
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
        catch (System.Security.Cryptography.CryptographicException) { return false; }
    }

    // Native WPF outline for the last glyph (哇), in the artist's 2048 x 682 design grid.
    // The original egg, first two glyphs and English lettering are drawn unchanged.
    private const string FooterWaOutline =
        "M 1458.5,266 Q 1458.5,259 1466,259 L 1513.5,259 Q 1520.5,259 1520.5,266 "
        + "L 1520.5,342 Q 1520.5,348.5 1513.5,348.5 L 1465.5,348.5 Q 1458.5,348.5 1458.5,342 Z "
        + "M 1593.5,222.5 L 1593.5,310.5 M 1555.5,257.5 L 1635.5,257.5 M 1543.5,310.5 L 1653.5,310.5 "
        + "M 1593.5,335 L 1593.5,420 M 1550.5,362 L 1640.5,362 M 1539.5,420 L 1653.5,420";

    private static ImageSource DrawFooterWordmark(CroppedBitmap art, int width, int height, int left, int top)
    {
        if (!IsStockPanelWordmark()) return art;
        double sx = width / 2048.0, sy = height / 682.0;
        var viewport = new Rect(0, 0, art.PixelWidth, art.PixelHeight);
        // Mask only the old third Chinese glyph, never the first line's two other glyphs
        // or the separate NAIDANWA line. This composition changes no asset on disk.
        var oldGlyph = new Rect(1424 * sx - left, 198 * sy - top, 254 * sx, 248 * sy);
        var keep = new CombinedGeometry(GeometryCombineMode.Exclude,
            new RectangleGeometry(viewport), new RectangleGeometry(oldGlyph));
        var ink = new Pen(new SolidColorBrush(Color.FromRgb(160, 133, 91)), 17.5);
        ink.StartLineCap = ink.EndLineCap = PenLineCap.Round;
        ink.LineJoin = PenLineJoin.Round;
        var group = new DrawingGroup();
        using (var dc = group.Open())
        {
            dc.DrawRectangle(Brushes.Transparent, null, viewport);
            dc.PushClip(keep);
            dc.DrawImage(art, viewport);
            dc.Pop();
            dc.PushTransform(new MatrixTransform(sx, 0, 0, sy, -left, -top));
            dc.DrawGeometry(null, ink, Geometry.Parse(FooterWaOutline));
            dc.Pop();
        }
        var image = new DrawingImage(group);
        image.Freeze();
        return image;
    }

    private static ImageSource LoadBrandLogo()
    {
        BitmapSource original;
        try { original = Artwork.Load("panel-brand.png", 350); }
        catch (System.IO.IOException) { return null; }
        catch (NotSupportedException) { return null; }

        // Trim only empty alpha margins in the displayed view; the supplied PNG stays untouched.
        int width = original.PixelWidth, height = original.PixelHeight;
        int stride = width * 4, left = width, top = height, right = -1, bottom = -1;
        var bytes = new byte[stride * height];
        new FormatConvertedBitmap(original, PixelFormats.Bgra32, null, 0).CopyPixels(bytes, stride, 0);
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                if (bytes[y * stride + x * 4 + 3] > 3)
                {
                    left = Math.Min(left, x); right = Math.Max(right, x);
                    top = Math.Min(top, y); bottom = Math.Max(bottom, y);
                }
        if (right < left || bottom < top) return null;
        // Use original alpha as a mask for the panel's warm cocoa tone. The PNG stays unchanged.
        for (int p = 0; p < bytes.Length; p += 4)
        {
            bytes[p] = 91;
            bytes[p + 1] = 133;
            bytes[p + 2] = 160;
        }
        var ink = BitmapSource.Create(width, height, original.DpiX, original.DpiY, PixelFormats.Bgra32, null, bytes, stride);
        var trimmed = new CroppedBitmap(ink, new Int32Rect(left, top, right - left + 1, bottom - top + 1));
        trimmed.Freeze();
        return DrawFooterWordmark(trimmed, width, height, left, top);
    }

    private static BitmapSource Portrait(CharacterArt art)
    {
        var body = art.Body;
        double eyeY = (art.Eyes[0].Y + art.Eyes[1].Y) * .5 * body.PixelHeight;
        double eyeX = (art.Eyes[0].X + art.Eyes[1].X) * .5 * body.PixelWidth;
        double eyeDistance = Math.Abs(art.Eyes[0].X - art.Eyes[1].X) * body.PixelWidth;
        int size = Math.Max(1, Math.Min(Math.Min(body.PixelWidth, body.PixelHeight), (int)(eyeDistance * 3.35)));
        int x = (int)Naidan.Limit(eyeX - size * .5, 0, body.PixelWidth - size);
        int y = (int)Naidan.Limit(eyeY - size * .39, 0, body.PixelHeight - size);
        var crop = new CroppedBitmap(body, new Int32Rect(x, y, size, size));
        crop.Freeze();
        return crop;
    }

    private T Find<T>(string name) where T : FrameworkElement { return (T)layout.FindName(name); }

    private CheckBox AddSwitch(StackPanel list, string name, string description, Action<bool> apply)
    {
        if (list.Children.Count != 0)
            list.Children.Add(new Border { Height = 1, Background = (Brush)layout.FindResource("Line") });
        var row = new Grid { Margin = new Thickness(0, 4, 0, 4), MinHeight = 30 };
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var labels = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
        labels.Children.Add(new TextBlock { Text = name, FontSize = 13, FontWeight = FontWeights.SemiBold });
        labels.Children.Add(new TextBlock { Text = description, FontSize = 11,
            Foreground = (Brush)layout.FindResource("Muted"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });
        row.Children.Add(labels);
        var toggle = new CheckBox { Style = (Style)layout.FindResource("Switch"), VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(toggle, name);
        AutomationProperties.SetHelpText(toggle, description);
        RoutedEventHandler changed = (s, e) => { if (!refreshing) apply(toggle.IsChecked == true); };
        toggle.Checked += changed;
        toggle.Unchecked += changed;
        Grid.SetColumn(toggle, 1);
        row.Children.Add(toggle);
        list.Children.Add(row);
        return toggle;
    }

    private void DeferQuitDuringCursorSwitch(object sender, System.ComponentModel.CancelEventArgs e)
    {
        if (!cursorSwitching) return;
        e.Cancel = true;
        quitAfterCursorSwitch = true;
    }

    private void RefreshCursor()
    {
        // Do not read partially updated registry state while the worker is changing it.
        if (cursorSwitching) return;
        bool wasRefreshing = refreshing;
        refreshing = true;
        try
        {
            liquidCursor.IsChecked = NaidanCursor.Enabled;
            liquidCursor.IsEnabled = NaidanCursor.CanToggle;
            clickEffects.IsEnabled = NaidanCursor.CanChangeSystem;
        }
        finally { refreshing = wasRefreshing; }
    }

    private void ReportCursorError(Exception error)
    {
        MessageBox.Show(this, error.Message, "无法切换奶蛋指针", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    internal bool CursorSwitching { get { return cursorSwitching; } }

    private async void SetLiquidCursor(bool enabled)
    {
        if (cursorSwitching || !NaidanCursor.CanToggle) return;
        pet.CancelClicks();
        cursorSwitching = true;
        liquidCursor.IsEnabled = false;
        Exception error = null;
        bool applied = false;
        try
        {
            // Extracting 24MB of ANI files and reloading the Windows cursor scheme must
            // not run on the animation/keyboard/mouse dispatcher.
            await Task.Run(() => NaidanCursor.SetEnabled(enabled));
            applied = true;
        }
        catch (Exception ex) { error = ex; }
        finally
        {
            cursorSwitching = false;
            liquidCursor.IsEnabled = NaidanCursor.CanToggle;
            try { RefreshCursor(); }
            catch (Exception ex)
            {
                if (error == null) error = ex;
                bool wasRefreshing = refreshing;
                refreshing = true;
                try { liquidCursor.IsChecked = applied ? enabled : !enabled; }
                finally { refreshing = wasRefreshing; }
            }
        }

        if (error != null) ReportCursorError(error);
        if (quitAfterCursorSwitch)
        {
            quitAfterCursorSwitch = false;
            pet.Close();
        }
    }

    internal void RefreshState()
    {
        refreshing = true;
        try
        {
            int index = pet.SelectedRoleIndex;
            roles[index].IsChecked = true;
            bool egg = pet.Art.Roles[index].Id == "standard";
            Find<Grid>("WardrobeEntry").Visibility = egg ? Visibility.Visible : Visibility.Collapsed;
            Find<TextBlock>("CurrentOutfit").Text = LookName(pet.Art.Outfit, pet.Art.ShellColor);
            if (Find<StackPanel>("WardrobePage").Visibility == Visibility.Visible)
            {
                if (!egg) CloseWardrobe();
                else RefreshWardrobePreview();
            }
            Find<Image>("Badge").Source = (BitmapSource)roles[index].Tag;
            Find<TextBlock>("RoleTitle").Text = pet.Art.Roles[index].Name;
            scale.Value = pet.ScalePercent;
            opacity.Value = pet.PetOpacity * 100;
            Find<TextBlock>("ScaleReadout").Text = string.Format("{0:0.#}%", scale.Value);
            Find<TextBlock>("OpacityReadout").Text = string.Format("{0:0}%", opacity.Value);
            keyboard.IsChecked = pet.ShowPeripherals;
            bubbles.IsChecked = pet.ShowPeripherals && pet.ShowBubbles;
            sound.IsChecked = quickSound.IsChecked = pet.StrikeSound;
            keyboardVolume.Value = pet.KeyboardVolume;
            mouseVolume.Value = pet.MouseVolume;
            autoHide.IsChecked = pet.AutoHideFullscreen;
            dock.IsChecked = pet.DockEnabled;
            clickEffects.IsChecked = pet.ClickEffectsEnabled;
            bubbles.IsEnabled = pet.ShowPeripherals && !pet.PrivacyMode;
            sound.IsEnabled = quickSound.IsEnabled = mouseVolume.IsEnabled = !pet.PrivacyMode;
            keyboardVolume.IsEnabled = pet.ShowPeripherals && !pet.PrivacyMode;
            pause.IsChecked = pet.Paused;
            pass.IsChecked = pet.Passthrough;
            topmost.IsChecked = pet.Topmost;
            privacy.IsChecked = pet.PrivacyMode;
            RefreshUpdate();
            eco.IsChecked = !pet.SmoothFrames;
            smooth.IsChecked = pet.SmoothFrames;
            Find<TextBlock>("Status").Text = pet.PrivacyMode ? "隐私模式开启" : pet.Paused ? "同步已暂停" : "设置自动保存 · 仅本机";
        }
        finally { refreshing = false; }
    }

    private const string Layout = @"
<Border xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
 xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' Background='#FFF4D4' BorderBrush='#DEC779'
 BorderThickness='1' CornerRadius='21' TextElement.Foreground='#463619'>
<Border.Resources>
 <SolidColorBrush x:Key='Line' Color='#EADBB1'/>
 <SolidColorBrush x:Key='Muted' Color='#715D3A'/>
 <SolidColorBrush x:Key='Accent' Color='#78601B'/>
 <SolidColorBrush x:Key='Gold' Color='#EFD359'/>
 <Style x:Key='Card' TargetType='Border'>
  <Setter Property='Background' Value='#FFFCED'/><Setter Property='BorderBrush' Value='{StaticResource Line}'/>
  <Setter Property='BorderThickness' Value='1'/><Setter Property='CornerRadius' Value='14'/>
  <Setter Property='Padding' Value='10,7'/><Setter Property='Margin' Value='0,0,0,7'/>
 </Style>
 <Style x:Key='Section' TargetType='TextBlock'>
  <Setter Property='Foreground' Value='{StaticResource Muted}'/><Setter Property='FontWeight' Value='SemiBold'/>
  <Setter Property='FontSize' Value='11'/><Setter Property='Margin' Value='0,1,0,5'/>
 </Style>
 <Style x:Key='Help' TargetType='TextBlock'>
  <Setter Property='Foreground' Value='{StaticResource Muted}'/><Setter Property='FontSize' Value='11'/>
  <Setter Property='TextWrapping' Value='Wrap'/><Setter Property='Margin' Value='0,3,0,0'/>
 </Style>
 <Style x:Key='Choice' TargetType='RadioButton'>
  <Setter Property='Cursor' Value='Hand'/><Setter Property='Foreground' Value='#513D1C'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='RadioButton'>
   <Border x:Name='Fill' Background='#FFF6DC' BorderBrush='#EDDFB6' BorderThickness='1' CornerRadius='12'
    Padding='{TemplateBinding Padding}'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>
   <ControlTemplate.Triggers>
    <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Fill' Property='Background' Value='#FFF0B9'/></Trigger>
    <Trigger Property='IsChecked' Value='True'><Setter TargetName='Fill' Property='Background' Value='{StaticResource Gold}'/>
     <Setter TargetName='Fill' Property='BorderBrush' Value='{StaticResource Accent}'/>
     <Setter Property='Foreground' Value='#48350F'/><Setter Property='FontWeight' Value='Bold'/></Trigger>
    <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Fill' Property='BorderBrush' Value='#976B1D'/>
     <Setter TargetName='Fill' Property='BorderThickness' Value='2'/></Trigger>
   </ControlTemplate.Triggers>
  </ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style x:Key='QuietButton' TargetType='Button'>
  <Setter Property='Foreground' Value='#533E1C'/><Setter Property='Background' Value='#FFF4D6'/>
  <Setter Property='BorderBrush' Value='#E4CE93'/><Setter Property='Cursor' Value='Hand'/>
  <Setter Property='Padding' Value='9,4'/><Setter Property='FontSize' Value='12'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>
   <Border x:Name='Fill' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}'
    BorderThickness='1' CornerRadius='10' Padding='{TemplateBinding Padding}'>
    <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
   </Border>
   <ControlTemplate.Triggers>
    <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Fill' Property='Background' Value='#E4CE93'/></Trigger>
    <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Fill' Property='BorderBrush' Value='{StaticResource Accent}'/></Trigger>
    <Trigger Property='IsEnabled' Value='False'><Setter TargetName='Fill' Property='Opacity' Value='.45'/></Trigger>
   </ControlTemplate.Triggers>
  </ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style x:Key='Switch' TargetType='CheckBox'>
  <Setter Property='Cursor' Value='Hand'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='CheckBox'>
   <Border x:Name='Track' Width='40' Height='23' CornerRadius='11.5' Background='#D8CBAE' BorderThickness='1' BorderBrush='Transparent'>
    <Border x:Name='Knob' Width='16' Height='16' CornerRadius='12' Background='#FFFCF0' HorizontalAlignment='Left' Margin='3,0'/>
   </Border>
   <ControlTemplate.Triggers>
    <Trigger Property='IsChecked' Value='True'><Setter TargetName='Track' Property='Background' Value='{StaticResource Gold}'/>
     <Setter TargetName='Knob' Property='HorizontalAlignment' Value='Right'/><Setter TargetName='Knob' Property='Background' Value='#FFFDF0'/></Trigger>
    <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Track' Property='BorderBrush' Value='#9A7322'/></Trigger>
    <Trigger Property='IsEnabled' Value='False'><Setter TargetName='Track' Property='Opacity' Value='.35'/></Trigger>
   </ControlTemplate.Triggers>
  </ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style x:Key='Rail' TargetType='RepeatButton'>
  <Setter Property='Focusable' Value='False'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='RepeatButton'>
   <Border Background='Transparent'><Border Height='5' CornerRadius='2' VerticalAlignment='Center' Background='{TemplateBinding Background}'/></Border>
  </ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style x:Key='Range' TargetType='Slider'>
  <Setter Property='Height' Value='22'/><Setter Property='IsMoveToPointEnabled' Value='True'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Slider'>
   <Grid><Track x:Name='PART_Track' Orientation='Horizontal'>
    <Track.DecreaseRepeatButton><RepeatButton Command='Slider.DecreaseLarge' Background='{StaticResource Gold}' Style='{StaticResource Rail}'/></Track.DecreaseRepeatButton>
    <Track.IncreaseRepeatButton><RepeatButton Command='Slider.IncreaseLarge' Background='#E4D8B4' Style='{StaticResource Rail}'/></Track.IncreaseRepeatButton>
    <Track.Thumb><Thumb Width='17' Height='17'><Thumb.Template><ControlTemplate TargetType='Thumb'>
     <Border CornerRadius='9' Background='{StaticResource Gold}' BorderBrush='#FFFAE5' BorderThickness='2'/>
    </ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
   </Track></Grid>
  </ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style x:Key='DisplayBox' TargetType='ComboBox'>
  <Setter Property='Foreground' Value='#533E1C'/><Setter Property='Background' Value='#FFF6DC'/>
  <Setter Property='BorderBrush' Value='#E4CE93'/><Setter Property='Cursor' Value='Hand'/>
  <Setter Property='ItemContainerStyle'><Setter.Value><Style TargetType='ComboBoxItem'>
   <Setter Property='Foreground' Value='#533E1C'/><Setter Property='Background' Value='Transparent'/>
   <Setter Property='Padding' Value='10,8'/>
   <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ComboBoxItem'>
    <Border x:Name='ItemFill' Background='{TemplateBinding Background}' Padding='{TemplateBinding Padding}' CornerRadius='5'>
     <ContentPresenter/></Border>
    <ControlTemplate.Triggers>
     <Trigger Property='IsHighlighted' Value='True'><Setter TargetName='ItemFill' Property='Background' Value='#FFF0BA'/></Trigger>
     <Trigger Property='IsSelected' Value='True'><Setter Property='Foreground' Value='{StaticResource Accent}'/></Trigger>
    </ControlTemplate.Triggers>
   </ControlTemplate></Setter.Value></Setter>
  </Style></Setter.Value></Setter>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ComboBox'>
   <Grid>
    <ToggleButton IsChecked='{Binding IsDropDownOpen, RelativeSource={RelativeSource TemplatedParent}, Mode=TwoWay}'
     Focusable='False' ClickMode='Press' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}'>
     <ToggleButton.Template><ControlTemplate TargetType='ToggleButton'>
      <Border x:Name='Frame' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}'
       BorderThickness='1' CornerRadius='10'>
       <Path Data='M 0,0 L 4,4 8,0' Stroke='#78601B' StrokeThickness='1.5'
        HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,11,0'/>
      </Border>
      <ControlTemplate.Triggers>
       <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Frame' Property='Background' Value='#FFF0B9'/></Trigger>
      </ControlTemplate.Triggers>
     </ControlTemplate></ToggleButton.Template>
    </ToggleButton>
    <ContentPresenter Content='{TemplateBinding SelectionBoxItem}' ContentTemplate='{TemplateBinding SelectionBoxItemTemplate}'
     IsHitTestVisible='False' VerticalAlignment='Center' Margin='10,0,30,0'/>
    <Popup x:Name='PART_Popup' Placement='Bottom' AllowsTransparency='True'
     IsOpen='{TemplateBinding IsDropDownOpen}' Focusable='False'>
     <Border MinWidth='{Binding ActualWidth, RelativeSource={RelativeSource TemplatedParent}}'
      Background='#FFFAE9' BorderBrush='#E4CE93' BorderThickness='1' CornerRadius='10' Padding='3' Margin='0,3,0,0'>
      <ScrollViewer MaxHeight='200' VerticalScrollBarVisibility='Auto'><ItemsPresenter/></ScrollViewer>
     </Border>
    </Popup>
   </Grid>
  </ControlTemplate></Setter.Value></Setter>
 </Style>
</Border.Resources>
<Grid>
<Grid.RowDefinitions><RowDefinition Height='52'/><RowDefinition Height='44'/><RowDefinition/><RowDefinition Height='42'/></Grid.RowDefinitions>

<Grid Name='HeaderGrip' Background='Transparent' Margin='12,3,12,0'>
 <Grid.ColumnDefinitions><ColumnDefinition Width='40'/><ColumnDefinition/><ColumnDefinition Width='Auto'/></Grid.ColumnDefinitions>
 <Border Width='34' Height='34' HorizontalAlignment='Left' CornerRadius='12' Background='#F9E18A' BorderBrush='#EBD078' BorderThickness='1'>
  <Image Name='Badge' Width='26' Height='26' Stretch='Uniform'/>
 </Border>
 <StackPanel Grid.Column='1' VerticalAlignment='Center'>
  <TextBlock Text='{Binding Title, RelativeSource={RelativeSource AncestorType=Window}}' Foreground='{StaticResource Accent}' FontWeight='Bold' FontSize='15'/>
  <TextBlock Name='RoleTitle' Foreground='{StaticResource Muted}' FontSize='11' Margin='0,2,0,0'/>
 </StackPanel>
 <Button Name='PanelClose' Grid.Column='2' Style='{StaticResource QuietButton}' Content='×' FontSize='17' Padding='9,1'
  VerticalAlignment='Center' AutomationProperties.Name='关闭控制面板'/>
</Grid>

<Border Grid.Row='1' Style='{StaticResource Card}' Padding='3' Margin='11,2,11,7' CornerRadius='10'>
 <UniformGrid Rows='1' Columns='4'>
  <RadioButton Name='LookTab' GroupName='Category' Style='{StaticResource Choice}' Content='外观' Margin='1' IsChecked='True'/>
  <RadioButton Name='InputTab' GroupName='Category' Style='{StaticResource Choice}' Content='互动' Margin='1'/>
  <RadioButton Name='ProgressTab' GroupName='Category' Style='{StaticResource Choice}' Content='陪伴' Margin='1'/>
  <RadioButton Name='SystemTab' GroupName='Category' Style='{StaticResource Choice}' Content='通用' Margin='1'/>
 </UniformGrid>
</Border>

<ScrollViewer Name='PageScroll' Grid.Row='2' VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled' PanningMode='VerticalOnly'>
 <StackPanel Margin='11,1,11,0'>
  <StackPanel Name='Appearance'>
   <Border Style='{StaticResource Card}'>
    <StackPanel><TextBlock Style='{StaticResource Section}' Text='角色外观'/>
     <UniformGrid Name='Roles' Columns='3'/>
     <Grid Name='WardrobeEntry' Margin='2,4,2,0' Visibility='Collapsed'>
      <Grid.ColumnDefinitions><ColumnDefinition/><ColumnDefinition Width='Auto'/></Grid.ColumnDefinitions>
      <TextBlock Name='CurrentOutfit' Foreground='{StaticResource Muted}' FontSize='12' VerticalAlignment='Center'/>
      <Button Name='OpenWardrobe' Grid.Column='1' Style='{StaticResource QuietButton}' Content='奶蛋衣柜'/>
     </Grid>
    </StackPanel>
   </Border>
   <Border Style='{StaticResource Card}'>
    <StackPanel>
     <DockPanel><Button Name='ResetScale' DockPanel.Dock='Right' Style='{StaticResource QuietButton}' Content='还原 50%' Padding='8,2' ToolTip='恢复原来的标准大小'/>
      <TextBlock Name='ScaleReadout' DockPanel.Dock='Right' Foreground='{StaticResource Accent}' FontWeight='Bold' Margin='6,0,7,0' VerticalAlignment='Center'/>
      <TextBlock Text='尺寸缩放' FontWeight='SemiBold' VerticalAlignment='Center'/></DockPanel>
     <Slider Name='Scale' Style='{StaticResource Range}' Minimum='20' Maximum='150' SmallChange='0.1' LargeChange='5'
      IsSnapToTickEnabled='False' AutomationProperties.Name='无级尺寸缩放' ToolTip='20% – 150%'/>
     <Border Height='1' Background='{StaticResource Line}' Margin='0,1,0,4'/>
     <DockPanel><Button Name='ResetOpacity' DockPanel.Dock='Right' Style='{StaticResource QuietButton}' Content='还原' Padding='8,2'/>
      <TextBlock Name='OpacityReadout' DockPanel.Dock='Right' Foreground='{StaticResource Accent}' FontWeight='Bold' Margin='6,0,7,0' VerticalAlignment='Center'/>
      <TextBlock Text='不透明度' FontWeight='SemiBold' VerticalAlignment='Center'/></DockPanel>
     <Slider Name='OpacitySlider' Style='{StaticResource Range}' Minimum='20' Maximum='100' SmallChange='1' LargeChange='10'
      TickFrequency='1' IsSnapToTickEnabled='True' AutomationProperties.Name='不透明度' ToolTip='20% – 100%'/>
    </StackPanel>
   </Border>
   <Border Style='{StaticResource Card}' Margin='0,0,0,1' Padding='10,5'>
    <StackPanel>
     <StackPanel Name='AppearanceRows'/>
     <Border Height='1' Background='{StaticResource Line}'/>
     <StackPanel Name='QuickAudio'/>
    </StackPanel>
   </Border>
  </StackPanel>

  <StackPanel Name='WardrobePage' Visibility='Collapsed'>
   <DockPanel Margin='2,0,2,5'>
    <Button Name='WardrobeBack' DockPanel.Dock='Right' Style='{StaticResource QuietButton}' Content='返回外观' Padding='8,3'/>
    <TextBlock Text='奶蛋衣柜' VerticalAlignment='Center' FontSize='14' FontWeight='SemiBold'/>
   </DockPanel>
   <Border Style='{StaticResource Card}' Padding='4,0' Margin='0,0,0,5'>
    <Grid><Grid.ColumnDefinitions><ColumnDefinition Width='52*'/><ColumnDefinition Width='48*'/></Grid.ColumnDefinitions>
     <Border Name='PreviewHost' Height='132'/>
     <StackPanel Grid.Column='1' VerticalAlignment='Center' Margin='4,0,2,0'>
      <TextBlock Name='PreviewTitle' FontSize='14' FontWeight='SemiBold'/>
      <TextBlock Text='把鼠标移到头顶摸摸它' Style='{StaticResource Help}'/>
      <Button Name='TryTyping' Style='{StaticResource QuietButton}' HorizontalAlignment='Left' Margin='0,9,0,0' Content='试试打字'/>
     </StackPanel>
    </Grid>
   </Border>
   <UniformGrid Rows='1' Columns='5' Margin='0,0,0,4' AutomationProperties.Name='颜色'>
    <RadioButton Name='OriginalColor' GroupName='EggColor' Style='{StaticResource Choice}' Margin='1,0' Padding='0' Height='29'/>
    <RadioButton Name='SkyColor' GroupName='EggColor' Style='{StaticResource Choice}' Margin='1,0' Padding='0' Height='29'/>
    <RadioButton Name='MintColor' GroupName='EggColor' Style='{StaticResource Choice}' Margin='1,0' Padding='0' Height='29'/>
    <RadioButton Name='StrawberryColor' GroupName='EggColor' Style='{StaticResource Choice}' Margin='1,0' Padding='0' Height='29'/>
    <RadioButton Name='TaroColor' GroupName='EggColor' Style='{StaticResource Choice}' Margin='1,0' Padding='0' Height='29'/>
   </UniformGrid>
   <UniformGrid Name='Outfits' Rows='2' Columns='3' Margin='0,0,0,5' AutomationProperties.Name='服装'/>
   <Button Name='WearOutfit' Style='{StaticResource QuietButton}' Height='30'
     Background='{StaticResource Gold}' BorderBrush='{StaticResource Accent}'/>
  </StackPanel>

  <StackPanel Name='Interaction' Visibility='Collapsed'>
   <TextBlock Text='键鼠反馈' Style='{StaticResource Section}'/>
   <Border Style='{StaticResource Card}'><StackPanel Name='InputRows'/></Border>
   <Border Style='{StaticResource Card}' Padding='10,4'>
    <StackPanel>
     <DockPanel Margin='0,2'>
      <TextBlock Text='键盘音量' FontSize='12' Margin='0,0,10,0' VerticalAlignment='Center'/>
      <TextBlock DockPanel.Dock='Right' Text='{Binding Value, ElementName=KeyboardVolume, StringFormat={}{0:0}%}'
       Width='42' TextAlignment='Right' FontSize='12' VerticalAlignment='Center'/>
      <Slider Name='KeyboardVolume' Style='{StaticResource Range}' Minimum='0' Maximum='100'
       SmallChange='1' LargeChange='10' TickFrequency='1' IsSnapToTickEnabled='True' AutomationProperties.Name='键盘音量'/>
     </DockPanel>
     <DockPanel Margin='0,2'>
      <TextBlock Text='鼠标与角色音量' FontSize='12' Margin='0,0,10,0' VerticalAlignment='Center'/>
      <TextBlock DockPanel.Dock='Right' Text='{Binding Value, ElementName=MouseVolume, StringFormat={}{0:0}%}'
       Width='42' TextAlignment='Right' FontSize='12' VerticalAlignment='Center'/>
      <Slider Name='MouseVolume' Style='{StaticResource Range}' Minimum='0' Maximum='100'
       SmallChange='1' LargeChange='10' TickFrequency='1' IsSnapToTickEnabled='True' AutomationProperties.Name='鼠标与角色音量'/>
     </DockPanel>
    </StackPanel>
   </Border>
   <TextBlock Text='隐私' Style='{StaticResource Section}'/>
   <Border Style='{StaticResource Card}'><StackPanel Name='PrivacyRows'/></Border>
   <TextBlock Text='识别到密码框时，奶蛋、奶蛙和小奶蛙会闭眼，并暂停按键反馈。未识别的输入框，可手动打开隐私模式。' Style='{StaticResource Help}' Margin='2,0,2,2'/>
  </StackPanel>

  <StackPanel Name='ProgressPage' Visibility='Collapsed'>
   <Border Style='{StaticResource Card}' Padding='11,8'>
    <StackPanel>
     <DockPanel Margin='0,0,0,4' VerticalAlignment='Center'>
      <TextBlock Name='FocusCountdown' DockPanel.Dock='Right' FontFamily='Consolas' Foreground='{StaticResource Accent}'
       FontWeight='Bold' FontSize='21' Text='25:00' AutomationProperties.Name='专注剩余时间'/>
      <StackPanel Orientation='Horizontal' VerticalAlignment='Center'>
       <Grid Width='16' Height='16' Margin='0,0,6,0'>
        <Ellipse Fill='#FFF0AC' Stroke='#AD8625' StrokeThickness='1.2'/>
        <Path Data='M8,4 L8,8 L11,9' Stroke='#795613' StrokeThickness='1.4' StrokeLineJoin='Round' StrokeStartLineCap='Round' StrokeEndLineCap='Round'/>
       </Grid>
       <TextBlock Text='一起专注' FontWeight='SemiBold' VerticalAlignment='Center'/>
      </StackPanel>
     </DockPanel>
     <Viewbox Stretch='Fill' Height='4' Margin='0,0,0,7'>
      <Grid Width='260' Height='4'>
       <Rectangle Fill='#F0E6CA' RadiusX='2' RadiusY='2'/>
       <Rectangle Name='FocusFill' Fill='#E4BC36' RadiusX='2' RadiusY='2' Width='0' HorizontalAlignment='Left'/>
      </Grid>
     </Viewbox>
     <UniformGrid Name='FocusLengths' Rows='1' Columns='3' Height='28' Margin='-2,0,-2,0'>
      <RadioButton Name='Focus15' GroupName='FocusDuration' Style='{StaticResource Choice}' Margin='2,0' Content='15 分钟' FontSize='12'/>
      <RadioButton Name='Focus25' GroupName='FocusDuration' Style='{StaticResource Choice}' Margin='2,0' Content='25 分钟' FontSize='12' IsChecked='True'/>
      <RadioButton Name='Focus45' GroupName='FocusDuration' Style='{StaticResource Choice}' Margin='2,0' Content='45 分钟' FontSize='12'/>
     </UniformGrid>
     <DockPanel Margin='0,6,0,0'>
      <Button Name='FocusEnd' DockPanel.Dock='Right' Style='{StaticResource QuietButton}' Content='结束' MinWidth='77' Margin='6,0,0,0' Visibility='Collapsed'/>
      <Button Name='FocusToggle' Style='{StaticResource QuietButton}' Background='{StaticResource Gold}' FontWeight='SemiBold' Content='开始专注'/>
     </DockPanel>
     <TextBlock Name='FocusHint' Style='{StaticResource Help}' Margin='0,5,0,0'/>
     <TextBlock Name='FocusSummary' Style='{StaticResource Help}' Visibility='Collapsed'/>
    </StackPanel>
   </Border>
   <Border Style='{StaticResource Card}'>
    <StackPanel>
     <TextBlock Style='{StaticResource Section}' Text='今日陪伴'/>
     <TextBlock Name='TodayTime' FontSize='23' FontWeight='SemiBold' Margin='0,-2,0,7'/>
     <Border Height='1' Background='{StaticResource Line}' Margin='0,0,0,6'/>
     <UniformGrid Columns='3' Rows='1'>
      <StackPanel><TextBlock Style='{StaticResource Help}' Text='陪伴天数'/>
       <TextBlock Name='Days' FontWeight='SemiBold'/></StackPanel>
      <StackPanel><TextBlock Style='{StaticResource Help}' Text='累计敲键'/>
       <Viewbox StretchDirection='DownOnly' HorizontalAlignment='Left' MaxHeight='19'><TextBlock Name='Keys' FontWeight='SemiBold'/></Viewbox></StackPanel>
      <StackPanel><TextBlock Style='{StaticResource Help}' Text='累计抚摸'/>
       <Viewbox StretchDirection='DownOnly' HorizontalAlignment='Left' MaxHeight='19'><TextBlock Name='Pats' FontWeight='SemiBold'/></Viewbox></StackPanel>
     </UniformGrid>
    </StackPanel>
   </Border>
   <Border Style='{StaticResource Card}' Margin='0,0,0,5'>
    <StackPanel>
     <DockPanel>
      <TextBlock Name='JournalCount' DockPanel.Dock='Right' Style='{StaticResource Section}' Foreground='{StaticResource Accent}'/>
      <TextBlock Text='陪伴手账' Style='{StaticResource Section}'/>
     </DockPanel>
     <UniformGrid Name='JournalStickers' Columns='3' Rows='2' AutomationProperties.Name='陪伴纪念贴纸'>
      <UniformGrid.Resources>
       <DrawingImage x:Key='FirstHello'><DrawingImage.Drawing><DrawingGroup>
        <GeometryDrawing Brush='#DCA33A' Geometry='M2,22 C2,14 5,3 18,3 S34,14 34,22 Q34,33 18,33 Q2,33 2,22Z'/>
        <GeometryDrawing Brush='#F6DC62' Geometry='M3,21 C3,14 6,4 18,4 S33,14 33,21 Q33,31 18,31 Q3,31 3,21Z'/>
        <GeometryDrawing Brush='#FFEFBA' Geometry='M9,29 C10,21 26,21 27,29 Q18,33 9,29Z'/>
        <GeometryDrawing Brush='#89AB69' Geometry='M6,14 A4,4 0 1 1 14,14 A4,4 0 1 1 6,14 M22,14 A4,4 0 1 1 30,14 A4,4 0 1 1 22,14'/>
        <GeometryDrawing Brush='#413627' Geometry='M8,14 A2.5,2.5 0 1 1 13,14 A2.5,2.5 0 1 1 8,14 M23,14 A2.5,2.5 0 1 1 28,14 A2.5,2.5 0 1 1 23,14 M14,18 Q18,19 22,18 Q18,21.5 14,18Z'/>
       </DrawingGroup></DrawingImage.Drawing></DrawingImage>
       <DrawingImage x:Key='LittleSprout'><DrawingImage.Drawing><DrawingGroup>
        <GeometryDrawing Brush='#709348' Geometry='M17,25 Q18,18 11,13 L12,11 Q15,12 17,16 Q18,11 23,9 L25,10 Q18,13 20,24Z'/>
        <GeometryDrawing Brush='#91BC63' Geometry='M18,16 C5,20 3,11 2,7 C11,5 16,9 18,16Z'/>
        <GeometryDrawing Brush='#619C60' Geometry='M18,13 Q18,0 34,2 Q33,15 18,13Z'/>
        <GeometryDrawing Brush='#CF8C46' Geometry='M3,31 C6,19 29,17 33,31 Q18,35 3,31Z'/>
        <GeometryDrawing Brush='#EABB77' Geometry='M5,29 C11,19 26,20 31,29 Q16,32 5,29Z'/>
        <GeometryDrawing Brush='#75502E' Geometry='M10,26 A1.5,1.5 0 1 1 13,26 A1.5,1.5 0 1 1 10,26 M23,26 A1.5,1.5 0 1 1 26,26 A1.5,1.5 0 1 1 23,26'/>
       </DrawingGroup></DrawingImage.Drawing></DrawingImage>
       <DrawingImage x:Key='MoonBoat'><DrawingImage.Drawing><DrawingGroup>
        <GeometryDrawing Brush='#DC972D' Geometry='M17,2 C-5,6 -1,35 19,34 Q32,34 35,20 C21,28 9,14 17,2Z'/>
        <GeometryDrawing Brush='#F2CA50' Geometry='M17,2 C-2,6 0,31 19,31 Q31,31 35,20 C21,28 9,14 17,2Z'/>
        <GeometryDrawing Brush='#79512A' Geometry='M6,17 Q9,19 12,17 Q9,22 6,17Z'/>
        <GeometryDrawing Brush='#EA9182' Geometry='M26,2 Q27,8 33,9 Q27,10 26,16 Q25,10 19,9 Q25,8 26,2Z'/>
       </DrawingGroup></DrawingImage.Drawing></DrawingImage>
       <DrawingImage x:Key='WarmHeart'><DrawingImage.Drawing><DrawingGroup>
        <GeometryDrawing Brush='#C96963' Geometry='M18,33 C13,30 1,21 1,12 C1,2 11,0 18,8 C25,0 35,2 35,12 C35,21 23,30 18,33Z'/>
        <GeometryDrawing Brush='#EC938A' Geometry='M18,30 C14,27 2,19 2,12 C2,3 12,2 18,10 C24,2 34,3 34,12 C34,19 22,27 18,30Z'/>
        <GeometryDrawing Brush='#FFEBD9' Geometry='M5,12 Q6,6 11,8 Q12,10 9,11 Q6,16 5,12Z'/>
        <GeometryDrawing Brush='#833E3B' Geometry='M11,16 A1.6,1.6 0 1 1 14.2,16 A1.6,1.6 0 1 1 11,16 M22,16 Q25,13 27,16 L22,17Z M14,19 Q18,21 22,19 Q18,25 14,19Z'/>
       </DrawingGroup></DrawingImage.Drawing></DrawingImage>
       <DrawingImage x:Key='PalmFlower'><DrawingImage.Drawing><DrawingGroup>
        <GeometryDrawing Brush='#8D81B5' Geometry='M10,10 C10,-1 26,-1 26,10 C37,9 39,22 29,24 C34,35 20,39 18,29 C16,39 2,35 7,24 C-3,22 -1,9 10,10Z'/>
        <GeometryDrawing Brush='#BBAFE1' Geometry='M11,11 C11,1 25,1 25,11 C35,10 36,21 27,23 C32,32 20,36 18,26 C16,36 4,32 9,23 C0,21 1,10 11,11Z'/>
        <GeometryDrawing Brush='#F9D864' Geometry='M11,18 A7,7 0 1 1 25,18 A7,7 0 1 1 11,18'/>
        <GeometryDrawing Brush='#56452E' Geometry='M14,17 A1.2,1.2 0 1 1 16.4,17 A1.2,1.2 0 1 1 14,17 M20,17 A1.2,1.2 0 1 1 22.4,17 A1.2,1.2 0 1 1 20,17 M15,20 Q18,21 21,20 Q18,23 15,20Z'/>
       </DrawingGroup></DrawingImage.Drawing></DrawingImage>
       <DrawingImage x:Key='Sunshine'><DrawingImage.Drawing><DrawingGroup>
        <GeometryDrawing Brush='#E99B42' Geometry='M18,0 L22,6 30,4 30,12 36,17 30,22 31,30 23,29 18,36 13,29 5,31 6,23 0,18 6,13 5,5 13,6Z'/>
        <GeometryDrawing Brush='#FFD871' Geometry='M6,18 A12,12 0 1 1 30,18 A12,12 0 1 1 6,18'/>
        <GeometryDrawing Brush='#754124' Geometry='M10,17 Q13,11 16,17 Q13,15 10,17Z M20,17 Q23,11 26,17 Q23,15 20,17Z M14,20 Q18,22 22,20 Q18,27 14,20Z'/>
        <GeometryDrawing Brush='#F5996F' Geometry='M8,20 A2,1.5 0 1 1 12,20 A2,1.5 0 1 1 8,20 M24,20 A2,1.5 0 1 1 28,20 A2,1.5 0 1 1 24,20'/>
       </DrawingGroup></DrawingImage.Drawing></DrawingImage>
      </UniformGrid.Resources>
     </UniformGrid>
     <TextBlock Style='{StaticResource Help}' Text='陪伴天数和抚摸次数会累积，不用连续打卡。'/>
    </StackPanel>
   </Border>
   <TextBlock Text='仅在本机统计时长和次数，不保存输入内容。' Style='{StaticResource Help}' Margin='2,0,2,6'/>
  </StackPanel>

  <StackPanel Name='SystemPage' Visibility='Collapsed'>
   <Border Style='{StaticResource Card}'>
    <StackPanel>
     <TextBlock Style='{StaticResource Section}' Text='版本更新 · Windows x64'/>
     <TextBlock Name='VersionLabel' FontWeight='SemiBold' TextWrapping='Wrap'/>
     <StackPanel Name='UpdateSwitch'/>
     <TextBlock Name='UpdateStatus' Style='{StaticResource Help}'/>
     <TextBlock Name='UpdateDetails' TextWrapping='Wrap' Margin='0,5,0,0' FontSize='12' Visibility='Collapsed'/>
     <UniformGrid Rows='1' Columns='2' Margin='0,7,0,1'>
      <Button Name='CheckNow' Content='检查更新' Style='{StaticResource QuietButton}' Margin='0,0,3,0'/>
      <Button Name='ReleasePage' Content='查看发布页' Style='{StaticResource QuietButton}' Margin='3,0,0,0'/>
     </UniformGrid>
    </StackPanel>
   </Border>
   <Border Style='{StaticResource Card}'>
    <StackPanel><TextBlock Text='性能' Style='{StaticResource Section}'/>
     <UniformGrid Rows='1' Columns='2'>
      <RadioButton Name='Eco' GroupName='Frames' Content='省电 · 30 帧' Style='{StaticResource Choice}' Height='34' Margin='0,0,3,0'/>
      <RadioButton Name='Smooth' GroupName='Frames' Content='流畅 · 60 帧' Style='{StaticResource Choice}' Height='34' Margin='3,0,0,0'/>
     </UniformGrid>
     <TextBlock Text='这是动画目标帧率；键鼠输入和声音仍独立处理。' Style='{StaticResource Help}'/>
    </StackPanel>
   </Border>
   <Border Style='{StaticResource Card}'><StackPanel Name='PointerRows'/></Border>
   <Border Style='{StaticResource Card}'>
    <StackPanel><DockPanel><TextBlock Name='DisplayCount' DockPanel.Dock='Right' Style='{StaticResource Section}'/>
     <TextBlock Text='显示器与位置' Style='{StaticResource Section}'/></DockPanel>
     <ComboBox Name='Displays' Style='{StaticResource DisplayBox}' MinHeight='32' Margin='0,0,0,8' AutomationProperties.Name='目标显示器'/>
     <UniformGrid Rows='1' Columns='2'>
      <Button Name='MoveDisplay' Content='移到所选屏幕' Style='{StaticResource QuietButton}' Margin='0,0,3,0'/>
      <Button Name='ResetPosition' Content='回到主屏右下角' Style='{StaticResource QuietButton}' Margin='3,0,0,0'/>
     </UniformGrid>
     <TextBlock Text='移动后自动保存位置。穿透开启时仍可从托盘打开面板。' Style='{StaticResource Help}'/>
    </StackPanel>
   </Border>
   <TextBlock Name='UsageNotice' FontSize='11' Foreground='{StaticResource Muted}'
    Margin='2,0,2,8' TextWrapping='Wrap' TextAlignment='Center'
    Text='自有代码采用 MIT 许可，品牌和素材另行授权。如需帮助联系抖音:奶蛋哇。'/>
  </StackPanel>
 </StackPanel>
</ScrollViewer>

<Border Grid.Row='3' BorderBrush='{StaticResource Line}' BorderThickness='0,1,0,0' Padding='12,4' Margin='0,3,0,0'>
 <Grid>
  <Grid.RowDefinitions><RowDefinition/><RowDefinition Height='Auto'/></Grid.RowDefinitions>
  <Grid.ColumnDefinitions><ColumnDefinition/><ColumnDefinition Width='Auto'/><ColumnDefinition/></Grid.ColumnDefinitions>
  <TextBlock Name='Status' Foreground='{StaticResource Muted}' FontSize='11' VerticalAlignment='Center' TextTrimming='CharacterEllipsis'/>
  <Image Name='BrandLogo' Grid.Column='1' Width='70' Height='23' Margin='5,0'
   VerticalAlignment='Center' Stretch='Uniform' RenderOptions.BitmapScalingMode='HighQuality'
   IsHitTestVisible='False' AutomationProperties.Name='奶蛋哇 NAIDANWA 标志'/>
  <Button Name='QuitPet' Grid.Column='2' HorizontalAlignment='Right' Content='退出桌宠' Style='{StaticResource QuietButton}' Foreground='#963E31'/>
 </Grid>
</Border>
</Grid></Border>";
}
