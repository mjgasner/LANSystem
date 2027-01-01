using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;

namespace LANCommander.Launcher.Skins;

/// <summary>A list's scroll thumb drawn from a skin's image, along a track the artwork already has.</summary>
internal sealed class SkinScrollThumb : Control
{
    private readonly ListBox _list;
    private readonly Bitmap _image;
    private readonly double _height;

    private ScrollViewer? _scroll;

    /// <summary>Where on the thumb a drag took hold. Null when not dragging.</summary>
    private double? _grip;

    public SkinScrollThumb(ListBox list, Bitmap image, double imageScale)
    {
        _list = list;
        _image = image;
        _height = image.PixelSize.Height / imageScale;

        Cursor = new Cursor(StandardCursorType.Hand);

        _list.LayoutUpdated += (_, _) => FollowScroll();
    }

    private double Range => _scroll == null ? 0 : Math.Max(0, _scroll.Extent.Height - _scroll.Viewport.Height);

    private double Travel => Math.Max(1, Bounds.Height - _height);

    private double Top => Range <= 0 ? 0 : Math.Clamp(_scroll!.Offset.Y / Range, 0, 1) * Travel;

    public override void Render(DrawingContext context)
    {
        // So the whole track can be clicked
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));

        if (Range > 0)
            context.DrawImage(_image, new Rect(0, Top, Bounds.Width, _height));
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);

        if (Range <= 0 || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;

        var y = e.GetPosition(this).Y;

        // On the thumb it's dragged from there; elsewhere on the track it jumps to the pointer
        _grip = y >= Top && y <= Top + _height ? y - Top : _height / 2;

        e.Pointer.Capture(this);
        e.Handled = true;

        MoveTo(y);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);

        if (_grip != null)
            MoveTo(e.GetPosition(this).Y);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);

        _grip = null;
        e.Pointer.Capture(null);
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);

        _grip = null;
    }

    private void MoveTo(double y) =>
        _scroll!.Offset = _scroll.Offset.WithY(Math.Clamp((y - _grip!.Value) / Travel, 0, 1) * Range);

    private void FollowScroll()
    {
        if (_scroll == null && _list.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault() is { } scroll)
        {
            _scroll = scroll;
            _scroll.ScrollChanged += (_, _) => InvalidateVisual();

            InvalidateVisual();
        }
    }
}
