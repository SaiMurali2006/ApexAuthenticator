using ApexAuth.Controls;
using ApexAuth.Core.Models;
using ApexAuth.Core.Otp;
using ApexAuth.Motion;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;
using DispatcherQueue = Microsoft.UI.Dispatching.DispatcherQueue;
using DispatcherQueueTimer = Microsoft.UI.Dispatching.DispatcherQueueTimer;

namespace ApexAuth.Views;

// Kept alive while the vault is unlocked, so search text and scroll position survive a visit to settings.
public sealed partial class VaultView : UserControl
{
    private const int StaggeredCards = 10;
    private static readonly TimeSpan Stagger = TimeSpan.FromMilliseconds(35);
    // Lands just after the boundary, so a timer that fires a touch early can't show the old code for another period.
    private static readonly TimeSpan BoundarySlack = TimeSpan.FromMilliseconds(20);

    private readonly AppHost _host;
    private readonly AddFlow _addFlow;
    private readonly CardReorder _reorder;
    private readonly DispatcherQueueTimer _boundary;
    private bool _active;
    private bool _shownBefore;

    public VaultView(AppHost host)
    {
        InitializeComponent();
        _host = host;
        _addFlow = new AddFlow(host, () => Sync());
        _reorder = new CardReorder(CardPanel, Scroller, () => SearchBox.Text.Length == 0, OnReordered);
        _boundary = DispatcherQueue.GetForCurrentThread().CreateTimer();
        _boundary.IsRepeating = false;
        Loaded += (_, _) =>
        {
            if (EmptyState.Visibility == Visibility.Visible) EmptyScanButton.Focus(FocusState.Programmatic);
            else SearchBox.Focus(FocusState.Programmatic);
        };
    }

    // Codes tick only while the view is on screen.
    public void SetActive(bool active)
    {
        if (active != _active)
        {
            _active = active;
            // The native timer holds its handler strongly, which would keep the whole view alive after a lock.
            if (active) _boundary.Tick += OnBoundary;
            else
            {
                _boundary.Stop();
                _boundary.Tick -= OnBoundary;
            }
        }
        if (active) Sync();
    }

    // False when there was nothing to clear.
    public bool ClearSearch()
    {
        if (SearchBox.Text.Length == 0) return false;
        SearchBox.Text = "";
        return true;
    }

    private IEnumerable<AccountCard> Cards => CardPanel.Children.Select(CardIn);

    private static AccountCard CardIn(UIElement slot) => (AccountCard)((Border)slot).Child;

    // Matches the panel to the vault. Cards are reused unless their account object changed or is named in `edited`.
    private void Sync(Guid? edited = null)
    {
        var accounts = _host.Vault.Accounts;
        if (edited is not null || !_shownBefore || !Cards.Select(card => card.Account).SequenceEqual(accounts)) Rebuild(accounts, edited);
        _shownBefore = true;
        RefreshCodes();
    }

    private void Rebuild(IReadOnlyList<Account> accounts, Guid? edited)
    {
        var slots = CardPanel.Children.Cast<Border>().ToDictionary(slot => CardIn(slot).Account);
        CardPanel.Children.Clear();
        for (var i = 0; i < accounts.Count; i++)
        {
            var account = accounts[i];
            if (account.Id == edited || !slots.TryGetValue(account, out var slot))
            {
                slot = new Border { Child = CreateCard(account) };
                var added = _shownBefore;
                var delay = added ? TimeSpan.Zero : Stagger * Math.Min(i, StaggeredCards);
                slot.Loaded += AnimateIn;
                void AnimateIn(object sender, RoutedEventArgs e)
                {
                    ((Border)sender).Loaded -= AnimateIn;
                    Springs.Enter(((Border)sender).Child, delay: delay);
                    if (added) ((Border)sender).StartBringIntoView();
                }
            }
            CardPanel.Children.Add(slot);
        }
        Number();
        Filter();
    }

    private AccountCard CreateCard(Account account)
    {
        var card = new AccountCard(account);
        card.CopyRequested += Copy;
        card.NextCodeRequested += c => _host.Run(() => NextCodeAsync(c));
        card.EditRequested += c => _host.Run(() => EditAsync(c.Account));
        card.ShowQrRequested += c => _host.Run(() => ShowQrAsync(c.Account));
        card.DeleteRequested += c => _host.Run(() => DeleteAsync(c.Account));
        return card;
    }

    private void Number()
    {
        for (var i = 0; i < CardPanel.Children.Count; i++) CardIn(CardPanel.Children[i]).SetPosition(i + 1, CardPanel.Children.Count);
    }

    private void OnBoundary(DispatcherQueueTimer sender, object args) => RefreshCodes();

    private void RefreshCodes()
    {
        _boundary.Stop();
        if (!_active) return;
        var now = DateTimeOffset.UtcNow;
        var next = long.MaxValue;
        foreach (var card in Cards)
        {
            card.Refresh(now);
            if (card.Account.Type != OtpType.Totp) continue;
            var period = card.Account.Period * 1000L;
            next = Math.Min(next, period - now.ToUnixTimeMilliseconds() % period);
        }
        if (next == long.MaxValue) return;
        _boundary.Interval = TimeSpan.FromMilliseconds(next) + BoundarySlack;
        _boundary.Start();
    }

    // Search

    private void Filter()
    {
        var words = SearchBox.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var matches = 0;
        foreach (var slot in CardPanel.Children)
        {
            var account = CardIn(slot).Account;
            var match = words.All(word => account.Issuer.Contains(word, StringComparison.CurrentCultureIgnoreCase)
                                       || account.Name.Contains(word, StringComparison.CurrentCultureIgnoreCase));
            slot.Visibility = ViewHelpers.Visible(match);
            if (match) matches++;
        }
        var empty = CardPanel.Children.Count == 0;
        EmptyState.Visibility = ViewHelpers.Visible(empty);
        NoMatches.Visibility = ViewHelpers.Visible(!empty && matches == 0);
        NoMatchesText.Text = $"No matches for “{SearchBox.Text.Trim()}”";
        SearchBox.IsEnabled = !empty;
    }

    private void OnSearchChanged(object sender, TextChangedEventArgs e) => Filter();

    private void OnClearSearch(object sender, RoutedEventArgs e)
    {
        ClearSearch();
        SearchBox.Focus(FocusState.Programmatic);
    }

    private void OnSearchKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter && SearchBox.Text.Trim().Length > 0)
        {
            e.Handled = true;
            if (FirstVisibleCard() is { } card) Copy(card);
        }
        else if (e.Key == VirtualKey.Down && FirstVisibleCard() is { } card)
        {
            e.Handled = FocusCard(card);
        }
    }

    private AccountCard? FirstVisibleCard() =>
        CardPanel.Children.Where(slot => slot.Visibility == Visibility.Visible).Select(CardIn).FirstOrDefault();

    private static bool FocusCard(AccountCard card) =>
        card.Focus(FocusState.Keyboard) || (FocusManager.FindFirstFocusableElement(card) as Control)?.Focus(FocusState.Keyboard) == true;

    private void OnFindInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        SearchBox.Focus(FocusState.Keyboard);
        SearchBox.SelectAll();
    }

    // Typing anywhere in the view starts a search.
    private void OnCharacterReceived(UIElement sender, CharacterReceivedRoutedEventArgs e)
    {
        if (e.OriginalSource is TextBox || !SearchBox.IsEnabled || !char.IsLetterOrDigit(e.Character)) return;
        e.Handled = true;
        SearchBox.Text += e.Character;
        SearchBox.Focus(FocusState.Keyboard);
        SearchBox.Select(SearchBox.Text.Length, 0);
    }

    // Order

    private void OnMoveInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        if (SearchBox.Text.Length > 0) return;
        var focused = FocusManager.GetFocusedElement(XamlRoot) as DependencyObject;
        while (focused is not null and not AccountCard) focused = VisualTreeHelper.GetParent(focused);
        if (focused is not AccountCard card) return;
        var from = Cards.ToList().IndexOf(card);
        var to = from + (sender.Key == VirtualKey.Up ? -1 : 1);
        if (to < 0 || to >= CardPanel.Children.Count) return;
        _reorder.Move(from, to);
        FocusCard(card);
        OnReordered(from, to);
    }

    private void OnReordered(int from, int to)
    {
        Number();
        var id = CardIn(CardPanel.Children[to]).Account.Id;
        _host.Run(async () =>
        {
            if (!await _host.TrySaveAsync(vault => vault.Move(id, to))) Sync();
        });
    }

    // Card actions

    private void Copy(AccountCard card)
    {
        if (_host.Clipboard.Copy(OtpGenerator.Generate(card.Account, DateTimeOffset.UtcNow))) card.ShowCopied();
        else _host.Toast("The code wasn't copied because another app is using the clipboard. Try again.", ToastKind.Error);
    }

    private async Task NextCodeAsync(AccountCard card)
    {
        var id = card.Account.Id;
        if (await _host.TrySaveAsync(vault => vault.NextHotpCode(id))) Sync();
    }

    private async Task EditAsync(Account account)
    {
        if (await _host.ShowDialogAsync(new AccountDialog(_host, account)) == ContentDialogResult.Primary) Sync(account.Id);
    }

    private async Task ShowQrAsync(Account account)
    {
        if (!await _host.ConfirmIdentityAsync("Show QR code", "The QR code holds the secret for this account. Enter your master password to show it.")) return;
        QrDialog dialog;
        try { dialog = new QrDialog(account); }
        catch (ArgumentException)
        {
            _host.Toast("These names are too long for a QR code. Shorten them and try again.", ToastKind.Error);
            return;
        }
        await _host.ShowDialogAsync(dialog);
    }

    private async Task DeleteAsync(Account account)
    {
        var confirmed = await _host.ConfirmAsync(
            $"Delete {account.Title}?",
            $"You may lose access to {account.Title}. Turn off 2-step verification there first, or set up another way to sign in. Deleting here can't be undone.",
            "Delete", true);
        if (confirmed && await _host.TrySaveAsync(vault => vault.Remove(account.Id))) Sync();
    }

    // Toolbar

    private void OnSettingsClick(object sender, RoutedEventArgs e) => _host.ShowSettings();

    private void OnLockClick(object sender, RoutedEventArgs e) => _host.LockVault();

    private void OnScanScreen(object sender, RoutedEventArgs e) => _host.Run(() => _addFlow.RunAsync(AddSource.Screen));

    private void OnChooseImage(object sender, RoutedEventArgs e) => _host.Run(() => _addFlow.RunAsync(AddSource.Image));

    private void OnPaste(object sender, RoutedEventArgs e) => _host.Run(() => _addFlow.RunAsync(AddSource.Clipboard));

    private void OnEnterKey(object sender, RoutedEventArgs e) => _host.Run(async () =>
    {
        if (await _host.ShowDialogAsync(new AccountDialog(_host)) == ContentDialogResult.Primary) Sync();
    });
}
