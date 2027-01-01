using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using LANCommander.Launcher.ViewModels;
using LANCommander.SDK.Models;
using Key = Avalonia.Input.Key;

namespace LANCommander.Launcher.Skins;

/// <summary>The live chat with everyone on the server: what was said, and a line to answer on.</summary>
internal sealed class SkinChat : DockPanel
{
    /// <summary>The line to type on, which the skin's artwork has a place for along the bottom.</summary>
    private const double InputHeight = 34;

    private static readonly string[] AvatarColors = ["#3F7BE8", "#9B54DC", "#1FA3A8", "#D8638B", "#5C6BE0", "#C98A2B"];

    private readonly SkinState _state;
    private readonly TextBox _input;
    private readonly ScrollViewer _scroll;

    private Window? _window;
    private bool _opened;

    public SkinChat(Skin skin, SkinElement element, SkinState state)
    {
        _state = state;

        var color = Brush(element.Color);
        var accent = Brush(element.Accent ?? element.Color);

        _input = SkinPanels.CreateInput(skin, element, "Message everyone...", 1000, out var hint);
        _input.Bind(TextBox.TextProperty, new Binding(nameof(ChatWindowViewModel.RoomInput), BindingMode.TwoWay));
        _input.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter)
                return;

            Send();
            e.Handled = true;
        };

        AutomationProperties.SetName(_input, "Message everyone");

        var send = new Button
        {
            Cursor = new Cursor(StandardCursorType.Hand),
            Padding = new Thickness(10, 0),
            VerticalAlignment = VerticalAlignment.Stretch,
            Template = new FuncControlTemplate<Button>((_, _) => new Border
            {
                Background = Brushes.Transparent,
                Padding = new Thickness(10, 0, 4, 0),
                Child = Label(skin, element, "Send", accent, bold: true),
            }),
        };

        send.Click += (_, _) => Send();
        send.Bind(OpacityProperty, new Binding(nameof(ChatWindowViewModel.RoomInput)) { Converter = new FuncValueConverter<string?, double>(t => string.IsNullOrWhiteSpace(t) ? 0.5 : 1) });
        SetDock(send, Dock.Right);

        var line = new DockPanel { Height = InputHeight, Margin = new Thickness(16, 0, 10, 0), Children = { send, new Panel { Children = { _input, hint } } } };
        SetDock(line, Dock.Bottom);

        // Typing, or what went wrong. Keeps its line while empty, so the messages stay put.
        var note = Label(skin, element, null, accent);
        note.FontSize = element.FontSize * 0.8;
        note.Height = element.FontSize * 1.5;
        note.Bind(TextBlock.TextProperty, new MultiBinding
        {
            Bindings = { new Binding(nameof(ChatWindowViewModel.RoomProblem)), new Binding("Room.TypingText") },
            Converter = new FuncMultiValueConverter<object?, string?>(v => v.OfType<string>().FirstOrDefault()),
        });
        SetDock(note, Dock.Bottom);

        ItemsControl Messages(string path)
        {
            var list = new ItemsControl { ItemTemplate = new FuncDataTemplate<ChatMessageGroup>((_, _) => CreateGroup(skin, element, color, accent)) };
            list.Bind(ItemsControl.ItemsSourceProperty, new Binding(path));

            return list;
        }

        var empty = Label(skin, element, "No messages yet. Say hello!", color);
        empty.Opacity = 0.7;
        empty.Bind(IsVisibleProperty, new Binding("Room.MessageGroups.Count") { FallbackValue = true, Converter = new FuncValueConverter<int, bool>(count => count == 0) });

        _scroll = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            // The newest at the bottom, also while there are only a few
            Content = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Children = { empty, Messages(nameof(ChatWindowViewModel.EarlierInRoom)), Messages("Room.MessageGroups") } },
        };

        // Follows the conversation, unless the user has gone back to read something
        _scroll.ScrollChanged += (_, e) =>
        {
            if (e.ExtentDelta.Y != 0 && _scroll.Offset.Y + _scroll.Viewport.Height >= _scroll.Extent.Height - e.ExtentDelta.Y - 30)
                _scroll.ScrollToEnd();
        };

        Children.Add(line);
        Children.Add(note);
        Children.Add(_scroll);
    }

    public void FocusInput() => _input.Focus();

    public void Update()
    {
        var chat = _state.Chat;

        if (!ReferenceEquals(DataContext, chat))
        {
            DataContext = chat;
            _opened = false;
        }

        IsEnabled = chat != null && _state.Is(SkinCondition.Online);

        if (chat != null && IsEnabled && !_opened)
        {
            _opened = true;
            _ = chat.OpenRoomAsync();
        }

        UpdateOnShow();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        _window = e.Root as Window;

        if (_window != null)
            _window.PropertyChanged += OnWindowChanged;

        UpdateOnShow();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);

        if (_window != null)
            _window.PropertyChanged -= OnWindowChanged;

        _window = null;
        UpdateOnShow();
    }

    private void OnWindowChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == WindowBase.IsActiveProperty)
            UpdateOnShow();
    }

    private void UpdateOnShow()
    {
        if (DataContext is ChatWindowViewModel chat)
            chat.IsRoomOnShow = _window?.IsActive == true && IsEffectivelyVisible;
    }

    private void Send()
    {
        if (DataContext is ChatWindowViewModel chat && chat.SendToRoomCommand.CanExecute(null))
            chat.SendToRoomCommand.Execute(null);

        _scroll.ScrollToEnd();
    }

    private static Control CreateGroup(Skin skin, SkinElement element, IBrush color, IBrush accent)
    {
        var size = element.FontSize * 1.9;

        var initial = Label(skin, element, null, Brushes.White, bold: true);
        initial.HorizontalAlignment = HorizontalAlignment.Center;
        initial.Bind(TextBlock.TextProperty, new Binding(nameof(ChatMessageGroup.UserName)) { Converter = new FuncValueConverter<string?, string>(n => string.IsNullOrEmpty(n) ? "?" : n[..1].ToUpperInvariant()) });

        var avatar = new Border { Width = size, Height = size, CornerRadius = new CornerRadius(size / 2), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 11, 0), Child = initial };
        avatar.Bind(Border.BackgroundProperty, new Binding(nameof(ChatMessageGroup.UserId)) { Converter = new FuncValueConverter<Guid, IBrush>(id => Brush(AvatarColors[id.ToByteArray().Sum(b => b) % AvatarColors.Length])) });
        SetDock(avatar, Dock.Left);

        var name = Label(skin, element, null, accent, bold: true);
        name.Bind(TextBlock.TextProperty, new Binding(nameof(ChatMessageGroup.UserName)));
        name.MaxWidth = element.Rect[2] * 0.6;

        var time = Label(skin, element, null, color);
        time.FontSize = element.FontSize * 0.78;
        time.Opacity = 0.65;
        time.Bind(TextBlock.TextProperty, new Binding(nameof(ChatMessageGroup.StartedOn)) { Converter = new FuncValueConverter<DateTimeOffset, string>(Time) });

        var messages = new ItemsControl
        {
            ItemTemplate = new FuncDataTemplate<ChatMessage>((_, _) =>
            {
                var text = new SelectableTextBlock { FontSize = element.FontSize, Foreground = color, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 1, 0, 0) };
                SkinPanels.SetFont(text, skin, element);
                text.Bind(TextBlock.TextProperty, new Binding(nameof(ChatMessage.Content)));

                return text;
            }),
        };
        messages.Bind(ItemsControl.ItemsSourceProperty, new Binding(nameof(ChatMessageGroup.Messages)));

        return new DockPanel
        {
            Margin = new Thickness(0, 0, 8, 11),
            Children =
            {
                avatar,
                new StackPanel { Children = { new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { name, time } }, messages } },
            },
        };
    }

    private static string Time(DateTimeOffset at)
    {
        var local = at.ToLocalTime();

        return local.Date == DateTime.Today ? $"{local:t}" : $"{local:MMM d}, {local:t}";
    }

    private static TextBlock Label(Skin skin, SkinElement element, string? text, IBrush brush, bool bold = false)
    {
        var label = new TextBlock { Text = text, FontSize = element.FontSize, Foreground = brush, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };

        SkinPanels.SetFont(label, skin, element);

        if (bold)
            label.FontWeight = FontWeight.Bold;

        return label;
    }

    private static IBrush Brush(string color) => new SolidColorBrush(Color.Parse(color));
}
