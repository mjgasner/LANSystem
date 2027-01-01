using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using LANCommander.Launcher.Controls;
using LANCommander.Launcher.ViewModels;
using LANCommander.Launcher.ViewModels.Components;

namespace LANCommander.Launcher.Skins;

/// <summary>The live panels a skin may place: lists, the search box and the cover. Each fills the element's rect.</summary>
internal static class SkinPanels
{
    private static readonly IBrush HoverBrush = new SolidColorBrush(Colors.White, 0.08);
    private static readonly IBrush LineBrush = new SolidColorBrush(Colors.White, 0.08);
    private static readonly IBrush TrackBrush = new SolidColorBrush(Colors.White, 0.07);

    /// <param name="updates">Run whenever the launcher's state may have changed.</param>
    public static Control Create(Skin skin, SkinElement element, SkinState state, List<Action> updates, SkinAnimator animator) => element.View switch
    {
        SkinViews.DownloadRing => CreateRing(skin, element, state, updates, animator),
        SkinViews.Chat => CreateChat(skin, element, state, updates),
        SkinViews.DownloadGraph => CreateGraph(element, state, updates, animator),
        SkinViews.LibraryList => CreateLibrary(skin, element, state, updates),
        SkinViews.LibrarySearch => CreateSearch(skin, element, state, updates),
        SkinViews.GameCover => CreateCover(skin, element, state, updates),
        SkinViews.Playing => CreateRows(skin, element, "Nobody is in a game right now", updates, () => state.Playing
            .Select(p => new Row(p.GameId, p.UserName, p.GameTitle, null)).ToList(), state),
        SkinViews.MostPlayed => CreateRows(skin, element, "Nothing played yet", updates, () =>
        {
            var games = state.History.Where(g => g.Played.TotalMinutes >= 1).OrderByDescending(g => g.Played).ToList();

            return games.Select(g => new Row(g.Id, g.Title, SkinPlayHistory.Hours(g.Played), g.Played / games[0].Played)).ToList();
        }, state),
        SkinViews.Favorites => CreateRows(skin, element, "Star a game to keep it here", updates, () => (state.Library?.FavoriteGames ?? [])
            .Select(g => new Row(g.Id, g.Title, g.IsInstalled ? null : "Get", null)).ToList(), state, scrolls: true),
        _ => CreateRows(skin, element, "Nothing played yet", updates, () => state.History
            .Select(g => new Row(g.Id, g.Title, SkinPlayHistory.When(g.LastPlayed, state.Now), null)).ToList(), state),
    };

    /// <summary>The skin's font, or the launcher's monospace one for a skin without.</summary>
    public static void SetFont(TextBlock text, Skin skin, SkinElement element)
    {
        if (skin.Font is { } font)
            text.FontFamily = font;
        else
            text.Classes.Add("Mono");

        if (element.Bold)
            text.FontWeight = FontWeight.Bold;

        if (element.Italic)
            text.FontStyle = FontStyle.Italic;
    }

    public static MenuFlyout CreateFilterMenu(LibraryViewModel library)
    {
        var menu = new MenuFlyout { Placement = PlacementMode.BottomEdgeAlignedLeft };

        MenuItem Item(string header, bool isChecked, Action choose)
        {
            var item = new MenuItem { Header = header, ToggleType = MenuItemToggleType.Radio, IsChecked = isChecked };
            item.Click += (_, _) => choose();

            return item;
        }

        menu.Items.Add(Item("All Games", library.SelectedGenre == null && !library.ShowInstalledOnly && !library.ShowFavoritesOnly, () =>
        {
            library.SelectedGenre = null;
            library.ShowInstalledOnly = false;
            library.ShowFavoritesOnly = false;
        }));

        menu.Items.Add(Item("Favorites", library.ShowFavoritesOnly, () => library.ShowFavoritesOnly = !library.ShowFavoritesOnly));

        menu.Items.Add(Item("Installed", library.ShowInstalledOnly, () => library.ShowInstalledOnly = !library.ShowInstalledOnly));

        if (library.AvailableGenres.Count > 0)
            menu.Items.Add(new Separator());

        foreach (var genre in library.AvailableGenres)
            menu.Items.Add(Item(genre.Name, library.SelectedGenre == genre, () => library.SelectedGenre = genre));

        return menu;
    }

    private static IBrush Brush(string color) => new SolidColorBrush(Color.Parse(color));

    private static TextBlock Text(Skin skin, SkinElement element, string? text = null)
    {
        var block = new TextBlock
        {
            Text = text,
            FontSize = element.FontSize,
            Foreground = Brush(element.Color),
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };

        SetFont(block, skin, element);

        return block;
    }

    // ── Library ──────────────────────────────────────────────────────────────

    private static Control CreateLibrary(Skin skin, SkinElement element, SkinState state, List<Action> updates)
    {
        var accent = Brush(element.Accent ?? element.Color);
        var color = Brush(element.Color);

        Image Mark(string name) => new()
        {
            Source = element.Images?.GetValueOrDefault(name) is { } file ? skin.Image(file) : null,
            Width = element.FontSize + 3,
            Height = element.FontSize + 3,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var list = new ListBox
        {
            Background = Brushes.Transparent,
            BorderThickness = default,
            Padding = default,
            SelectionMode = SelectionMode.Single,
            ItemsPanel = new FuncTemplate<Panel?>(() => new VirtualizingStackPanel()),
            ItemTemplate = new FuncDataTemplate<GameItemViewModel>((_, _) =>
            {
                var icon = new Image { Width = element.RowHeight - 3, Height = element.RowHeight - 3, Margin = new Thickness(2, 0, 10, 0) };
                icon.Bind(AsyncImage.SourceProperty, new Binding(nameof(GameItemViewModel.IconPath)));
                AsyncImage.SetDecodeWidth(icon, 48);

                var title = Text(skin, element);
                title.Bind(TextBlock.TextProperty, new Binding(nameof(GameItemViewModel.Title)));
                title.Bind(ToolTip.TipProperty, new Binding(nameof(GameItemViewModel.Title)));
                title.Bind(TextBlock.ForegroundProperty, new Binding("IsSelected")
                {
                    RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor) { AncestorType = typeof(ListBoxItem) },
                    Converter = new Avalonia.Data.Converters.FuncValueConverter<bool, IBrush>(selected => selected ? accent : color),
                });

                var installed = Mark("installed");
                installed.Bind(Visual.IsVisibleProperty, new Binding(nameof(GameItemViewModel.IsInstalled)));
                var missing = Mark("missing");
                missing.Bind(Visual.IsVisibleProperty, new Binding("!" + nameof(GameItemViewModel.IsInstalled)));

                var status = Text(skin, element);
                status.Width = element.FontSize * 4.1;
                status.Margin = new Thickness(6, 0, 4, 0);
                status.Bind(TextBlock.TextProperty, new MultiBinding
                {
                    Bindings = { new Binding(nameof(GameItemViewModel.IsInstalled)), new Binding(nameof(GameItemViewModel.IsUpdateAvailable)) },
                    Converter = new Avalonia.Data.Converters.FuncMultiValueConverter<bool, string>(v => v.ToList() switch
                    {
                        [true, true] => "Update",
                        [true, _] => "Installed",
                        _ => "Get",
                    }),
                });

                var right = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 0, 0), Children = { new Panel { Children = { installed, missing } }, status } };
                DockPanel.SetDock(right, Dock.Right);
                DockPanel.SetDock(icon, Dock.Left);

                var line = new Border { Height = 1, Background = LineBrush };
                DockPanel.SetDock(line, Dock.Bottom);

                return new DockPanel { Name = "Row", Background = Brushes.Transparent, Children = { line, right, icon, title } };
            }),
            ItemContainerTheme = new ControlTheme(typeof(ListBoxItem))
            {
                Setters =
                {
                    new Setter(Layoutable.HeightProperty, element.RowHeight),
                    new Setter(InputElement.CursorProperty, new Cursor(StandardCursorType.Hand)),
                    new Setter(InputElement.FocusableProperty, true),
                    new Setter(AutomationProperties.NameProperty, new Binding(nameof(GameItemViewModel.Title))),
                    new Setter(GameContextMenu.IsEnabledProperty, true),
                },
            },
        };

        // A style of the list's own, because the launcher's style for list rows wins over a theme
        list.Styles.Add(new Style(x => x.OfType<ListBoxItem>())
        {
            Setters =
            {
                new Setter(TemplatedControl.TemplateProperty, new FuncControlTemplate<ListBoxItem>((item, _) =>
                {
                    var hover = new Border { Background = HoverBrush, CornerRadius = new CornerRadius(6) };
                    hover.Bind(Visual.IsVisibleProperty, item[!InputElement.IsPointerOverProperty]);

                    var selected = new Image { Stretch = Stretch.Fill, Source = element.Images?.GetValueOrDefault("selected") is { } file ? skin.Image(file) : null };
                    selected.Bind(Visual.IsVisibleProperty, item[!ListBoxItem.IsSelectedProperty]);

                    return new Panel
                    {
                        Background = Brushes.Transparent,
                        Children =
                        {
                            hover,
                            selected,
                            new ContentPresenter
                            {
                                [!ContentPresenter.ContentProperty] = item[!ContentControl.ContentProperty],
                                [!ContentPresenter.ContentTemplateProperty] = item[!ContentControl.ContentTemplateProperty],
                                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                                VerticalContentAlignment = VerticalAlignment.Stretch,
                            },
                        },
                    };
                })),
            },
        });

        ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
        ScrollViewer.SetVerticalScrollBarVisibility(list, ScrollBarVisibility.Hidden);
        AutomationProperties.SetName(list, "Library");

        // Keys and the gamepad move the highlight, and the game on show follows it
        list.Bind(ItemsControl.ItemsSourceProperty, new Binding(nameof(LibraryViewModel.Games)));
        list.Bind(SelectingItemsControl.SelectedItemProperty, new Binding(nameof(LibraryViewModel.SelectedGame), BindingMode.TwoWay));

        // Previous, next and random choose games that may be out of sight
        list.SelectionChanged += (_, _) =>
        {
            if (list.SelectedItem != null)
                list.ScrollIntoView(list.SelectedIndex);
        };

        updates.Add(() =>
        {
            if (!ReferenceEquals(list.DataContext, state.Library))
                list.DataContext = state.Library;

            // The list drops a selection made while it is being refilled
            if (state.Library is { SelectedGame: { } selected } library && !ReferenceEquals(list.SelectedItem, selected) && library.Games.Contains(selected))
                list.SetCurrentValue(SelectingItemsControl.SelectedItemProperty, selected);
        });

        if (element.Insets is { Length: > 0 } insets)
            list.LayoutUpdated += (_, _) => Indent(list, insets);

        if (element.Scroll == null)
            return list;

        var thumb = new SkinScrollThumb(list, skin.Image(element.Images!["thumb"]), skin.ImageScale)
        {
            Width = element.Scroll[2],
            Height = element.Scroll[3],
        };

        Canvas.SetLeft(thumb, element.Scroll[0] - element.Rect[0]);
        Canvas.SetTop(thumb, element.Scroll[1] - element.Rect[1]);

        list.Width = element.Rect[2];
        list.Height = element.Rect[3];

        return new Canvas { Children = { list, thumb } };
    }

    /// <summary>Starts each row where the panel's edge is at its height.</summary>
    private static void Indent(ListBox list, double[][] insets)
    {
        foreach (var container in list.GetRealizedContainers())
        {
            if (container.GetVisualChildren().FirstOrDefault() is not Layoutable row || container.TranslatePoint(new Point(0, container.Bounds.Height / 2), list) is not { } at)
                continue;

            var inset = Math.Round(InsetAt(insets, at.Y));

            // Setting it asks for another layout, which then finds nothing left to change
            if (row.Margin.Left != inset)
                row.Margin = new Thickness(inset, 0, 0, 0);
        }
    }

    internal static double InsetAt(double[][] insets, double y)
    {
        if (y <= insets[0][0])
            return insets[0][1];

        for (var i = 1; i < insets.Length; i++)
        {
            var (from, to) = (insets[i - 1], insets[i]);

            if (y <= to[0] && to[0] > from[0])
                return from[1] + (to[1] - from[1]) * (y - from[0]) / (to[0] - from[0]);
        }

        return insets[^1][1];
    }

    private static Control CreateSearch(Skin skin, SkinElement element, SkinState state, List<Action> updates)
    {
        var box = CreateInput(skin, element, "Search games...", 100, out var hint);

        AutomationProperties.SetName(box, "Search games");

        box.Bind(TextBox.TextProperty, new Binding(nameof(LibraryViewModel.SearchText), BindingMode.TwoWay));

        box.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape || string.IsNullOrEmpty(box.Text))
                return;

            box.Text = string.Empty;
            e.Handled = true;
        };

        updates.Add(() =>
        {
            if (!ReferenceEquals(box.DataContext, state.Library))
                box.DataContext = state.Library;
        });

        return new Panel { Children = { box, hint } };
    }

    /// <param name="hint">Goes over the box, and shows while it's empty.</param>
    internal static TextBox CreateInput(Skin skin, SkinElement element, string prompt, int maxLength, out TextBlock hint)
    {
        var shown = Text(skin, element, prompt);
        shown.IsHitTestVisible = false;
        shown.Opacity = 0.75;

        var box = new TextBox
        {
            FontSize = element.FontSize,
            FontFamily = shown.FontFamily,
            Foreground = Brush(element.Color),
            CaretBrush = Brush(element.Accent ?? element.Color),
            Background = Brushes.Transparent,
            VerticalContentAlignment = VerticalAlignment.Center,
            MaxLength = maxLength,
            // Its own template: the theme's draws a box, and the artwork already has one
            Template = new FuncControlTemplate<TextBox>((owner, scope) =>
            {
                var presenter = new TextPresenter
                {
                    Name = "PART_TextPresenter",
                    VerticalAlignment = VerticalAlignment.Center,
                    [!TextPresenter.CaretIndexProperty] = owner[!TextBox.CaretIndexProperty],
                    [!TextPresenter.SelectionStartProperty] = owner[!TextBox.SelectionStartProperty],
                    [!TextPresenter.SelectionEndProperty] = owner[!TextBox.SelectionEndProperty],
                    [!TextPresenter.CaretBrushProperty] = owner[!TextBox.CaretBrushProperty],
                    SelectionBrush = new SolidColorBrush(Colors.White, 0.3),
                    [!!TextPresenter.TextProperty] = owner[!!TextBox.TextProperty],
                };

                var scroll = new ScrollViewer
                {
                    Name = "PART_ScrollViewer",
                    Content = presenter,
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                };

                presenter.RegisterInNameScope(scope);
                scroll.RegisterInNameScope(scope);

                return new Panel { Background = Brushes.Transparent, Children = { scroll } };
            }),
        };

        box.PropertyChanged += (_, e) =>
        {
            if (e.Property == TextBox.TextProperty)
                shown.IsVisible = string.IsNullOrEmpty(box.Text);
        };

        hint = shown;

        return box;
    }

    private static Control CreateChat(Skin skin, SkinElement element, SkinState state, List<Action> updates)
    {
        var chat = new SkinChat(skin, element, state);

        updates.Add(chat.Update);

        return chat;
    }

    // ── Downloads ────────────────────────────────────────────────────────────

    private static Control CreateRing(Skin skin, SkinElement element, SkinState state, List<Action> updates, SkinAnimator animator)
    {
        var ring = new SkinRing(skin, element);

        updates.Add(() => ring.Set(state.DownloadProgress));
        animator.Add(ring.Show);

        return ring;
    }

    private static Control CreateGraph(SkinElement element, SkinState state, List<Action> updates, SkinAnimator animator)
    {
        var graph = new SkinSpeedGraph(element);

        updates.Add(() => graph.Set(state.DownloadSpeeds));
        animator.Add(graph.Show);

        return graph;
    }

    // ── Cover ────────────────────────────────────────────────────────────────

    private static Control CreateCover(Skin skin, SkinElement element, SkinState state, List<Action> updates)
    {
        // A game's wide background picture fills the opening. Without one the whole cover, mostly an upright box,
        // sits on a blurred copy of itself.
        var fill = new Image { Stretch = Stretch.UniformToFill, Opacity = 0.55, Effect = new BlurEffect { Radius = 24 } };
        var background = new Image { Stretch = Stretch.UniformToFill };
        var cover = new Image { Stretch = Stretch.Uniform, Margin = new Thickness(0, element.Rect[3] * 0.05) };
        var title = Text(skin, element);

        title.FontSize = element.FontSize;
        title.TextWrapping = TextWrapping.Wrap;
        title.TextAlignment = TextAlignment.Center;
        title.HorizontalAlignment = HorizontalAlignment.Center;
        title.Margin = new Thickness(element.Rect[2] * 0.15, 0);

        AsyncImage.SetDecodeWidth(fill, 320);
        AsyncImage.SetDecodeWidth(background, (int)(element.Rect[2] * 2));
        AsyncImage.SetDecodeHeight(cover, (int)(element.Rect[3] * 1.5));

        RenderOptions.SetBitmapInterpolationMode(cover, Avalonia.Media.Imaging.BitmapInterpolationMode.HighQuality);

        var panel = new Panel
        {
            Background = Brushes.Black,
            ClipToBounds = true,
            Cursor = new Cursor(StandardCursorType.Hand),
            Children = { fill, cover, background, title },
        };

        if (element.Shape != null)
        {
            var shape = Geometry.Parse(element.Shape);
            shape.Transform = new TranslateTransform(-element.Rect[0], -element.Rect[1]);
            panel.Clip = shape;
        }

        panel.Tapped += (_, _) =>
        {
            if (state.IsEnabled(SkinActions.GamePage))
                state.Run(SkinActions.GamePage);
        };

        updates.Add(() =>
        {
            var game = state.Game;
            var coverPath = game?.CoverPath is { Length: > 0 } path ? path : null;

            var backgroundPath = game?.BackgroundPath is { Length: > 0 } wide ? wide : null;

            AsyncImage.SetSource(background, backgroundPath);
            AsyncImage.SetSource(cover, backgroundPath == null ? coverPath : null);
            AsyncImage.SetSource(fill, backgroundPath == null ? coverPath : null);

            title.Text = game?.Title;
            title.IsVisible = (backgroundPath ?? coverPath) == null;
        });

        return panel;
    }

    // ── Short lists ──────────────────────────────────────────────────────────

    /// <param name="Share">Drawn as a bar when set, from 0 to 1.</param>
    private sealed record Row(Guid GameId, string Title, string? Detail, double? Share);

    /// <summary>As many rows as fit, or all of them if the panel scrolls, each opening its game.</summary>
    private static Control CreateRows(Skin skin, SkinElement element, string empty, List<Action> updates, Func<IReadOnlyList<Row>> read, SkinState state, bool scrolls = false)
    {
        var panel = new StackPanel();
        var fits = Math.Max(1, (int)(element.Rect[3] / element.RowHeight));

        if (scrolls)
            fits = int.MaxValue;

        IReadOnlyList<Row>? shown = null;

        updates.Add(() =>
        {
            var rows = read().Take(fits).ToList();

            if (shown != null && rows.SequenceEqual(shown))
                return;

            shown = rows;
            panel.Children.Clear();

            if (rows.Count == 0)
            {
                var text = Text(skin, element, empty);
                text.Opacity = 0.7;
                text.Height = element.RowHeight;
                panel.Children.Add(text);
            }

            for (var i = 0; i < rows.Count; i++)
                panel.Children.Add(CreateRow(skin, element, rows[i], i, state));
        });

        if (scrolls)
            return new ScrollViewer { Content = panel, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden };

        return panel;
    }

    private static Control CreateRow(Skin skin, SkinElement element, Row row, int index, SkinState state)
    {
        var accent = Brush(element.Accent ?? element.Color);
        var first = index == 0 && row.Share != null;

        var title = Text(skin, element, row.Title);
        var detail = Text(skin, element, row.Detail);

        detail.Margin = new Thickness(10, 0, 0, 0);
        detail.TextAlignment = TextAlignment.Right;

        if (first)
            title.Foreground = accent;
        else if (row.Share == null)
            detail.Opacity = 0.8;

        var content = new DockPanel { Children = { detail } };
        DockPanel.SetDock(detail, Dock.Right);

        if (row.Share is { } share)
        {
            var width = Math.Round(element.Rect[2] * 0.37);
            var bar = new Panel
            {
                Width = width,
                Height = element.FontSize * 0.8,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 0, 0),
                Children =
                {
                    new Border { Background = TrackBrush, CornerRadius = new CornerRadius(3) },
                    new Border
                    {
                        Background = first ? accent : Brush(element.Color),
                        Opacity = first ? 1 : 0.55,
                        CornerRadius = new CornerRadius(3),
                        HorizontalAlignment = HorizontalAlignment.Left,
                        Width = Math.Max(4, width * share),
                    },
                },
            };

            detail.Width = element.FontSize * 3.4;
            content.Children.Add(bar);
            DockPanel.SetDock(bar, Dock.Right);
        }

        content.Children.Add(title);

        var line = new Border { BorderBrush = LineBrush, BorderThickness = new Thickness(0, 0, 0, 1), Child = content, Background = Brushes.Transparent };

        var button = new Button
        {
            Height = element.RowHeight,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Cursor = new Cursor(StandardCursorType.Hand),
            // The theme's template would bring its own padding and background
            Template = new FuncControlTemplate<Button>((owner, _) =>
            {
                var hover = new Border { Background = HoverBrush, CornerRadius = new CornerRadius(4) };
                hover.Bind(Visual.IsVisibleProperty, owner[!InputElement.IsPointerOverProperty]);

                return new Panel { Children = { hover, line } };
            }),
        };

        AutomationProperties.SetName(button, $"{row.Title}, {row.Detail}");
        ToolTip.SetTip(button, row.Title);

        button.Click += (_, _) => state.Open(row.GameId);

        return button;
    }
}
