using System.Numerics;
using Apex.Design;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace Apex.UI;

// One entry of a list: letter tile, two lines of text, an optional second row and something on the right.
// Click or Enter invokes it; a right click and the "More options" button open its menu. A compact card has room to always show that button.
public sealed partial class ItemCard : UserControl
{
    private const double SidePadding = 11, MenuSize = 32, MenuMargin = 9, ButtonGap = 4;
    // Room for a countdown ring, also in cards without one, so that the texts of all cards end at the same place.
    private const double RingSize = 26;

    private static readonly Dictionary<Rgba, Brush> TileBrushes = [];

    private Control? _focused;
    private UIElement? _covered;
    private int _copiedStamp;
    private bool _hovered;
    private bool _menuOpen;

    public ItemCard(Guid id)
    {
        Id = id;
        InitializeComponent();
        Plate.BackgroundTransition = new BrushTransition { Duration = TimeSpan.FromMilliseconds(Motion.HoverMs) };
        Springs.AttachPress(Surface, Root, Motion.PressedCard);
        ActualThemeChanged += (_, _) => PaintTile();
        Loaded += (_, _) => PaintTile();
        Arrange();
    }

    public Guid Id { get; }

    // Click or Enter.
    public event Action<ItemCard>? Invoked;

    // Asked each time the menu opens. Without it there is no menu.
    public Func<IReadOnlyList<ItemAction>>? MenuItems
    {
        get;
        set
        {
            field = value;
            More.Visibility = ViewHelpers.Visible(value is not null);
            Arrange();
        }
    }

    // Extra words for screen readers, such as "code 123 456". Never a password.
    public string Announcement
    {
        get;
        set
        {
            field = value;
            ApplyName();
        }
    } = "";

    // A star on the letter tile.
    public bool Favourite
    {
        get;
        set
        {
            field = value;
            if (value && Star is null) FindName(nameof(Star));
            if (Star is not null) Star.Visibility = ViewHelpers.Visible(value);
            ApplyName();
        }
    }

    // The second row. Without one the card is compact.
    public UIElement? Detail
    {
        get;
        set
        {
            DetailHost.Child = field = value;
            Arrange();
        }
    }

    // On the right: a ring, which belongs to the card's surface, or one or more buttons.
    public UIElement? Trailing
    {
        get;
        set
        {
            field = value;
            TrailingHost.Child = ButtonHost.Child = null;
            (value is ButtonBase or Panel ? ButtonHost : TrailingHost).Child = value;
            Arrange();
        }
    }

    public void SetText(string title, string subtitle)
    {
        if (TitleText.Text == title && SubtitleText.Text == subtitle) return;
        TitleText.Text = title;
        SubtitleText.Text = subtitle;
        SubtitleText.Visibility = ViewHelpers.Visible(subtitle.Length > 0);
        AutomationProperties.SetName(More, $"More options for {title}");
        ApplyName();
        PaintTile();
    }

    // For screen readers: "2 of 5".
    public void SetPosition(int position, int count)
    {
        AutomationProperties.SetPositionInSet(Surface, position);
        AutomationProperties.SetSizeOfSet(Surface, count);
    }

    // A check mark and the text take the place of the second row for a moment, or of the subtitle in a compact card.
    public async void ShowCopied(string text = "Copied")
    {
        if (Copied is null) FindName(nameof(Copied));
        CopiedText.Text = text;
        if (_covered is not null) Springs.Pulse(Check);
        else
        {
            _covered = Detail is not null ? DetailHost : SubtitleText.Visibility == Visibility.Visible ? SubtitleText : TitleText;
            PlaceCopied();
            Swap(Copied!, _covered, up: true);
            if (Springs.Enabled) Springs.SpringScale(Springs.VisualOf(Check), Vector3.One, Motion.Pop, new Vector3((float)Motion.PopFrom, (float)Motion.PopFrom, 1));
        }
        FrameworkElementAutomationPeer.CreatePeerForElement(Surface).RaiseNotificationEvent(
            AutomationNotificationKind.ActionCompleted, AutomationNotificationProcessing.MostRecent, text, "ApexCopied");

        var stamp = ++_copiedStamp;
        await Task.Delay(TimeSpan.FromMilliseconds(Motion.CopiedMs));
        if (stamp != _copiedStamp || _covered is not { } covered) return;
        _covered = null;
        Swap(covered, Copied!, up: false);
    }

    internal void Invoke() => Invoked?.Invoke(this);

    internal bool FocusSurface() => Surface.Focus(FocusState.Keyboard);

    private static void Swap(UIElement arriving, UIElement leaving, bool up)
    {
        var show = Springs.VisualOf(arriving);
        var hide = Springs.VisualOf(leaving);
        if (!Springs.Enabled)
        {
            Springs.Rest(show);
            hide.StopAnimation("Opacity");
            hide.Opacity = 0;
            return;
        }

        var direction = up ? 1 : -1;
        Springs.Fade(hide, 0, Motion.SwapOutMs);
        Springs.SpringY(hide, -direction * Motion.SwapOutBy, Motion.SwapOut);
        Springs.Fade(show, 1, Motion.SwapInMs, 0);
        Springs.SpringY(show, 0, Motion.SwapIn, direction * Motion.SwapInBy);
    }

    private void PlaceCopied()
    {
        var tall = Detail is not null;
        Grid.SetRow(Copied, tall ? 1 : 0);
        // The texts fill the first row, so the subtitle is at its bottom. A title alone is in the middle.
        Copied!.VerticalAlignment = tall ? VerticalAlignment.Stretch : _covered == SubtitleText ? VerticalAlignment.Bottom : VerticalAlignment.Center;
        Copied.Spacing = tall ? 8 : 6;
        Check.FontSize = tall ? 20 : 12;
        CopiedText.Style = (Style)Application.Current.Resources[tall ? "ApexHeadingText" : "ApexCaptionText"];
    }

    private void Arrange()
    {
        var tall = Detail is not null;
        var menu = MenuItems is not null;
        Layout.Padding = tall ? new Thickness(14, 13, SidePadding, 11) : new Thickness(14, 12, SidePadding, 12);
        Layout.RowSpacing = tall ? 4 : 0;
        DetailRow.MinHeight = tall ? 34 : 0;
        Grid.SetRow(TrailingHost, tall ? 1 : 0);

        // With a second row the menu button is above whatever is on the right, otherwise beside it.
        var menuEnd = menu ? MenuMargin + MenuSize : 0;
        var buttonsEnd = tall ? 7 : menu ? menuEnd + ButtonGap : MenuMargin;
        More.VerticalAlignment = tall ? VerticalAlignment.Top : VerticalAlignment.Center;
        More.Margin = new Thickness(0, tall ? 8 : 0, MenuMargin, 0);
        ButtonHost.VerticalAlignment = tall ? VerticalAlignment.Bottom : VerticalAlignment.Center;
        ButtonHost.Margin = new Thickness(0, 0, buttonsEnd, tall ? 10 : 0);
        TrailingHost.Margin = new Thickness(0, 0, tall || !menu || TrailingHost.Child is null ? 0 : menuEnd + ButtonGap - SidePadding, 0);

        var buttons = ButtonHost.Child is null ? 0 : ButtonHost.ActualWidth + buttonsEnd - SidePadding;
        TrailingColumn.MinWidth = Math.Max(buttons, tall ? RingSize : Math.Max(0, menuEnd - SidePadding));
        // The title only has to stop before the menu button, however much is below it.
        Grid.SetColumnSpan(Texts, tall ? 2 : 1);
        Texts.Margin = new Thickness(0, 0, tall ? RingSize + Layout.ColumnSpacing : 0, 0);
        UpdateStates();
    }

    private void ApplyName() =>
        AutomationProperties.SetName(Surface, string.Join(", ", new[] { TitleText.Text, SubtitleText.Text, Favourite ? "favourite" : "", Announcement }.Where(part => part.Length > 0)));

    private void PaintTile()
    {
        Letter.Text = AvatarColors.LetterFor(TitleText.Text);
        if (Tokens.HighContrast)
        {
            Tile.Background = Tokens.Brush("ApexCardBrush", ActualTheme);
            Tile.BorderBrush = Letter.Foreground = Tokens.Brush("ApexTextBrush", ActualTheme);
            Tile.BorderThickness = new Thickness(1);
            return;
        }

        var (fill, text) = AvatarColors.For(TitleText.Text.Trim(), ActualTheme != ElementTheme.Light);
        (Tile.Background, Letter.Foreground) = (BrushOf(fill), BrushOf(text));
        Tile.BorderThickness = default;

        static Brush BrushOf(Rgba color) =>
            TileBrushes.TryGetValue(color, out var brush) ? brush : TileBrushes[color] = new SolidColorBrush(color.ToColor());
    }

    private void ShowMenu(FrameworkElement target, Point? position)
    {
        if (MenuItems is not { } items) return;
        var menu = new MenuFlyout();
        foreach (var action in items())
        {
            if (action.StartsGroup) menu.Items.Add(new MenuFlyoutSeparator());
            var item = new MenuFlyoutItem { Text = action.Text, Icon = new FontIcon { Glyph = action.Glyph } };
            item.Click += (_, _) => action.Run();
            if (action.Destructive)
                foreach (var state in new[] { "", "PointerOver", "Pressed" })
                    item.Resources["MenuFlyoutItemForeground" + state] = Tokens.Brush("ApexDangerBrush", ActualTheme);
            menu.Items.Add(item);
        }

        menu.Closed += (_, _) =>
        {
            _menuOpen = false;
            UpdateStates();
        };
        _menuOpen = true;
        UpdateStates();
        menu.ShowAt(target, new FlyoutShowOptions
        {
            Position = position,
            Placement = position is null ? FlyoutPlacementMode.BottomEdgeAlignedRight : FlyoutPlacementMode.Auto,
        });
    }

    private void UpdateStates()
    {
        VisualStateManager.GoToState(this, _hovered || _menuOpen ? "Hover" : "Rest", true);
        VisualStateManager.GoToState(this, _hovered || _menuOpen || _focused?.FocusState == FocusState.Keyboard || Detail is null ? "MoreShown" : "MoreHidden", true);
    }

    private void OnClick(object sender, RoutedEventArgs e) => Invoke();
    private void OnMore(object sender, RoutedEventArgs e) => ShowMenu(More, null);
    private void OnButtonsSizeChanged(object sender, SizeChangedEventArgs e) => Arrange();

    private void OnContextRequested(UIElement sender, ContextRequestedEventArgs e)
    {
        e.Handled = true;
        if (e.TryGetPosition(Root, out var point)) ShowMenu(Root, point);
        else ShowMenu(More, null);
    }

    private void OnPointerEntered(object sender, PointerRoutedEventArgs e)
    {
        _hovered = true;
        UpdateStates();
    }

    private void OnPointerExited(object sender, PointerRoutedEventArgs e)
    {
        _hovered = false;
        UpdateStates();
    }

    private void OnGotFocus(object sender, RoutedEventArgs e)
    {
        _focused = e.OriginalSource as Control;
        UpdateStates();
    }

    private void OnLostFocus(object sender, RoutedEventArgs e)
    {
        _focused = null;
        UpdateStates();
    }
}
