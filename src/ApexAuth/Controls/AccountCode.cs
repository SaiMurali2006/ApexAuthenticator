using Apex.Design;
using Apex.Otp;
using Apex.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;

namespace ApexAuth.Controls;

// The second row of an account's card: its code, whose digits roll when it changes.
// It also gives the card its names, and a ring or, for a code that follows a counter, a "next code" button.
public sealed partial class AccountCode : StackPanel
{
    private readonly ItemCard _card;
    private readonly Account _account;
    private readonly CountdownRing _ring = new();
    private readonly Button? _next;
    private string _code = "";
    private DateTimeOffset _ringEnd;

    public AccountCode(ItemCard card, Account account, Action nextCode)
    {
        (_card, _account) = (card, account);
        Orientation = Orientation.Horizontal;
        Margin = new Thickness(-1, 0, 0, 0);
        if (account.Type == OtpType.Hotp)
        {
            var icon = new FontIcon { Glyph = "\uE72C", Style = Shared("ApexIcon") };
            _next = new Button { Style = Shared("ApexIconButton"), Content = icon };
            ToolTipService.SetToolTip(_next, "Next code");
            _next.Click += (_, _) =>
            {
                Springs.Turn(icon, Motion.Spin);
                nextCode();
            };
        }

        card.Detail = this;
        card.Trailing = _next ?? (UIElement)_ring;
        Refresh(DateTimeOffset.UtcNow);
    }

    // Recomputes the code; animates only when it changed.
    public void Refresh(DateTimeOffset now)
    {
        _card.SetText(_account.Title, _account.Subtitle);
        if (_next is not null) AutomationProperties.SetName(_next, $"Next code for {_account.Title}");

        var code = OtpGenerator.Format(OtpGenerator.Generate(_account, now));
        if (code != _code)
        {
            ShowCode(code, animate: _code.Length > 0 && IsOnScreen());
            _code = code;
            _card.Announcement = $"code {code}";
        }

        if (_next is null) SyncRing(now);
    }

    private void ShowCode(string code, bool animate)
    {
        while (Children.Count > code.Length) Children.RemoveAt(Children.Count - 1);
        while (Children.Count < code.Length)
        {
            var added = new TextBlock { Style = Shared("ApexCodeText") };
            AutomationProperties.SetAccessibilityView(added, AccessibilityView.Raw);
            Children.Add(added);
        }

        var order = 0;
        for (var i = 0; i < code.Length; i++)
        {
            var digit = (TextBlock)Children[i];
            var text = code[i].ToString();
            digit.Width = text == " " ? 9 : double.NaN;
            if (digit.Text == text) continue;
            digit.Text = text;
            if (!animate || !Springs.Enabled) continue;
            var visual = Springs.VisualOf(digit);
            var delay = TimeSpan.FromMilliseconds(Motion.RollStaggerMs * order++);
            // Never fully hidden: the new code stays readable while it rolls in.
            Springs.Fade(visual, 1, Motion.RollFadeMs, Motion.RollFadeFrom, delay);
            Springs.SpringY(visual, 0, Motion.Roll, Motion.RollBy, delay);
        }
    }

    private void SyncRing(DateTimeOffset now)
    {
        var period = TimeSpan.FromSeconds(_account.Period);
        var remaining = OtpGenerator.RemainingFraction(_account, now);
        var end = now + remaining * period;
        // The ring loops by itself; restart it only on the first run or when the clock jumped.
        var drift = Math.Abs((end - _ringEnd).TotalSeconds) % _account.Period;
        if (_ringEnd != default && Math.Min(drift, _account.Period - drift) < 0.5) return;
        _ringEnd = end;
        _ring.Run(period, remaining);
    }

    private bool IsOnScreen()
    {
        if (!IsLoaded || XamlRoot is null) return false;
        var top = TransformToVisual(null).TransformPoint(default).Y;
        return top > -ActualHeight && top < XamlRoot.Size.Height;
    }

    private static Style Shared(string key) => (Style)Application.Current.Resources[key];
}
