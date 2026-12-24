using System.Numerics;
using Apex.Design;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace Apex.UI;

// Drag to reorder the slots of a vertical StackPanel. The pointer is taken over only after it has moved, so a plain click still reaches the card.
// ListView's own reordering can't be used: a card is a button, and buttons swallow the press ListView needs to start a drag.
internal sealed class CardReorder
{
    private const double DragThreshold = 6;
    private const double ScrollEdge = 40;
    private const double ScrollStep = 6;
    private static readonly TimeSpan SettleTime = TimeSpan.FromMilliseconds(Motion.MakeRoomMs);

    private readonly StackPanel _panel;
    private readonly ScrollViewer _scroller;
    private readonly Func<bool> _enabled;
    private readonly Action<int, int> _moved;
    private UIElement? _pressed;
    private UIElement? _dragged;
    private double _startY;
    private double _pointerInView;
    private int _target;

    public CardReorder(StackPanel panel, ScrollViewer scroller, Func<bool> enabled, Action<int, int> moved)
    {
        (_panel, _scroller, _enabled, _moved) = (panel, scroller, enabled, moved);
        panel.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler(OnPressed), true);
        panel.AddHandler(UIElement.PointerMovedEvent, new PointerEventHandler(OnMoved), true);
        panel.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler(OnReleased), true);
        panel.AddHandler(UIElement.PointerCaptureLostEvent, new PointerEventHandler(OnCaptureLost), true);
        panel.Unloaded += (_, _) => Finish(false);
    }

    // The slot under the pointer while it is being dragged.
    public UIElement? Dragged => _dragged;

    // Moves a slot and lets every slot glide from where it was drawn to its new place.
    public void Move(int from, int to)
    {
        var slots = _panel.Children.Skip(Math.Min(from, to)).Take(Math.Abs(from - to) + 1).ToList();
        var before = slots.Select(slot => slot.ActualOffset.Y + slot.Translation.Y).ToList();
        _panel.Children.Move((uint)from, (uint)to);
        _panel.UpdateLayout();
        for (var i = 0; i < slots.Count; i++)
        {
            SetShift(slots[i], before[i] - slots[i].ActualOffset.Y, false);
            SetShift(slots[i], 0, true);
        }
    }

    private void OnPressed(object sender, PointerRoutedEventArgs e)
    {
        // Touch drags scroll the list.
        if (_dragged is not null || !_enabled() || e.Pointer.PointerDeviceType == PointerDeviceType.Touch) return;
        if (!e.GetCurrentPoint(_panel).Properties.IsLeftButtonPressed) return;
        _pressed = SlotOf(e.OriginalSource as DependencyObject);
        _startY = e.GetCurrentPoint(_panel).Position.Y;
    }

    private void OnMoved(object sender, PointerRoutedEventArgs e)
    {
        if (_pressed is null) return;
        if (!e.GetCurrentPoint(_panel).Properties.IsLeftButtonPressed) { Finish(false); return; }
        _pointerInView = e.GetCurrentPoint(_scroller).Position.Y;
        var y = e.GetCurrentPoint(_panel).Position.Y;
        if (_dragged is null)
        {
            if (Math.Abs(y - _startY) < DragThreshold || !_panel.CapturePointer(e.Pointer)) return;
            _dragged = _pressed;
            _target = _panel.Children.IndexOf(_dragged);
            Canvas.SetZIndex(_dragged, 1);
            CompositionTarget.Rendering += OnRendering;
        }
        e.Handled = true;
        Drag(y);
    }

    private void OnReleased(object sender, PointerRoutedEventArgs e) => Finish(true);

    private void OnCaptureLost(object sender, PointerRoutedEventArgs e)
    {
        // The card's button also loses its capture when the drag starts; that isn't the end of it.
        if (_dragged is not null && _panel.PointerCaptures is { Count: > 0 }) return;
        Finish(false);
    }

    private void OnRendering(object? sender, object e)
    {
        var step = _pointerInView < ScrollEdge ? -ScrollStep : _pointerInView > _scroller.ViewportHeight - ScrollEdge ? ScrollStep : 0;
        var offset = Math.Clamp(_scroller.VerticalOffset + step, 0, _scroller.ScrollableHeight);
        if (step == 0 || offset == _scroller.VerticalOffset) return;
        _scroller.ChangeView(null, offset, null, true);
        Drag(_pointerInView + offset);
    }

    private void Drag(double y)
    {
        var slots = _panel.Children;
        var from = slots.IndexOf(_dragged!);
        var top = _dragged!.ActualOffset.Y;
        var height = _dragged.ActualSize.Y;
        var shift = (float)Math.Clamp(y - _startY, slots[0].ActualOffset.Y - top, slots[^1].ActualOffset.Y + slots[^1].ActualSize.Y - height - top);
        SetShift(_dragged, shift, false);

        var center = top + shift + height / 2;
        _target = 0;
        for (var i = 0; i < slots.Count; i++)
            if (i != from && slots[i].ActualOffset.Y + slots[i].ActualSize.Y / 2 < center) _target++;

        var gap = height + (float)_panel.Spacing;
        for (var i = 0; i < slots.Count; i++)
            if (i != from) SetShift(slots[i], i > from && i <= _target ? -gap : i < from && i >= _target ? gap : 0, true);
    }

    private void Finish(bool commit)
    {
        _pressed = null;
        if (_dragged is not { } dragged) return;
        _dragged = null;
        CompositionTarget.Rendering -= OnRendering;
        _panel.ReleasePointerCaptures();
        Canvas.SetZIndex(dragged, 0);
        var from = _panel.Children.IndexOf(dragged);
        if (commit && _target != from)
        {
            Move(from, _target);
            _moved(from, _target);
        }
        else
        {
            foreach (var slot in _panel.Children) SetShift(slot, 0, true);
        }
    }

    private UIElement? SlotOf(DependencyObject? element)
    {
        while (element is not null && VisualTreeHelper.GetParent(element) != _panel) element = VisualTreeHelper.GetParent(element);
        return element as UIElement;
    }

    private static void SetShift(UIElement slot, float y, bool animate)
    {
        var shift = new Vector3(0, y, 0);
        if (slot.Translation == shift) return;
        slot.TranslationTransition = animate && Springs.Enabled ? new Vector3Transition { Duration = SettleTime } : null;
        slot.Translation = shift;
    }
}
