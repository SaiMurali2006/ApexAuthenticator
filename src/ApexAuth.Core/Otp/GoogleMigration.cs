using System.Security.Cryptography;
using System.Text;
using ApexAuth.Core.Models;

namespace ApexAuth.Core.Otp;

public sealed record MigrationBatch(IReadOnlyList<Account> Accounts, int BatchIndex, int BatchSize, int BatchId, int Unsupported);

// Google Authenticator's otpauth-migration://offline?data=<base64 protobuf> transfer format.
public static class GoogleMigration
{
    public const string Scheme = "otpauth-migration://";

    private const int MaxTextLength = 64 * 1024;
    private const int MaxBatchSize = 1000;
    private const int GooglePeriod = 30;
    // Keeps each QR code coarse enough for a phone camera, however long the names are.
    private const int MaxPayloadBytes = 1200;

    private static class PayloadField { public const int Entry = 1, Version = 2, BatchSize = 3, BatchIndex = 4, BatchId = 5; }
    private static class EntryField { public const int Secret = 1, Name = 2, Issuer = 3, Algorithm = 4, Digits = 5, Type = 6, Counter = 7; }

    public static bool TryParse(string text, out MigrationBatch batch, out string error)
    {
        batch = new MigrationBatch([], 0, 1, 0, 0);

        var rest = text.AsSpan().Trim();
        if (rest.Length > MaxTextLength || !rest.StartsWith(Scheme, StringComparison.OrdinalIgnoreCase))
        {
            error = "This isn't a transfer code from Google Authenticator.";
            return false;
        }

        error = "This transfer code is damaged. Export it again from Google Authenticator.";
        var question = rest.IndexOf('?');
        if (question < 0 || UriQuery.Find(rest[(question + 1)..], "data") is not { } data) return false;
        if (!TryDecodeBase64(data, out var payload)) return false;

        var accounts = new List<Account>();
        try
        {
            if (!TryReadPayload(payload, accounts, out var parsed))
            {
                foreach (var account in accounts) CryptographicOperations.ZeroMemory(account.Secret);
                return false;
            }
            if (accounts.Count == 0 && parsed.Unsupported == 0)
            {
                error = "This transfer code has no accounts in it.";
                return false;
            }
            batch = parsed;
            error = "";
            return true;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(payload);
        }
    }

    // One URI per QR code, each with at most `perCode` accounts and fewer when long names would make the code too dense.
    // Accounts Google can't represent (period != 30, digits not 6 or 8) go to `unsupported`.
    public static IReadOnlyList<string> Build(IReadOnlyList<Account> accounts, out IReadOnlyList<Account> unsupported, int perCode = 10)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(perCode, 1);

        var rejected = new List<Account>();
        var codes = new List<List<byte[]>>();
        var used = 0;
        foreach (var account in accounts)
        {
            if (!IsRepresentable(account))
            {
                rejected.Add(account);
                continue;
            }
            var entry = WriteEntry(account);
            var size = entry.Length + ProtoWriter.MaxFieldOverhead;
            if (size > MaxPayloadBytes)
            {
                CryptographicOperations.ZeroMemory(entry);
                rejected.Add(account);
                continue;
            }
            if (codes.Count == 0 || codes[^1].Count == perCode || used + size > MaxPayloadBytes)
            {
                codes.Add([]);
                used = 0;
            }
            codes[^1].Add(entry);
            used += size;
        }

        unsupported = rejected;
        var batchId = RandomNumberGenerator.GetInt32(1, int.MaxValue);
        return codes.Select((entries, index) => WriteUri(entries, index, codes.Count, batchId)).ToList();
    }

    private static bool IsRepresentable(Account account) =>
        account.Secret.Length > 0
        && account.Digits is 6 or 8
        && (account.Type == OtpType.Hotp || account.Period == GooglePeriod);

    private static byte[] WriteEntry(Account account)
    {
        var issuer = AccountText.Clean(account.Issuer);
        var name = AccountText.Clean(account.Name);
        if (name.Length == 0) name = issuer;

        var buffer = new byte[account.Secret.Length + Encoding.UTF8.GetByteCount(name) + Encoding.UTF8.GetByteCount(issuer)
            + 7 * ProtoWriter.MaxFieldOverhead];
        var writer = new ProtoWriter(buffer);
        writer.WriteBytes(EntryField.Secret, account.Secret);
        writer.WriteText(EntryField.Name, name);
        writer.WriteText(EntryField.Issuer, issuer);
        writer.WriteNumber(EntryField.Algorithm, account.Algorithm switch { OtpHash.Sha256 => 2, OtpHash.Sha512 => 3, _ => 1 });
        writer.WriteNumber(EntryField.Digits, account.Digits == 8 ? 2 : 1);
        writer.WriteNumber(EntryField.Type, account.Type == OtpType.Hotp ? 1 : 2);
        if (account.Type == OtpType.Hotp) writer.WriteNumber(EntryField.Counter, account.Counter);

        var entry = buffer[..writer.Length];
        CryptographicOperations.ZeroMemory(buffer);
        return entry;
    }

    private static string WriteUri(List<byte[]> entries, int index, int count, int batchId)
    {
        var buffer = new byte[entries.Sum(e => e.Length + ProtoWriter.MaxFieldOverhead) + 4 * ProtoWriter.MaxFieldOverhead];
        var writer = new ProtoWriter(buffer);
        foreach (var entry in entries)
        {
            writer.WriteBytes(PayloadField.Entry, entry);
            CryptographicOperations.ZeroMemory(entry);
        }
        writer.WriteNumber(PayloadField.Version, 1);
        writer.WriteNumber(PayloadField.BatchSize, count);
        writer.WriteNumber(PayloadField.BatchIndex, index);
        writer.WriteNumber(PayloadField.BatchId, batchId);

        var data = Convert.ToBase64String(buffer.AsSpan(0, writer.Length));
        CryptographicOperations.ZeroMemory(buffer);
        return $"{Scheme}offline?data={Uri.EscapeDataString(data)}";
    }

    private static bool TryDecodeBase64(string data, out byte[] payload)
    {
        // Encoders that forget to escape '+' turn it into a space.
        data = data.Replace(' ', '+').Replace('-', '+').Replace('_', '/').TrimEnd('=');
        data = data.PadRight((data.Length + 3) / 4 * 4, '=');
        var buffer = new byte[data.Length / 4 * 3];
        var valid = Convert.TryFromBase64String(data, buffer, out var length);
        payload = valid ? buffer[..length] : [];
        CryptographicOperations.ZeroMemory(buffer);
        return valid;
    }

    private static bool TryReadPayload(ReadOnlySpan<byte> payload, List<Account> accounts, out MigrationBatch batch)
    {
        batch = null!;
        int size = 0, index = 0, id = 0, unsupported = 0;
        var reader = new ProtoReader(payload);
        while (!reader.AtEnd)
        {
            if (!reader.TryReadTag(out var field, out var wire)) return false;
            if (field == PayloadField.Entry && wire == WireType.Bytes)
            {
                if (!reader.TryReadBytes(out var entry) || !TryReadEntry(entry, out var account)) return false;
                if (account is null) unsupported++;
                else accounts.Add(account);
            }
            else if (field is PayloadField.BatchSize or PayloadField.BatchIndex or PayloadField.BatchId && wire == WireType.Varint)
            {
                if (!reader.TryReadVarint(out var value)) return false;
                if (field == PayloadField.BatchSize) size = (int)value;
                else if (field == PayloadField.BatchIndex) index = (int)value;
                else id = (int)value;
            }
            else if (!reader.TrySkip(wire)) return false;
        }

        if (size == 0) size = 1;
        if (size is < 0 or > MaxBatchSize || index < 0 || index >= size) return false;
        batch = new MigrationBatch(accounts, index, size, id, unsupported);
        return true;
    }

    // Returns false for malformed data. A well-formed entry ApexAuth can't use gives a null account.
    private static bool TryReadEntry(ReadOnlySpan<byte> entry, out Account? account)
    {
        account = null;
        ReadOnlySpan<byte> secret = default, name = default, issuer = default;
        ulong algorithm = 0, digits = 0, type = 0, counter = 0;
        var reader = new ProtoReader(entry);
        while (!reader.AtEnd)
        {
            if (!reader.TryReadTag(out var field, out var wire)) return false;
            if (field is EntryField.Secret or EntryField.Name or EntryField.Issuer && wire == WireType.Bytes)
            {
                if (!reader.TryReadBytes(out var value)) return false;
                if (field == EntryField.Secret) secret = value;
                else if (field == EntryField.Name) name = value;
                else issuer = value;
            }
            else if (field is >= EntryField.Algorithm and <= EntryField.Counter && wire == WireType.Varint)
            {
                if (!reader.TryReadVarint(out var value)) return false;
                if (field == EntryField.Algorithm) algorithm = value;
                else if (field == EntryField.Digits) digits = value;
                else if (field == EntryField.Type) type = value;
                else counter = value;
            }
            else if (!reader.TrySkip(wire)) return false;
        }

        if (secret.IsEmpty || algorithm > 3 || digits > 2 || type > 2 || counter > long.MaxValue) return true;

        var issuerText = Encoding.UTF8.GetString(issuer);
        var nameText = Encoding.UTF8.GetString(name);
        AccountText.TryRemoveIssuer(ref nameText, issuerText);
        // Unspecified (0) means Google's defaults: SHA-1, six digits, time-based.
        account = new Account
        {
            Issuer = AccountText.Clean(issuerText),
            Name = AccountText.Clean(nameText),
            Secret = secret.ToArray(),
            Algorithm = algorithm switch { 2 => OtpHash.Sha256, 3 => OtpHash.Sha512, _ => OtpHash.Sha1 },
            Digits = digits == 2 ? 8 : 6,
            Type = type == 1 ? OtpType.Hotp : OtpType.Totp,
            Counter = type == 1 ? (long)counter : 0,
        };
        return true;
    }
}
