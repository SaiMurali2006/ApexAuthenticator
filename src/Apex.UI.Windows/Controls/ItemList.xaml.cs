using Apex.Design;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using VirtualKey = Windows.System.VirtualKey;

namespace Apex.UI;

// The main screen of an app: search, a few buttons, and a list of cards that can be sorted by hand.
// Every entry has a light slot in the panel, but a card only while it is near the visible part: a card needs half a megabyte or more.
public sealed partial class ItemList : UserControl
{
    // The height of a compact card, until a real one has been measured.
    private const double FirstGuess = 60;
    // In screens from the visible part. The gap between the two keeps small movements from making the same cards again and again.
    private const double MakeWithin = 1, KeepWithin = 2;
    // Cards outside the visible part are made this many at a time, whenever there is nothing else to do.
    private const int MadeAhead = 2;
    // A short list keeps the cards that a search hides, so they are back at once.
    private const int ShortList = 40;

    // In the order of CardPanel.Children.
    private readonly List<Slot> _slots = [];
    private readonly CardReorder _reorder;
    private Func<Guid, ItemCard>? _create;
    // Where the user is: focused, added or changed last. It keeps its card, and its neighbours have one for the arrow keys and screen readers.
    private Slot? _current;
    // Scrolls into view as soon as its card is there.
    private Slot? _incoming;
    private double _cardHeight = FirstGuess;
    private bool _measured;
    // The text that the list was last searched for. The event for a new one comes a little later than the text itself.
    private string _search = "";
    private bool _moreWaiting;

    public ItemList()
    {
        InitializeComponent();
        _reorder = new CardReorder(CardPanel, Scroller, () => Sortable, OnReordered);
    }

    public event Action? AddRequested;
    public event Action? SettingsRequested;
    public event Action? LockRequested;

    // The filter hides an entry that was just added. Turn it off and call Refilter.
    public event Action? FilterInTheWay;

    // The user moved a card to a new index.
    public event Action<Guid, int>? Moved;

    // What the list holds, such as "accounts".
    public string ItemsName
    {
        get;
        set
        {
            field = value;
            AutomationProperties.SetName(SearchBox, $"Search {value}");
            AutomationProperties.SetName(CardPanel, value.Length > 0 ? char.ToUpper(value[0]) + value[1..] : "");
        }
    } = "";

    // Such as "Add account".
    public string AddName
    {
        get;
        set
        {
            field = value;
            AutomationProperties.SetName(AddButton, value);
            ToolTipService.SetToolTip(AddButton, value);
        }
    } = "";

    // Without a menu the button raises AddRequested.
    public FlyoutBase? AddMenu { get => AddButton.Flyout; set => AddButton.Flyout = value; }

    // Under the search box, hidden while the list is empty.
    public UIElement? FilterRow { get => FilterHost.Child; set => FilterHost.Child = value; }

    // Shown when there are no entries at all.
    public UIElement? EmptyContent { get => EmptyHost.Child; set => EmptyHost.Child = value; }

    // Whether an entry belongs to the search text, and to the filter if there is one.
    public Func<Guid, string, bool>? Matches { get; set; }

    // Set while FilterRow narrows the list, which then can't be sorted by hand. Call Refilter afterwards.
    public bool FilterActive { get; set; }

    // False for a list that sorts itself.
    public bool CanReorder { get; set; } = true;

    // The cards that exist right now, in order.
    public IEnumerable<ItemCard> Cards => _slots.Select(slot => slot.Card).OfType<ItemCard>();

    private Slot? Focused => XamlRoot is null ? null : SlotOf(FocusManager.GetFocusedElement(XamlRoot) as DependencyObject);

    private bool Sortable => CanReorder && !FilterActive && SearchBox.Text.Length == 0;

    // New order and content. `create` runs whenever a card is needed, now or later, and returns a complete one.
    // Entries that were there keep their card and place. The first ones appear one after the other, and what is added later scrolls into view.
    public void Show(IReadOnlyList<Guid> ids, Func<Guid, ItemCard> create)
    {
        _create = create;
        var wanted = ids.ToHashSet();
        // When the focused card goes, its neighbour takes over.
        var lost = Focused is { } focused && !wanted.Contains(focused.Id) ? _slots.TakeWhile(slot => slot != focused).Count(slot => slot.Matches && wanted.Contains(slot.Id)) : -1;
        for (var i = _slots.Count - 1; i >= 0; i--)
        {
            if (wanted.Contains(_slots[i].Id)) continue;
            if (_slots[i] == _current) _current = null;
            _slots.RemoveAt(i);
            CardPanel.Children.RemoveAt(i);
        }

        var first = _slots.Count == 0;
        var known = _slots.ToDictionary(slot => slot.Id);
        Slot? added = null;
        for (var i = 0; i < ids.Count; i++)
        {
            if (i < _slots.Count && _slots[i].Id == ids[i]) continue;
            if (known.TryGetValue(ids[i], out var slot))
            {
                var from = _slots.IndexOf(slot);
                _slots.RemoveAt(from);
                CardPanel.Children.Move((uint)from, (uint)i);
            }
            else
            {
                slot = new Slot(ids[i]) { Entrance = first ? TimeSpan.FromMilliseconds(Motion.StaggerMs * Math.Min(i, Motion.StaggeredItems)) : TimeSpan.Zero };
                slot.Rest(_cardHeight);
                CardPanel.Children.Insert(i, slot.Frame);
                added ??= slot;
            }
            _slots.Insert(i, slot);
        }
        Number();
        if (!first && added is not null)
        {
            if (!IsMatch(added)) SearchBox.Text = "";
            if (!IsMatch(added)) FilterInTheWay?.Invoke();
            _incoming = _current = added;
        }
        else if (lost >= 0)
        {
            var left = _slots.FindAll(IsMatch);
            _current = left.Count > 0 ? left[Math.Min(lost, left.Count - 1)] : null;
        }
        ApplyMatches();
        if (lost >= 0) FocusCard(_current);
    }

    // The content of this entry changed, so its card is made again if there is one.
    public void Renew(Guid id)
    {
        if (_slots.Find(slot => slot.Id == id) is not { Card: not null } slot) return;
        var hadFocus = Focused == slot;
        slot.Entrance = TimeSpan.Zero;
        _incoming = _current = slot;
        Fill(slot);
        if (hadFocus) FocusCard(slot);
    }

    // Asks Matches again for every entry. For a change of the filter, so the list starts at the top.
    public void Refilter()
    {
        ApplyMatches();
        Scroller.ChangeView(null, 0, null, true);
    }

    private bool IsMatch(Slot slot) => Matches?.Invoke(slot.Id, SearchBox.Text) ?? true;

    private void ApplyMatches()
    {
        var search = SearchBox.Text;
        if (search != _search) Scroller.ChangeView(null, 0, null, true);
        _search = search;
        foreach (var slot in _slots) slot.Show(IsMatch(slot));
        // Otherwise it would pull the list away much later, when it shows up again.
        if (_incoming is { Matches: false }) _incoming = null;

        var empty = _slots.Count == 0;
        EmptyHost.Visibility = ViewHelpers.Visible(empty);
        FilterHost.Visibility = ViewHelpers.Visible(!empty && FilterRow is not null);
        NoMatches.Visibility = ViewHelpers.Visible(!empty && !_slots.Exists(slot => slot.Matches));
        NoMatchesText.Text = search.Trim().Length > 0 ? $"No matches for “{search.Trim()}”" : "No matches";
        ClearButton.Visibility = ViewHelpers.Visible(search.Length > 0);
        SearchBox.IsEnabled = !empty;
        MakeCards();
    }

    // False when there was nothing to clear.
    public bool ClearSearch()
    {
        if (SearchBox.Text.Length == 0) return false;
        SearchBox.Text = "";
        ApplyMatches();
        return true;
    }

    // The search box, or the first button of the empty state.
    public void FocusStart()
    {
        var start = _slots.Count > 0 ? SearchBox : FocusManager.FindFirstFocusableElement(EmptyHost) as Control ?? AddButton;
        start.Focus(FocusState.Programmatic);
    }

    // Cards

    // Makes the cards near the visible part and lets go of those far from it. The slots keep their height, so nothing moves.
    private void MakeCards()
    {
        var screen = Scroller.ActualHeight;
        if (screen <= 0 || _slots.Count == 0) return;
        Measure();

        var (gap, start) = (CardPanel.Spacing, CardPanel.Padding.Top);
        var shown = _slots.Where(slot => slot.Matches).ToList();
        // After a search the list may be shorter than the place it was scrolled to.
        var end = start + shown.Sum(slot => slot.Height + gap);
        var top = Math.Clamp(Scroller.VerticalOffset, 0, Math.Max(0, end - screen));
        var place = shown.IndexOf(_current!);
        var few = _slots.Count(slot => slot.Card is not null) <= ShortList;

        var (y, order, ahead) = (start, 0, 0);
        for (var i = 0; i < _slots.Count; i++)
        {
            var slot = _slots[i];
            var bottom = slot.Matches ? y + slot.Height : y;
            var screens = Math.Max(0, Math.Max(top - bottom, y - top - screen)) / screen;
            // The first and the last are always there, so Tab enters the list at its start and Shift+Tab at its end.
            var needed = slot.Matches && (screens == 0 || order == 0 || order == shown.Count - 1 || place >= 0 && Math.Abs(order - place) <= 1);
            var near = slot.Matches && screens <= MakeWithin;
            if (slot.Card is null)
            {
                if (needed || near && ahead++ < MadeAhead) Fill(slot, i);
            }
            else if (!needed && slot != _current && slot.Frame != _reorder.Dragged && (screens > KeepWithin || !slot.Matches && !few)) slot.Rest(slot.Height);
            // Only for the cards that are seen first, not for one that scrolls into view later.
            slot.Entrance = null;
            if (!slot.Matches) continue;
            y = bottom + gap;
            order++;
        }
        if (ahead > MadeAhead) MakeMoreSoon();
    }

    private void MakeMoreSoon()
    {
        if (_moreWaiting) return;
        _moreWaiting = DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
        {
            _moreWaiting = false;
            MakeCards();
        });
    }

    // Remembers how tall the cards are. The first real height is also the best guess for all the others.
    private void Measure()
    {
        foreach (var slot in _slots)
        {
            if (slot.Card is not { ActualHeight: > 0 } card) continue;
            slot.Height = card.ActualHeight;
            if (_measured) continue;
            _measured = true;
            if (slot.Height == _cardHeight) continue;
            _cardHeight = slot.Height;
            foreach (var other in _slots.Where(other => other.Card is null)) other.Rest(_cardHeight);
        }
    }

    private void Fill(Slot slot) => Fill(slot, _slots.IndexOf(slot));

    private void Fill(Slot slot, int index)
    {
        var card = _create!(slot.Id);
        card.SetPosition(index + 1, _slots.Count);
        if (slot.Entrance is { } delay) Springs.Enter(card, delay: delay);
        slot.Entrance = null;
        if (slot == _incoming)
        {
            _incoming = null;
            card.Loaded += OnLoaded;
        }
        slot.Hold(card);

        void OnLoaded(object sender, RoutedEventArgs e)
        {
            card.Loaded -= OnLoaded;
            slot.Frame.StartBringIntoView();
        }
    }

    private void Number()
    {
        for (var i = 0; i < _slots.Count; i++) _slots[i].Card?.SetPosition(i + 1, _slots.Count);
    }

    private void OnViewChanged(object sender, ScrollViewerViewChangedEventArgs e) => MakeCards();

    private void OnLayoutChanged(object sender, SizeChangedEventArgs e) => MakeCards();

    private void OnCardFocused(object sender, RoutedEventArgs e)
    {
        if (SlotOf(e.OriginalSource as DependencyObject) is not { } slot || slot == _current) return;
        _current = slot;
        _incoming = null;
        MakeCards();
    }

    private static void FocusCard(Slot? slot)
    {
        if (slot?.Card is not { } card) return;
        if (card.IsLoaded) card.FocusSurface();
        else card.Loaded += OnLoaded;

        // Only once: a card loads again each time its view comes back.
        void OnLoaded(object sender, RoutedEventArgs e)
        {
            card.Loaded -= OnLoaded;
            card.FocusSurface();
        }
    }

    private Slot? SlotOf(DependencyObject? element)
    {
        while (element is not null && VisualTreeHelper.GetParent(element) != CardPanel) element = VisualTreeHelper.GetParent(element);
        return element is null ? null : _slots.Find(slot => slot.Frame == element);
    }

    // Search

    private Slot? FirstMatch => _slots.Find(slot => slot.Matches);

    private void OnSearchChanged(object sender, TextChangedEventArgs e) => ApplyMatches();

    private void OnClearSearch(object sender, RoutedEventArgs e)
    {
        ClearSearch();
        SearchBox.Focus(FocusState.Programmatic);
    }

    private void OnSearchKeyDown(object sender, KeyRoutedEventArgs e)
    {
        // Fast typing gets here before the list has caught up, and Enter would use a card from the search before.
        if (e.Key is VirtualKey.Enter or VirtualKey.Down && SearchBox.Text != _search) ApplyMatches();
        if (e.Key == VirtualKey.Enter && SearchBox.Text.Trim().Length > 0)
        {
            e.Handled = true;
            FirstMatch?.Card?.Invoke();
        }
        else if (e.Key == VirtualKey.Down && FirstMatch?.Card is { } card)
        {
            e.Handled = card.FocusSurface();
        }
    }

    private void OnFindInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        SearchBox.Focus(FocusState.Keyboard);
        SearchBox.SelectAll();
    }

    // Typing anywhere in the view starts a search, except where letters already do something.
    private void OnCharacterReceived(UIElement sender, CharacterReceivedRoutedEventArgs e)
    {
        if (e.OriginalSource is TextBox or ComboBox || !SearchBox.IsEnabled || !char.IsLetterOrDigit(e.Character)) return;
        e.Handled = true;
        SearchBox.Text += e.Character;
        SearchBox.Focus(FocusState.Keyboard);
        SearchBox.Select(SearchBox.Text.Length, 0);
    }

    // Order

    private void OnMoveInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        MoveFocused(sender.Key == VirtualKey.Up ? -1 : 1);
    }

    private void MoveFocused(int by)
    {
        if (!Sortable || Focused is not { } slot) return;
        var from = _slots.IndexOf(slot);
        var to = from + by;
        if (to < 0 || to >= _slots.Count) return;
        _reorder.Move(from, to);
        OnReordered(from, to);
        slot.Card?.FocusSurface();
        // Not StartBringIntoView: the card is still gliding, and that would scroll to where it comes from.
        var (top, height) = (slot.Frame.ActualOffset.Y, slot.Frame.ActualHeight);
        Scroller.ChangeView(null, Math.Min(top - CardPanel.Spacing, Math.Max(top + height + CardPanel.Spacing - Scroller.ActualHeight, Scroller.VerticalOffset)), null);
    }

    private void OnReordered(int from, int to)
    {
        var slot = _slots[from];
        _slots.RemoveAt(from);
        _slots.Insert(to, slot);
        Number();
        MakeCards();
        Moved?.Invoke(slot.Id, to);
    }

    // Toolbar

    private void OnAddClick(object sender, RoutedEventArgs e)
    {
        if (AddMenu is null) AddRequested?.Invoke();
    }

    private void OnSettingsClick(object sender, RoutedEventArgs e) => SettingsRequested?.Invoke();

    private void OnLockClick(object sender, RoutedEventArgs e) => LockRequested?.Invoke();

    // The place of one entry. Reordering moves the frame and springs move the card, because an element that is moved by both stops getting mouse clicks.
    private sealed class Slot(Guid id)
    {
        public Guid Id { get; } = id;
        public Border Frame { get; } = new();
        public ItemCard? Card { get; private set; }
        public bool Matches { get; private set; } = true;
        public double Height { get; set; }
        // How long its card waits before it comes in. Null when it is just there.
        public TimeSpan? Entrance { get; set; }

        public void Hold(ItemCard card)
        {
            Frame.Child = Card = card;
            Frame.Height = double.NaN;
        }

        // Without a card, but as tall as with one.
        public void Rest(double height)
        {
            Frame.Child = Card = null;
            Frame.Height = Height = height;
        }

        public void Show(bool matches)
        {
            if (matches == Matches) return;
            Matches = matches;
            Frame.Visibility = ViewHelpers.Visible(matches);
        }
    }
}
