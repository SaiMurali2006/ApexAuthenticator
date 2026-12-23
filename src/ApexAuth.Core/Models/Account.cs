using System.Text.Json.Serialization;

namespace ApexAuth.Core.Models;

public enum OtpType { Totp, Hotp }
public enum OtpHash { Sha1, Sha256, Sha512 }

public sealed class Account
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Issuer { get; set; } = "";
    public string Name { get; set; } = "";
    public byte[] Secret { get; set; } = [];
    public OtpType Type { get; set; } = OtpType.Totp;
    public OtpHash Algorithm { get; set; } = OtpHash.Sha1;
    public int Digits { get; set; } = 6;
    public int Period { get; set; } = 30;
    public long Counter { get; set; }
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

    [JsonIgnore] public string Title => Issuer.Length > 0 ? Issuer : Name;
    [JsonIgnore] public string Subtitle => Issuer.Length > 0 ? Name : "";
}
