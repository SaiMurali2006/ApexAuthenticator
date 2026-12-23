# Apex.Otp

One-time codes: makes the 6 to 8 digits, and reads and writes setup links and Google Authenticator transfers. Pure calculation, on any system.

## What it promises

- Codes match RFC 4226 (HOTP) and RFC 6238 (TOTP), checked against the test values printed in both.
- Any input, however broken, ends in an account or in an error message. Links and QR codes come from strangers, so nothing in them is trusted.
- Error messages never repeat the link or the secret.

## Read it in this order

| File | What it does |
| --- | --- |
| `OtpGenerator.cs` | Secret and time in, code out |
| `Account.cs`, `AccountText.cs` | One account, and how its names are cleaned up for display |
| `Base32.cs` | Setup keys |
| `OtpAuthUri.cs`, `UriQuery.cs` | `otpauth://` links |
| `GoogleMigration.cs`, `Protobuf.cs` | `otpauth-migration://` transfers |

## Use it

```csharp
if (OtpAuthUri.TryParse(link, out var account, out var error))
    Show(OtpGenerator.Generate(account, DateTimeOffset.UtcNow));
```

## What it builds on

Nothing.

## What it may touch

| What | For |
| --- | --- |
| Cryptography | HMAC, the calculation behind every code |

## Check it

```powershell
dotnet test tests/Apex.Otp.Tests
```
