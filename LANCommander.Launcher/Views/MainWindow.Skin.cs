using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LANCommander.Launcher.Services;
using LANCommander.Launcher.Skins;
using LANCommander.Launcher.ViewModels;
using LANCommander.SDK.Providers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace LANCommander.Launcher.Views;

/// <summary>
/// Shows the window in a skin (docs/SKIN_ENGINE_DESIGN.md). The pages, view models and commands are the
/// standard ones: a skin only replaces the title bar and resize borders with its own artwork and controls,
/// and moves the pages into its opening. Without a skin nothing here runs.
/// </summary>
public partial class MainWindow
{
    /// <summary>A bundled skin's name, or the full path of a folder holding one. Goes before the one chosen in settings.</summary>
    public const string SkinVariable = "LANCOMMANDER_SKIN";

    /// <summary>The launcher's pages need this width. In an opening narrower than this on screen they are drawn smaller.</summary>
    private const double MinPageWidth = 900;

    /// <summary>
    /// Below this the standard window is used. Kept low because someone who chose a skin wants to see it, and a
    /// screen this small in units is often a sharp one at a high scaling, where the text is still readable.
    /// </summary>
    private const double MinSkinScale = 0.4;

    private readonly List<Action> _undoSkin = [];

    private Skin? _skin;

    /// <summary>The standard window's size, to go back to when the skin is removed.</summary>
    private (double Width, double Height, bool CanResize)? _standardSize;

    private double _skinScale;

    private bool _showsSkinFrame;

    /// <summary>Whether a skin is on show. False while a chosen one is set aside for full screen.</summary>
    public bool IsSkinned => _undoSkin.Count > 0;

    /// <summary>Uses the skin the environment or the settings ask for, if any. One that can't be used is logged and ignored.</summary>
    public void ApplyRequestedSkin(ILogger? logger)
    {
        var requested = Environment.GetEnvironmentVariable(SkinVariable) is { Length: > 0 } asked
            ? asked
            : App.Services?.GetService<SettingsProvider<Settings.Settings>>()?.CurrentValue.Window.Skin;

        if (string.IsNullOrEmpty(requested))
            return;

        try
        {
            ApplySkin(LoadSkin(requested.Trim()));

            logger?.LogInformation("Skin {Skin}: {State}", requested, IsSkinned ? "applied" : "not shown at this window size");
        }
        catch (Exception ex)
        {
            RemoveSkin();

            logger?.LogWarning(ex, "Could not use skin {Skin}, showing the standard window", requested);
        }
    }

    /// <summary>For the sharpest screen, because the window can be moved to it.</summary>
    private Skin LoadSkin(string id) => SkinLibrary.Load(id, Screens.All.Select(s => s.Scaling).Append(1).Max());

    /// <summary>
    /// Changes to another skin, or with null to the standard window, and remembers it. If the skin can't be used the
    /// window stays as it was.
    /// </summary>
    /// <exception cref="SkinException">What is wrong with the skin.</exception>
    public void ChooseSkin(string? id)
    {
        if (id == null)
            RemoveSkin();
        else
            ApplySkin(LoadSkin(id));

        KeepOnScreen();

        // From now on the choice counts, not how the launcher was started
        Environment.SetEnvironmentVariable(SkinVariable, null);
        App.Services?.GetService<SettingsProvider<Settings.Settings>>()?.Update(s => s.Window.Skin = id);
    }

    /// <summary>Shows the window in <paramref name="skin"/>, which the window then owns. Needs the view model set.</summary>
    public void ApplySkin(Skin skin)
    {
        RemoveSkin();

        _skin = skin;
        Screens.Changed += OnScreensChanged;

        ShowSkin();
    }

    /// <summary>Goes back to the standard window.</summary>
    public void RemoveSkin()
    {
        HideSkin();

        if (_standardSize is { } size)
            (Width, Height, CanResize) = size;

        _standardSize = null;

        _skin?.Dispose();
        _skin = null;

        Screens.Changed -= OnScreensChanged;
    }

    /// <summary>Fits the skin again when the screen changes under it, as Remote Desktop does when it connects.</summary>
    private void OnScreensChanged(object? sender, EventArgs e) => Dispatcher.UIThread.Post(() =>
    {
        if (_skin is not { } skin || WindowState is WindowState.Maximized or WindowState.FullScreen || FitSkin(skin.Size) == _skinScale)
            return;

        HideSkin();

        if (_standardSize is { } standard)
            (Width, Height, CanResize) = standard;

        ShowSkin();

        if (IsSkinned)
            KeepOnScreen();
    });

    /// <summary>Moves the window back inside the screen, after it grew or the screen shrank.</summary>
    private void KeepOnScreen()
    {
        if (WindowState == WindowState.Normal && (Screens.ScreenFromWindow(this) ?? Screens.Primary)?.WorkingArea is { } area)
        {
            var size = PixelSize.FromSize(new Size(Width, Height), RenderScaling);

            Position = new PixelPoint(
                Math.Clamp(Position.X, area.X, Math.Max(area.X, area.Right - size.Width)),
                Math.Clamp(Position.Y, area.Y, Math.Max(area.Y, area.Bottom - size.Height)));
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        // Maximized and full screen have no room for a shape; the skin comes back with the normal window
        if (change.Property == WindowStateProperty && _skin != null)
            // Later, because this arrives while the platform is still moving and resizing the window
            Dispatcher.UIThread.Post(FollowWindowState);
    }

    private void FollowWindowState()
    {
        if (WindowState is WindowState.Maximized or WindowState.FullScreen)
            HideSkin();
        else if (WindowState == WindowState.Normal && !IsSkinned)
            ShowSkin();
    }

    private void ShowSkin()
    {
        if (_skin is not { } skin || DataContext is not MainWindowViewModel main || main.IsBigScreenMode)
            return;

        _skinScale = FitSkin(skin.Size);

        if (_skinScale < MinSkinScale)
            return;

        try
        {
            BuildSkin(skin, main, _skinScale);
        }
        catch
        {
            HideSkin();
            throw;
        }
    }

    private void BuildSkin(Skin skin, MainWindowViewModel main, double scale)
    {
        // Set over the values and bindings already there, which return when each is disposed
        void Override<T>(AvaloniaObject target, StyledProperty<T> property, T value)
        {
            var entry = target.SetValue(property, value, BindingPriority.Animation);

            _undoSkin.Add(() => entry?.Dispose());
        }

        Override(this, MinWidthProperty, 0);
        Override(this, MinHeightProperty, 0);

        // Kept while the skin is set aside. Sizing a maximized window would lose the place it restores to.
        _standardSize ??= (Width, Height, CanResize);
        (Width, Height, CanResize) = (skin.Size.Width * scale, skin.Size.Height * scale, false);

        Override(this, TransparencyLevelHintProperty, [WindowTransparencyLevel.Transparent]);
        Override(this, TransparencyBackgroundFallbackProperty, Brushes.Transparent);
        Override(this, BackgroundProperty, Brushes.Transparent);

        Override(ResizeGrips, IsVisibleProperty, false);
        Override(TitleBar, IsVisibleProperty, false);

        var zoom = Math.Min(1, skin.Content.Width * scale / Math.Min(MinPageWidth, skin.Content.Width));
        var pageScale = scale / zoom;

        Override(MainContent, MarginProperty, new Thickness(skin.Content.X * scale, skin.Content.Y * scale, 0, 0));
        Override(MainContent, WidthProperty, skin.Content.Width * pageScale);
        Override(MainContent, HeightProperty, skin.Content.Height * pageScale);
        Override(MainContent, HorizontalAlignmentProperty, Avalonia.Layout.HorizontalAlignment.Left);
        Override(MainContent, VerticalAlignmentProperty, Avalonia.Layout.VerticalAlignment.Top);
        Override(MainContent, ClipToBoundsProperty, true);
        Override(MainContent, ClipProperty, skin.ContentShape(pageScale));

        if (zoom < 1)
        {
            Override(MainContent, RenderTransformOriginProperty, RelativePoint.TopLeft);
            Override(MainContent, RenderTransformProperty, new ScaleTransform(zoom, zoom));
        }

        if (skin.Definition.Content.Surface is { } surface)
        {
            string[] surfaces = ["ShellFooterBrush", "SurfaceBrush"];

            foreach (var key in surfaces)
                MainContent.Resources[key] = new SolidColorBrush(Color.Parse(surface));

            _undoSkin.Add(() =>
            {
                foreach (var key in surfaces)
                    MainContent.Resources.Remove(key);
            });
        }

        var body = new Image { Source = skin.Image(skin.Definition.Body), Stretch = Stretch.Fill, ZIndex = -1 };
        RenderOptions.SetBitmapInterpolationMode(body, Avalonia.Media.Imaging.BitmapInterpolationMode.HighQuality);

        // Any part of the skin that isn't a control moves the window
        body.PointerPressed += TitleBarDragRegion_PointerPressed;

        var state = new SkinState(main, App.Services?.GetService<INavigationService>(), skin.ShowsLibrary);
        var layer = new SkinLayer(skin, state);
        RenderOptions.SetBitmapInterpolationMode(layer, Avalonia.Media.Imaging.BitmapInterpolationMode.HighQuality);

        layer.WindowActionRequested += OnSkinWindowAction;

        var controls = new Viewbox { Child = layer, Stretch = Stretch.Fill, ZIndex = 10 };

        RootGrid.Children.Add(body);
        RootGrid.Children.Add(controls);

        _undoSkin.Add(() =>
        {
            RootGrid.Children.Remove(body);
            RootGrid.Children.Remove(controls);
            layer.Dispose();
            state.Dispose();
        });

        if (skin.ShowsLibrary)
            FollowSkinPage(skin, main, state, scale, pageScale);

        ShapeWindow();
        Opened += OnSkinShapeChanged;
        ScalingChanged += OnSkinShapeChanged;

        _undoSkin.Add(() =>
        {
            Opened -= OnSkinShapeChanged;
            ScalingChanged -= OnSkinShapeChanged;
            UnshapeWindow();
        });
    }

    /// <summary>For a skin that draws the library itself: shows the pages, and the artwork behind them, only for the rest.</summary>
    private void FollowSkinPage(Skin skin, MainWindowViewModel main, SkinState state, double scale, double pageScale)
    {
        Image? frame = null;

        if (skin.Definition.Content.Frame is { } definition)
        {
            frame = new Image
            {
                Source = skin.Image(definition.Image),
                Stretch = Stretch.Fill,
                ZIndex = -1,
                Width = definition.Rect[2] * scale,
                Height = definition.Rect[3] * scale,
                Margin = new Thickness(definition.Rect[0] * scale, definition.Rect[1] * scale, 0, 0),
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top,
            };

            RenderOptions.SetBitmapInterpolationMode(frame, Avalonia.Media.Imaging.BitmapInterpolationMode.HighQuality);
            frame.PointerPressed += TitleBarDragRegion_PointerPressed;
            RootGrid.Children.Add(frame);
        }

        IDisposable? hidden = null;
        IDisposable? inset = null;

        void Update()
        {
            var showPage = state.Is(SkinCondition.Page);

            if (frame != null)
                frame.IsVisible = showPage;

            if (frame != null && _showsSkinFrame != showPage)
            {
                _showsSkinFrame = showPage;
                ShapeWindow();
            }

            if (!main.IsShellActive)
            {
                inset?.Dispose();
            _showsSkinFrame = false;
                inset = null;
            }
            else if (skin.Definition.Content.Inset is { } sides)
                inset ??= MainContent.SetValue(PaddingProperty, new Thickness(sides[0], sides[1], sides[2], sides[3]) * pageScale, BindingPriority.Animation);

            if (showPage)
            {
                hidden?.Dispose();
                hidden = null;
            }
            else
                hidden ??= MainContent.SetValue(IsVisibleProperty, false, BindingPriority.Animation);
        }

        state.Changed += Update;
        Update();

        _undoSkin.Add(() =>
        {
            state.Changed -= Update;
            hidden?.Dispose();
            inset?.Dispose();

            if (frame != null)
                RootGrid.Children.Remove(frame);
        });
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);

        // It listens to services that outlive the window
        HideSkin();
    }

    private void HideSkin()
    {
        for (var i = _undoSkin.Count - 1; i >= 0; i--)
            _undoSkin[i]();

        _undoSkin.Clear();
    }

    /// <summary>Stands in for the screen's free space, for fixtures and tests.</summary>
    internal Size? SkinSpace { get; set; }

    /// <summary>Full size, or as large as the screen has room for.</summary>
    private double FitSkin(Size size)
    {
        if (SkinSpace is { } space)
            return Math.Min(1, Math.Min(space.Width / size.Width, space.Height / size.Height));

        if ((Screens.ScreenFromWindow(this) ?? Screens.Primary) is not { } screen)
            return 1;

        var available = screen.WorkingArea.Size.ToSize(screen.Scaling);

        return Math.Min(1, Math.Min(available.Width / size.Width, available.Height / size.Height));
    }

    private void OnSkinWindowAction(SkinButton button)
    {
        switch (button.Action)
        {
            case SkinActions.Minimize:
                WindowState = WindowState.Minimized;
                break;

            case SkinActions.Maximize:
                // No room for a shape there, so this shows the standard window until it's restored
                WindowState = WindowState.Maximized;
                break;

            case SkinActions.Close:
                Close();
                break;

            case SkinActions.Menu:
                ProfileButton.Flyout?.ShowAt(button);
                break;
        }
    }

    private void OnSkinShapeChanged(object? sender, EventArgs e) => ShapeWindow();

    private void ShapeWindow()
    {
        if (_skin is not { } skin)
            return;

        // The layer manager holds dialogs as well as the page, so their dimming keeps to the shape too
        if (LayerManager is { } layers)
            layers.Clip = skin.Outline(_skinScale, _showsSkinFrame);

        if (OperatingSystem.IsWindows() && TryGetPlatformHandle()?.Handle is { } handle && handle != IntPtr.Zero)
            WindowRegion.Apply(handle, skin.OutlinePath(_showsSkinFrame), _skinScale * RenderScaling);
    }

    private void UnshapeWindow()
    {
        if (LayerManager is { } layers)
            layers.Clip = null;

        if (OperatingSystem.IsWindows() && TryGetPlatformHandle()?.Handle is { } handle && handle != IntPtr.Zero)
            WindowRegion.Clear(handle);
    }

    private VisualLayerManager? LayerManager => this.GetVisualDescendants().OfType<VisualLayerManager>().FirstOrDefault();
}
