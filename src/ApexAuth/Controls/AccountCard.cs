using ApexAuth.Core.Models;
using Microsoft.UI.Xaml.Controls;

namespace ApexAuth.Controls;

// Click or Enter copies. Overflow and right-click menus hold Edit, Show QR, Delete. HOTP shows a "next code" button instead of the ring.
public sealed partial class AccountCard : UserControl
{
    public AccountCard(Account account) => throw new NotImplementedException();
    public Account Account => throw new NotImplementedException();
    public event Action<AccountCard>? CopyRequested { add => throw new NotImplementedException(); remove => throw new NotImplementedException(); }
    public event Action<AccountCard>? NextCodeRequested { add => throw new NotImplementedException(); remove => throw new NotImplementedException(); }
    public event Action<AccountCard>? EditRequested { add => throw new NotImplementedException(); remove => throw new NotImplementedException(); }
    public event Action<AccountCard>? ShowQrRequested { add => throw new NotImplementedException(); remove => throw new NotImplementedException(); }
    public event Action<AccountCard>? DeleteRequested { add => throw new NotImplementedException(); remove => throw new NotImplementedException(); }
    // Recomputes the code; animates only when it changed.
    public void Refresh(DateTimeOffset now) => throw new NotImplementedException();
    public void ShowCopied() => throw new NotImplementedException();
}
