# Apex.Qr

Finds QR codes in pixels, and turns text into a QR code. It gets pixels and gives back text, on any system. Where the pixels come from is the caller's business.

## What it promises

- It keeps no pixels and no text after a call.
- A picture without a code, or with a broken one, gives an empty list.

## Read it in this order

| File | What it does |
| --- | --- |
| `QrCodec.cs` | The two public calls: `Decode` and `Encode` |
| `QrScanner.cs` | Finds codes in a whole screen, at any size and in light or dark |
| `GrayImage.cs` | Brightness of each pixel, and scaling |

## Use it

```csharp
IReadOnlyList<string> texts = QrCodec.Decode(bgra, width, height);
bool[,] modules = QrCodec.Encode("otpauth://…");
```

A picture of a setup code is a secret. Wipe its pixels after `Decode`.

## What it builds on

| Module or package | For |
| --- | --- |
| ZXing.Net | Reading and making single codes |

## What it may touch

Nothing.

## Check it

```powershell
dotnet test tests/Apex.Qr.Tests
```
