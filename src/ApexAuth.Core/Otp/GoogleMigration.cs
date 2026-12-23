using ApexAuth.Core.Models;

namespace ApexAuth.Core.Otp;

public sealed record MigrationBatch(IReadOnlyList<Account> Accounts, int BatchIndex, int BatchSize, int BatchId, int Unsupported);

// Google Authenticator's otpauth-migration://offline?data=<base64 protobuf> transfer format.
public static class GoogleMigration
{
    public const string Scheme = "otpauth-migration://";
    public static bool TryParse(string text, out MigrationBatch batch, out string error) => throw new NotImplementedException();
    // One URI per QR code. Accounts Google can't represent (period != 30, digits not 6 or 8) go to `unsupported`.
    public static IReadOnlyList<string> Build(IReadOnlyList<Account> accounts, out IReadOnlyList<Account> unsupported, int perCode = 10) => throw new NotImplementedException();
}
