using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace LANCommander.Launcher.Skins;

/// <summary>A skin's buttons, text and progress bars, laid over the launcher's pages.</summary>
internal sealed class SkinLayer : Canvas, IDisposable
{
    private readonly SkinState _state;
    private readonly List<Action> _updates = [];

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
                SkinElementType.Text => CreateText(element),
                _ => CreateProgress(skin, element),
            };

            SetLeft(control, element.Rect[0]);
            SetTop(control, element.Rect[1]);
            control.Width = element.Rect[2];
            control.Height = element.Rect[3];

            Children.Add(control);
        }

        _state.Changed += Update;
        Update();
    }

    public void Dispose() => _state.Changed -= Update;

    private void Update()
    {
        foreach (var update in _updates)
            update();
    }

    private Control CreateButton(Skin skin, SkinElement element)
    {
        var button = new SkinButton(skin, element);

        button.Click += (_, _) =>
        {
            // Commands are looked up per click: the shell's are the same objects the standard buttons use
            if (_state.Command(button.Action) is { } command)
            {
                if (command.CanExecute(null))
                    command.Execute(null);
            }
            else if (button.Action == SkinActions.Back)
                _state.GoBack();
            else
                WindowActionRequested?.Invoke(button);
        };

        _updates.Add(() =>
        {
            button.IsEnabled = _state.IsEnabled(button.Action);
            button.IsSelected = _state.IsSelected(button.Action);
        });

        return button;
    }

    private Control CreateText(SkinElement element)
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
            Classes = { "Mono" },
        };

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
