using System.Globalization;
using System.Numerics;
using ApexAuth.Core.Models;
using ApexAuth.Core.Otp;
using ApexAuth.Motion;
using ApexAuth.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace ApexAuth.Controls;

// Click or Enter copies. Overflow and right-click menus hold Edit, Show QR, Delete. HOTP shows a "next code" button instead of the ring.
public sealed partial class AccountCard : UserControl
{
    private const int HueCount = 12;
    private static readonly Dictionary<(int Hue, bool Dark), (Brush Fill, Brush Text)> AvatarBrushes = [];
    private static readonly TimeSpan CopiedTime = TimeSpan.FromMilliseconds(1100);

    private readonly Button? _next;
    private string _code = "";
    private DateTimeOffset _ringEnd;
    private int _copiedStamp;
    private bool _showsCopied;
    private bool _hovered;
    private bool _menuOpen;

    public AccountCard(Account account)
    {
        Account = account;
        InitializeComponent();
        Springs.AttachPress(Surface, Root, 0.97f);

        if (account.Type == OtpType.Hotp)
        {
            Ring.Visibility = Visibility.Collapsed;
            _next = new Button
            {
                Style = (Style)Application.Current.Resources["ApexIconButton"],
                Content = new FontIcon { Glyph = "\uE72C", FontSize = 16 },
                Margin = new Thickness(0, 0, 7, 10),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
            };
            ToolTipService.SetToolTip(_next, "Next code");
            _next.Click += OnNext;
            // Before More, so tab order follows reading order.
            Root.Children.Insert(Root.Children.IndexOf(More), _next);
        }

        ToolTipService.SetToolTip(More, "More options");
        ApplyLabels();
        ApplyAvatar();
        ActualThemeChanged += (_, _) => ApplyAvatar();
        Loaded += (_, _) =>
        {
            ApplyAvatar();
            if (_code.Length == 0) Refresh(DateTimeOffset.UtcNow);
        };
    }

    public Account Account { get; }
    public event Action<AccountCard>? CopyRequested;
    public event Action<AccountCard>? NextCodeRequested;
    public event Action<AccountCard>? EditRequested;
    public event Action<AccountCard>? ShowQrRequested;
    public event Action<AccountCard>? DeleteRequested;

    // For screen readers: "2 of 5".
    public void SetPosition(int position, int count)
    {
        AutomationProperties.SetPositionInSet(Surface, position);
        AutomationProperties.SetSizeOfSet(Surface, count);
    }

    // Recomputes the code; animates only when it changed.
    public void Refresh(DateTimeOffset now)
    {
        if (TitleText.Text != Account.Title || SubtitleText.Text != Account.Subtitle)
        {
            ApplyLabels();
            ApplyAvatar();
        }

        var code = OtpGenerator.Format(OtpGenerator.Generate(Account, now));
        if (code != _code)
        {
            ShowCode(code, animate: _code.Length > 0 && IsOnScreen());
            _code = code;
            ApplyName();
        }

        if (Account.Type == OtpType.Totp) SyncRing(now);
    }

    public async void ShowCopied()
    {
        if (_showsCopied) Springs.Pulse(Check);
        else SwapCopied(true);
        FrameworkElementAutomationPeer.CreatePeerForElement(Surface).RaiseNotificationEvent(
            AutomationNotificationKind.ActionCompleted, AutomationNotificationProcessing.MostRecent, "Copied", "ApexCopied");

        var stamp = ++_copiedStamp;
        await Task.Delay(CopiedTime);
        if (stamp == _copiedStamp) SwapCopied(false);
    }

    private void SwapCopied(bool copied)
    {
        _showsCopied = copied;
        var (arriving, leaving) = copied ? ((UIElement)Copied, (UIElement)Digits) : (Digits, Copied);
        Copied.Opacity = 1;
        var show = Springs.VisualOf(arriving);
        var hide = Springs.VisualOf(leaving);
        if (!Springs.Enabled)
        {
            Springs.Rest(show);
            hide.StopAnimation("Opacity");
            hide.Opacity = 0;
            return;
        }

        Springs.Fade(hide, 0, 90);
        Springs.SpringY(hide, copied ? -10 : 10, 1, 30);
        Springs.Fade(show, 1, 140, 0);
        Springs.SpringY(show, 0, 0.5f, 45, copied ? 14 : -14);
        if (copied) Springs.SpringScale(Springs.VisualOf(Check), Vector3.One, 0.4f, 45, new Vector3(0.3f, 0.3f, 1));
    }

    private void ShowCode(string code, bool animate)
    {
        var style = (Style)Application.Current.Resources["ApexCodeText"];
        while (Digits.Children.Count > code.Length) Digits.Children.RemoveAt(Digits.Children.Count - 1);
        while (Digits.Children.Count < code.Length)
        {
            var added = new TextBlock { Style = style };
            AutomationProperties.SetAccessibilityView(added, AccessibilityView.Raw);
            Digits.Children.Add(added);
        }

        var order = 0;
        for (var i = 0; i < code.Length; i++)
        {
            var digit = (TextBlock)Digits.Children[i];
            var text = code[i].ToString();
            digit.Width = text == " " ? 9 : double.NaN;
            if (digit.Text == text) continue;
            digit.Text = text;
            if (!animate || !Springs.Enabled) continue;
            var visual = Springs.VisualOf(digit);
            var delay = TimeSpan.FromMilliseconds(16 * order++);
            // Never fully hidden: the new code stays readable while it rolls in.
            Springs.Fade(visual, 1, 110, 0.35f, delay);
            Springs.SpringY(visual, 0, 0.5f, 42, 9, delay);
        }
    }

    private void SyncRing(DateTimeOffset now)
    {
        var period = TimeSpan.FromSeconds(Account.Period);
        var remaining = OtpGenerator.RemainingFraction(Account, now);
        var end = now + remaining * period;
        // The ring loops by itself; restart it only on the first run or when the clock jumped.
        var drift = Math.Abs((end - _ringEnd).TotalSeconds) % Account.Period;
        if (_ringEnd != default && Math.Min(drift, Account.Period - drift) < 0.5) return;
        _ringEnd = end;
        Ring.Run(period, remaining);
    }

    private bool IsOnScreen()
    {
        if (!IsLoaded || XamlRoot is null) return false;
        var top = TransformToVisual(null).TransformPoint(default).Y;
        return top > -ActualHeight && top < XamlRoot.Size.Height;
    }

    private void ApplyLabels()
    {
        TitleText.Text = Account.Title;
        SubtitleText.Text = Account.Subtitle;
        SubtitleText.Visibility = Account.Subtitle.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        AutomationProperties.SetName(More, $"More options for {Account.Title}");
        if (_next is not null) AutomationProperties.SetName(_next, $"Next code for {Account.Title}");
        ApplyName();
    }

    private void ApplyName()
    {
        var parts = new[] { Account.Title, Account.Subtitle, _code.Length > 0 ? $"code {_code}" : "" };
        AutomationProperties.SetName(Surface, string.Join(", ", parts.Where(part => part.Length > 0)));
    }

    private void ApplyAvatar()
    {
        var title = Account.Title.Trim();
        Monogram.Text = title.Length > 0 ? StringInfo.GetNextTextElement(title).ToUpperInvariant() : "?";
        if (Tokens.HighContrast)
        {
            Avatar.Background = Tokens.Brush("ApexCardBrush", ActualTheme);
            Avatar.BorderBrush = Monogram.Foreground = Tokens.Brush("ApexTextBrush", ActualTheme);
            Avatar.BorderThickness = new Thickness(1);
            return;
        }

        Avatar.BorderThickness = default;
        (Avatar.Background, Monogram.Foreground) = AvatarFor(title, ActualTheme != ElementTheme.Light);
    }

    // Even OKLCH lightness gives every hue the same weight and the same contrast.
    private static (Brush Fill, Brush Text) AvatarFor(string issuer, bool dark)
    {
        var hash = 2166136261u;
        foreach (var c in issuer.ToUpperInvariant()) hash = (hash ^ c) * 16777619u;
        hash = (hash ^ (hash >> 15)) * 2246822519u;
        var hue = (int)((hash ^ (hash >> 13)) % HueCount);
        if (AvatarBrushes.TryGetValue((hue, dark), out var brushes)) return brushes;

        var degrees = hue * 360.0 / HueCount + 12;
        brushes = dark
            ? (new SolidColorBrush(ColorMath.FromOklch(0.37, 0.08, degrees)), new SolidColorBrush(ColorMath.FromOklch(0.88, 0.09, degrees)))
            : (new SolidColorBrush(ColorMath.FromOklch(0.89, 0.06, degrees)), new SolidColorBrush(ColorMath.FromOklch(0.42, 0.12, degrees)));
        return AvatarBrushes[(hue, dark)] = brushes;
    }

    private void ShowMenu(FrameworkElement target, Point? position)
    {
        var menu = new MenuFlyout();
        menu.Items.Add(Item("Copy code", "\uE8C8", () => CopyRequested?.Invoke(this)));
        menu.Items.Add(Item("Edit", "\uE70F", () => EditRequested?.Invoke(this)));
        menu.Items.Add(Item("Show QR code", "\uED14", () => ShowQrRequested?.Invoke(this)));
        menu.Items.Add(new MenuFlyoutSeparator());

        var delete = Item("Delete", "\uE74D", () => DeleteRequested?.Invoke(this));
        var danger = Tokens.Brush("ApexDangerBrush", ActualTheme);
        foreach (var state in new[] { "", "PointerOver", "Pressed" }) delete.Resources["MenuFlyoutItemForeground" + state] = danger;
        menu.Items.Add(delete);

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

        static MenuFlyoutItem Item(string text, string glyph, Action action)
        {
            var item = new MenuFlyoutItem { Text = text, Icon = new FontIcon { Glyph = glyph } };
            item.Click += (_, _) => action();
            return item;
        }
    }

    private void UpdateStates()
    {
        var focused = FocusState(Surface) || FocusState(More) || (_next is not null && FocusState(_next));
        VisualStateManager.GoToState(this, _hovered || _menuOpen ? "Hover" : "Rest", true);
        VisualStateManager.GoToState(this, _hovered || _menuOpen || focused ? "MoreShown" : "MoreHidden", true);

        static bool FocusState(Control control) => control.FocusState == Microsoft.UI.Xaml.FocusState.Keyboard;
    }

    private void OnCopy(object sender, RoutedEventArgs e) => CopyRequested?.Invoke(this);
    private void OnMore(object sender, RoutedEventArgs e) => ShowMenu(More, null);

    private void OnNext(object sender, RoutedEventArgs e)
    {
        if (Springs.Enabled)
        {
            var icon = Springs.VisualOf((UIElement)_next!.Content);
            var spin = icon.Compositor.CreateSpringScalarAnimation();
            spin.InitialValue = -360;
            spin.FinalValue = 0;
            spin.DampingRatio = 0.7f;
            spin.Period = TimeSpan.FromMilliseconds(75);
            icon.StartAnimation("RotationAngleInDegrees", spin);
        }
        NextCodeRequested?.Invoke(this);
    }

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

    private void OnFocusChanged(object sender, RoutedEventArgs e) => UpdateStates();
}
