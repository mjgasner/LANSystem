using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.VisualTree;
using LANCommander.Launcher.Controls;
using LANCommander.Launcher.ViewModels;
using LANCommander.Launcher.ViewModels.Components;

namespace LANCommander.Launcher.Skins;

/// <summary>A skin's buttons, text and progress bars, laid over the launcher's pages.</summary>
internal sealed class SkinLayer : Canvas, IDisposable
{
    private readonly SkinState _state;

    internal SkinState State => _state;
    private readonly List<Action> _updates = [];
    private readonly SkinAnimator _animator = new();

    private Window? _window;

    internal SkinAnimator Animator => _animator;

    /// <summary>Raised for the actions only the window can carry out.</summary>
    public event Action<SkinButton>? WindowActionRequested;

    public SkinLayer(Skin skin, SkinState state)
    {
        _state = state;

        Width = skin.Size.Width;
        Height = skin.Size.Height;

        foreach (var element in skin.Definition.Elements)
        {
            var control = element.Type switch
            {
                SkinElementType.Button => CreateButton(skin, element),
                SkinElementType.Text => CreateText(skin, element),
                SkinElementType.Progress => CreateProgress(skin, element),
                SkinElementType.Image => new Image { Source = skin.Image(element.Image!), Stretch = Stretch.Fill, IsHitTestVisible = false },
                _ => SkinPanels.Create(skin, element, state, _updates, _animator),
            };

            SetLeft(control, element.Rect[0]);
            SetTop(control, element.Rect[1]);
            control.Width = element.Rect[2];
            control.Height = element.Rect[3];

            if (element.When.Count > 0)
                _updates.Add(() => control.IsVisible = element.When.All(_state.Is));

            _animator.Add(control, element);

            Children.Add(control);
        }

        _state.Changed += Update;
        Update();
    }

    public void Dispose()
    {
        _state.Changed -= Update;
        _animator.Dispose();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        _window = e.Root as Window;

        if (_window != null)
            _window.PropertyChanged += OnWindowChanged;

        Animate();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);

        if (_window != null)
            _window.PropertyChanged -= OnWindowChanged;

        _window = null;
        Animate();
    }

    private void OnWindowChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == Window.WindowStateProperty || e.Property == IsVisibleProperty)
            Animate();
    }

    /// <summary>Only while there is someone to see it.</summary>
    private void Animate() => _animator.Run(_state.IsAnimated && _window is { IsVisible: true, WindowState: not WindowState.Minimized });

    private void Update()
    {
        foreach (var update in _updates)
            update();

        Animate();
    }

    private Control CreateButton(Skin skin, SkinElement element)
    {
        var button = new SkinButton(skin, element);

        button.Click += (_, _) =>
        {
            switch (button.Action)
            {
                case SkinActions.GameMenu when _state.Game is { } game:
                    ShowGameMenu(button, game.ActionBar);
                    break;

                case SkinActions.Filter when _state.Library is { } library:
                    _state.ShowLibrary();
                    SkinPanels.CreateFilterMenu(library).ShowAt(button);
                    break;

                case SkinActions.LiveChat:
                    _state.ShowLibrary();
                    this.GetVisualDescendants().OfType<SkinChat>().FirstOrDefault()?.FocusInput();
                    break;

                case SkinActions.Search:
                    _state.ShowLibrary();
                    this.GetVisualDescendants().OfType<TextBox>().FirstOrDefault(t => t.DataContext is LibraryViewModel)?.Focus();
                    break;

                default:
                    if (!_state.Run(button.Action))
                        WindowActionRequested?.Invoke(button);

                    break;
            }
        };

        _updates.Add(() =>
        {
            button.IsEnabled = _state.IsEnabled(button.Action);
            button.IsSelected = _state.IsSelected(button.Action);
        });

        return button;
    }

    private static void ShowGameMenu(Control button, GameActionBarViewModel game)
    {
        var menu = GameContextMenu.CreateFlyout(game);

        menu.Closed += (_, _) => GameContextMenu.DetachBinder(menu);
        menu.ShowAt(button);
    }

    private Control CreateText(Skin skin, SkinElement element)
    {
        var text = new TextBlock
        {
            FontSize = element.FontSize,
            Foreground = new SolidColorBrush(Color.Parse(element.Color)),
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextAlignment = element.Align switch
            {
                SkinTextAlign.Center => TextAlignment.Center,
                SkinTextAlign.Right => TextAlignment.Right,
                _ => TextAlignment.Left,
            },
            IsHitTestVisible = false,
        };

        SkinPanels.SetFont(text, skin, element);

        _updates.Add(() => text.Text = _state.Text(element.Bind!) is { Length: > 0 } value ? value : element.Empty);

        return text;
    }

    private Control CreateProgress(Skin skin, SkinElement element)
    {
        var image = new Image
        {
            Source = skin.Image(element.Image!),
            Stretch = Stretch.Fill,
            IsHitTestVisible = false,
        };

        _updates.Add(() => image.Clip = new RectangleGeometry(
            new Rect(0, 0, element.Rect[2] * _state.Progress(element.Bind!), element.Rect[3])));

        return image;
    }
}
