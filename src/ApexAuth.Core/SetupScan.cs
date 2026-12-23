using Apex.Otp;

namespace ApexAuth.Core;

public enum AddSource { Screen, Image, Clipboard }

// Codes that couldn't be read are only counted. Without any accounts, Problem says why. The caller zeroes the secrets.
public sealed record SetupRound(IReadOnlyList<Account> Accounts, int LeftOut, string? Problem);

// Turns the text of QR codes and copied links into accounts, over as many rounds as a Google Authenticator transfer needs.
public sealed class SetupScan
{
    private const string AnySetupLink = "otpauth";
    private const string AccountLink = "otpauth://";

    private readonly HashSet<(int Batch, int Index)> _seen = [];
    private MigrationBatch? _transfer;

    // How far the last transfer is. Null when there was none or all of its codes were read.
    public (int Done, int Total)? Unfinished
    {
        get
        {
            if (_transfer is null) return null;
            var done = _seen.Count(code => code.Batch == _transfer.BatchId);
            return done < _transfer.BatchSize ? (done, _transfer.BatchSize) : null;
        }
    }

    public SetupRound Read(IReadOnlyList<string> codes, AddSource source)
    {
        var accounts = new List<Account>();
        var (unsupported, unreadable) = (0, 0);
        string? problem = null;
        foreach (var code in codes)
        {
            string error;
            if (code.StartsWith(GoogleMigration.Scheme, StringComparison.OrdinalIgnoreCase))
            {
                if (GoogleMigration.TryParse(code, out var batch, out error))
                {
                    accounts.AddRange(batch.Accounts);
                    unsupported += batch.Unsupported;
                    _seen.Add((batch.BatchId, batch.BatchIndex));
                    _transfer = batch;
                    continue;
                }
            }
            else if (OtpAuthUri.TryParse(code, out var account, out error))
            {
                accounts.Add(account);
                continue;
            }
            problem ??= error;
            // Other QR codes on the screen have nothing to do with us, but a broken setup code is worth a mention.
            if (code.StartsWith(AnySetupLink, StringComparison.OrdinalIgnoreCase)) unreadable++;
        }

        if (accounts.Count > 0) problem = null;
        else if (unsupported > 0) problem = $"{ApexAuthApp.Identity.Name} can't read the type of code in this transfer.";
        else problem ??= NothingFound(source);
        return new(accounts, unsupported + unreadable, problem);
    }

    // Setup links in copied text, one on each line.
    public static IReadOnlyList<string> LinksIn(string text) =>
        [.. text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Where(line => line.StartsWith(AccountLink, StringComparison.OrdinalIgnoreCase) || line.StartsWith(GoogleMigration.Scheme, StringComparison.OrdinalIgnoreCase))
            .Distinct()];

    private static string NothingFound(AddSource source) => source switch
    {
        AddSource.Screen => "No QR code found on your screen. Make it larger, keep all of it visible and try again.",
        AddSource.Image => "No QR code found in that image. Try a sharper or larger one.",
        _ => "There's no QR code or setup link on the clipboard. Copy one and try again."
    };
}
