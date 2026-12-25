using Apex.Design;
using Apex.Otp;
using Apex.Shell;
using Apex.UI;
using ApexAuth.Controls;
using ApexAuth.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using DispatcherQueue = Microsoft.UI.Dispatching.DispatcherQueue;
using DispatcherQueueTimer = Microsoft.UI.Dispatching.DispatcherQueueTimer;

namespace ApexAuth.Views;

// Kept alive while the vault is unlocked, so search text and scroll position survive a visit to settings.
public sealed partial class VaultView : UserControl, IHomeView
{
    // Lands just after the boundary, so a timer that fires a touch early can't show the old code for another period.
    private static readonly TimeSpan BoundarySlack = TimeSpan.FromMilliseconds(20);

    private readonly AppHost _host;
    private readonly AddFlow _addFlow;
    private readonly DispatcherQueueTimer _boundary;
    private Dictionary<Guid, Account> _accounts = [];
    private bool _active;

    public VaultView(AppHost host)
    {
        InitializeComponent();
        _host = host;
        _addFlow = new AddFlow(host, () => Sync());
        _boundary = DispatcherQueue.GetForCurrentThread().CreateTimer();
        _boundary.IsRepeating = false;
        List.Matches = (id, search) => AccountSearch.Matches(_accounts[id], search);
        List.SettingsRequested += host.ShowSettings;
        List.LockRequested += host.LockVault;
        Loaded += (_, _) => List.FocusStart();
    }

    // Codes tick only while the view is on screen.
    public void SetActive(bool visible)
    {
        if (visible != _active)
        {
            _active = visible;
            // The native timer holds its handler strongly, which would keep the whole view alive after a lock.
            if (visible) _boundary.Tick += OnBoundary;
            else
            {
                _boundary.Stop();
                _boundary.Tick -= OnBoundary;
            }
        }
        if (visible) Sync();
    }

    public bool GoBack() => List.ClearSearch();

    // Matches the list to the vault. Cards are reused, except the one of an account that was `edited`.
    private void Sync(Guid? edited = null)
    {
        _accounts = _host.Vault.Items.ToDictionary(account => account.Id);
        List.Show([.. _host.Vault.Items.Select(account => account.Id)], CreateCard);
        if (edited is { } id) List.Renew(id);
        RefreshCodes();
    }

    private ItemCard CreateCard(Guid id)
    {
        var account = _accounts[id];
        var card = new ItemCard(id);
        _ = new AccountCode(card, account, () => _host.Run(() => NextCodeAsync(id)));
        card.Invoked += Copy;
        card.MenuItems = () =>
        [
            new("Copy code", "\uE8C8", () => Copy(card)),
            new("Edit", "\uE70F", () => _host.Run(() => EditAsync(id))),
            new("Show QR code", "\uED14", () => _host.Run(() => ShowQrAsync(id))),
            new("Delete", "\uE74D", () => _host.Run(() => DeleteAsync(id)), Destructive: true, StartsGroup: true),
        ];
        return card;
    }

    private void OnBoundary(DispatcherQueueTimer sender, object args) => RefreshCodes();

    private void RefreshCodes()
    {
        _boundary.Stop();
        if (!_active) return;
        var now = DateTimeOffset.UtcNow;
        foreach (var card in List.Cards) ((AccountCode)card.Detail!).Refresh(now);
        // Of all accounts, because a card that is made later relies on the timer too.
        if (OtpGenerator.UntilNextCode(_accounts.Values, now) is not { } next) return;
        _boundary.Interval = next + BoundarySlack;
        _boundary.Start();
    }

    private void OnMoved(Guid id, int index) => _host.Run(async () =>
    {
        if (!await _host.TrySaveAsync(vault => vault.Move(id, index))) Sync();
    });

    // Card actions. What a card or an open menu was made from may be wiped by now, so the account comes fresh from the vault.

    private void Copy(ItemCard card)
    {
        if (_host.Vault.Get(card.Id) is not { } account) return;
        if (_host.Clipboard.Copy(OtpGenerator.Generate(account, DateTimeOffset.UtcNow))) card.ShowCopied();
        else _host.Toast("The code wasn't copied because another app is using the clipboard. Try again.", ToastKind.Error);
    }

    private async Task NextCodeAsync(Guid id)
    {
        if (await _host.TrySaveAsync(vault => vault.NextHotpCode(id))) Sync();
    }

    private async Task EditAsync(Guid id)
    {
        if (_host.Vault.Get(id) is { } account && await _host.ShowDialogAsync(new AccountDialog(_host, account)) == ContentDialogResult.Primary) Sync(id);
    }

    private async Task ShowQrAsync(Guid id)
    {
        if (!await _host.ConfirmIdentityAsync("Show QR code", "The QR code holds the secret for this account. Enter your master password to show it.") || _host.Vault.Get(id) is not { } account) return;
        QrDialog dialog;
        try { dialog = new QrDialog(account); }
        catch (ArgumentException)
        {
            _host.Toast("These names are too long for a QR code. Shorten them and try again.", ToastKind.Error);
            return;
        }
        await _host.ShowDialogAsync(dialog);
    }

    private async Task DeleteAsync(Guid id)
    {
        if (_host.Vault.Get(id) is not { } account) return;
        var confirmed = await _host.ConfirmAsync(
            $"Delete {account.Title}?",
            $"You may lose access to {account.Title}. Turn off 2-step verification there first, or set up another way to sign in. Deleting here can't be undone.",
            "Delete", true);
        if (confirmed && await _host.TrySaveAsync(vault => vault.Remove(id))) Sync();
    }

    // Adding

    private void OnScanScreen(object sender, RoutedEventArgs e) => _host.Run(() => _addFlow.RunAsync(AddSource.Screen));

    private void OnChooseImage(object sender, RoutedEventArgs e) => _host.Run(() => _addFlow.RunAsync(AddSource.Image));

    private void OnPaste(object sender, RoutedEventArgs e) => _host.Run(() => _addFlow.RunAsync(AddSource.Clipboard));

    private void OnEnterKey(object sender, RoutedEventArgs e) => _host.Run(async () =>
    {
        if (await _host.ShowDialogAsync(new AccountDialog(_host)) == ContentDialogResult.Primary) Sync();
    });
}
