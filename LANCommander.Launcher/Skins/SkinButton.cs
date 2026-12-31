using System;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Rendering;

namespace LANCommander.Launcher.Skins;

/// <summary>
/// A button drawn from a skin's images and clickable only inside its shape. Still a real button, so the
/// keyboard, gamepad navigation and screen readers work as they do on the standard ones.
/// </summary>
internal sealed class SkinButton : Button, ICustomHitTest
{
    private static readonly IPen FocusPen = new Pen(Brushes.White, 2);

    private readonly Skin _skin;
    private readonly SkinElement _element;
    private readonly Geometry? _shape;

    private bool _isSelected;
    private bool _focusVisible;

    // Not Button's own key, which would bring the theme's background and padding with it
    protected override Type StyleKeyOverride => typeof(SkinButton);

    public string Action => _element.Action!;

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value)
                return;

            _isSelected = value;
            InvalidateVisual();
        }
    }

    public SkinButton(Skin skin, SkinElement element)
    {
        _skin = skin;
        _element = element;

        if (element.Shape != null)
        {
            _shape = Geometry.Parse(element.Shape);
            _shape.Transform = new TranslateTransform(-element.Rect[0], -element.Rect[1]);
        }

        Focusable = true;
        Cursor = new Cursor(StandardCursorType.Hand);

        AutomationProperties.SetName(this, element.Label);
        ToolTip.SetTip(this, element.Label);
    }

    public bool HitTest(Point point) => _shape?.FillContains(point) ?? new Rect(Bounds.Size).Contains(point);

    public override void Render(DrawingContext context)
    {
        context.DrawImage(_skin.Image(CurrentImage()), new Rect(Bounds.Size));

        if (!_focusVisible)
            return;

        if (_shape != null)
            context.DrawGeometry(null, FocusPen, _shape);
        else
            context.DrawRectangle(FocusPen, new Rect(Bounds.Size).Deflate(1));
    }

    protected override void OnGotFocus(GotFocusEventArgs e)
    {
        base.OnGotFocus(e);

        _focusVisible = e.NavigationMethod is NavigationMethod.Tab or NavigationMethod.Directional;
        InvalidateVisual();
    }

    protected override void OnLostFocus(Avalonia.Interactivity.RoutedEventArgs e)
    {
        base.OnLostFocus(e);

        _focusVisible = false;
        InvalidateVisual();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == IsPressedProperty || change.Property == IsPointerOverProperty || change.Property == IsEffectivelyEnabledProperty)
            InvalidateVisual();
    }

    private string CurrentImage()
    {
        var state = !IsEffectivelyEnabled ? "disabled"
            : IsPressed ? "pressed"
            : IsPointerOver ? "hover"
            : IsSelected ? "selected"
            : "normal";

        return _element.Images!.GetValueOrDefault(state) ?? _element.Images!["normal"];
    }
}
