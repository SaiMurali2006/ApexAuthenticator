using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ApexAuth.Core.Security;
using ApexAuth.Core.Vault;
using NSec.Cryptography;

namespace ApexAuth.Core.Tests.Vault;

public sealed class VaultFormatTests : VaultTestBase
{
    private static readonly byte[] Signature = Enumerable.Range(0, 256).Select(i => (byte)(i * 3)).ToArray();
    private static readonly byte[] Entropy = Enumerable.Range(0, 16).Select(i => (byte)(i * 11)).ToArray();

    private static RecoveryPhrase Phrase => new(Entropy.ToArray());

    private JsonObject NewFileJson(string? directory = null)
    {
        var vault = NewService(directory);
        vault.Create(Password);
        vault.AddRange([Totp("A", 1)]);
        vault.EnableQuickUnlock(VaultService.NewQuickUnlockChallenge(), Signature);
        vault.SetRecoveryPhrase(Phrase);
        return ParseJson(File.ReadAllBytes(vault.VaultPath));
    }

    [Fact]
    public void The_envelope_is_readable_camel_case_json_without_account_data()
    {
        var json = NewFileJson();
        Assert.Equal(["app", "version", "slots", "payload"], json.Select(p => p.Key));
        Assert.Equal(["password", "hello", "recovery"], json["slots"]!.AsObject().Select(p => p.Key));
        Assert.Equal(["kdf", "memoryKiB", "passes", "lanes", "salt", "nonce", "wrappedKey"], json["slots"]!["password"]!.AsObject().Select(p => p.Key));
        Assert.Equal(["kdf", "challenge", "nonce", "wrappedKey"], json["slots"]!["hello"]!.AsObject().Select(p => p.Key));
        Assert.Equal(["kdf", "publicKey", "ephemeralKey", "nonce", "wrappedKey"], json["slots"]!["recovery"]!.AsObject().Select(p => p.Key));
        Assert.Equal(["nonce", "ciphertext"], json["payload"]!.AsObject().Select(p => p.Key));
        Assert.Contains("\n", Encoding.UTF8.GetString(DiskBytes));
    }

    // Written once by this implementation. If one stops opening, existing vaults have stopped opening.
    [Theory]
    [InlineData(GoldenVault.JsonV2)]
    [InlineData(GoldenVault.JsonV3)]
    public void A_stored_file_still_opens(string json)
    {
        File.WriteAllText(VaultPath, json);
        var vault = NewService();
        vault.Unlock(GoldenVault.Password);
        Assert.Equal(GoldenVault.Accounts, Describe(vault.Accounts));
        vault.Lock();
        vault.UnlockWithSignature(GoldenVault.Signature);
        Assert.Equal(GoldenVault.Accounts, Describe(vault.Accounts));
    }

    [Fact]
    public void A_stored_v3_file_still_opens_with_its_phrase()
    {
        File.WriteAllText(VaultPath, GoldenVault.JsonV3);
        using var phrase = RecoveryPhrase.Parse(GoldenVault.Phrase);
        var vault = NewService();
        vault.Recover(phrase, OtherPassword);
        Assert.Equal(GoldenVault.Accounts, Describe(vault.Accounts));
    }

    [Fact]
    public void A_v2_file_becomes_v3_on_its_next_save_and_opens_the_same_ways()
    {
        File.WriteAllText(VaultPath, GoldenVault.JsonV2);
        var vault = NewService();
        Assert.True(vault.HasQuickUnlock);
        Assert.False(vault.HasRecoveryPhrase);
        vault.Unlock(GoldenVault.Password);
        Assert.Equal(2, (int)ParseJson(DiskBytes)["version"]!);

        vault.SetRecoveryPhrase(Phrase);
        Assert.Equal(3, (int)ParseJson(DiskBytes)["version"]!);
        Assert.Equal(GoldenVault.Accounts, Describe(Reopen(GoldenVault.Password).Accounts));
        vault.UnlockWithSignature(GoldenVault.Signature);
        Assert.Equal(GoldenVault.Accounts, Describe(vault.Accounts));
        vault.Lock();
        vault.Recover(Phrase, OtherPassword);
        Assert.Equal(GoldenVault.Accounts, Describe(vault.Accounts));
    }

    [Fact]
    public void A_v2_backup_still_imports()
    {
        var backup = Path.Combine(Dir, "backup");
        File.WriteAllText(backup, GoldenVault.JsonV2);
        Assert.False(VaultService.BackupHasRecoveryPhrase(backup));
        var vault = NewVault();
        Assert.Equal(new ImportResult(2, 0), vault.ImportBackup(backup, GoldenVault.Password));
        Assert.Equal(GoldenVault.Accounts, Describe(vault.Accounts));
    }

    [Fact]
    public void A_v3_file_cannot_pass_for_a_v2_file()
    {
        var json = NewFileJson();
        json["version"] = 2;
        WriteJson(json);
        Assert.Throws<VaultCorruptException>(() => NewService().Unlock(Password));
        json["slots"]!.AsObject().Remove("recovery");
        WriteJson(json);
        Assert.Throws<VaultCorruptException>(() => NewService().Unlock(Password));
    }

    // Opens a vault from the written description of the format, without any of the production crypto code.
    [Fact]
    public void The_format_matches_its_description()
    {
        var json = NewFileJson();
        var aead = AeadAlgorithm.XChaCha20Poly1305;
        byte[] Bytes(string path) => Convert.FromBase64String((string)path.Split('.').Aggregate((JsonNode)json, (node, name) => node[name]!)!);
        byte[] Fields(params object[] fields) => fields.SelectMany(field =>
        {
            var bytes = field switch
            {
                string text => Encoding.UTF8.GetBytes(text),
                int number => LittleEndian(number),
                _ => (byte[])field
            };
            return LittleEndian(bytes.Length).Concat(bytes);
        }).ToArray();

        var argon2 = PasswordBasedKeyDerivationAlgorithm.Argon2id(new Argon2Parameters
        {
            MemorySize = FastCost.MemoryKiB, NumberOfPasses = FastCost.Passes, DegreeOfParallelism = 1
        });
        var salt = Bytes("slots.password.salt");
        var derived = argon2.DeriveBytes(Encoding.UTF8.GetBytes(Password), salt, 32);
        using var passwordKey = KeyDerivationAlgorithm.HkdfSha256.DeriveKey(derived, [], "ApexAuth v2 password slot"u8, aead);
        var dataKey = aead.Decrypt(passwordKey, Bytes("slots.password.nonce"),
            Fields("ApexAuth", "key slot", 2, "password", "argon2id", FastCost.MemoryKiB, FastCost.Passes, 1, salt),
            Bytes("slots.password.wrappedKey"));
        Assert.NotNull(dataKey);

        var challenge = Bytes("slots.hello.challenge");
        using var helloKey = KeyDerivationAlgorithm.HkdfSha256.DeriveKey(Signature, challenge, "ApexAuth v2 hello slot"u8, aead);
        Assert.Equal(dataKey, aead.Decrypt(helloKey, Bytes("slots.hello.nonce"),
            Fields("ApexAuth", "key slot", 2, "hello", "hkdf-sha256", challenge), Bytes("slots.hello.wrappedKey")));

        var publicKey = Bytes("slots.recovery.publicKey");
        var ephemeralKey = Bytes("slots.recovery.ephemeralKey");
        var seed = KeyDerivationAlgorithm.HkdfSha256.DeriveBytes(Entropy, [], "ApexAuth v3 recovery phrase"u8, 32);
        using var phraseKey = Key.Import(KeyAgreementAlgorithm.X25519, seed, KeyBlobFormat.RawPrivateKey);
        Assert.Equal(publicKey, phraseKey.PublicKey.Export(KeyBlobFormat.RawPublicKey));
        using var shared = KeyAgreementAlgorithm.X25519.Agree(phraseKey, PublicKey.Import(KeyAgreementAlgorithm.X25519, ephemeralKey, KeyBlobFormat.RawPublicKey));
        using var recoveryKey = KeyDerivationAlgorithm.HkdfSha256.DeriveKey(shared!, [.. ephemeralKey, .. publicKey], "ApexAuth v3 recovery slot"u8, aead);
        Assert.Equal(dataKey, aead.Decrypt(recoveryKey, Bytes("slots.recovery.nonce"),
            Fields("ApexAuth", "key slot", 3, "recovery", "x25519-hkdf-sha256", publicKey, ephemeralKey), Bytes("slots.recovery.wrappedKey")));

        using var key = Key.Import(aead, dataKey, KeyBlobFormat.RawSymmetricKey);
        var plaintext = aead.Decrypt(key, Bytes("payload.nonce"), Fields("ApexAuth", "payload", 3), Bytes("payload.ciphertext"));
        Assert.NotNull(plaintext);
        Assert.Equal(0, plaintext.Length % 1024);
        var payload = JsonNode.Parse(plaintext)!;
        Assert.Equal(2, (int)payload["version"]!);
        Assert.Equal(publicKey, Convert.FromBase64String((string)payload["recoveryKey"]!));
        Assert.Equal("totp", (string)payload["accounts"]![0]!["type"]!);
        Assert.Equal("sha1", (string)payload["accounts"]![0]!["algorithm"]!);
    }

    [Fact]
    public void Associated_data_changes_with_every_slot_parameter()
    {
        var password = new PasswordSlot { Kdf = "argon2id", MemoryKiB = 64, Passes = 2, Lanes = 1, Salt = new byte[16], Nonce = [], WrappedKey = [] };
        var hello = new HelloSlot { Kdf = "hkdf-sha256", Challenge = new byte[32], Nonce = [], WrappedKey = [] };
        var recovery = new RecoverySlot { Kdf = "x25519-hkdf-sha256", PublicKey = new byte[32], EphemeralKey = new byte[32], Nonce = [], WrappedKey = [] };
        byte[][] all =
        [
            VaultCrypto.AssociatedData(password),
            VaultCrypto.AssociatedData(password with { Kdf = "argon2i" }),
            VaultCrypto.AssociatedData(password with { MemoryKiB = 65 }),
            VaultCrypto.AssociatedData(password with { Passes = 3 }),
            VaultCrypto.AssociatedData(password with { MemoryKiB = 2, Passes = 64 }),
            VaultCrypto.AssociatedData(password with { Lanes = 2 }),
            VaultCrypto.AssociatedData(password with { Salt = [1, .. new byte[15]] }),
            VaultCrypto.AssociatedData(hello),
            VaultCrypto.AssociatedData(hello with { Kdf = "hkdf-sha512" }),
            VaultCrypto.AssociatedData(hello with { Challenge = [1, .. new byte[31]] }),
            VaultCrypto.AssociatedData(recovery),
            VaultCrypto.AssociatedData(recovery with { Kdf = "x25519-hkdf-sha512" }),
            VaultCrypto.AssociatedData(recovery with { PublicKey = [1, .. new byte[31]] }),
            VaultCrypto.AssociatedData(recovery with { EphemeralKey = [1, .. new byte[31]] }),
            VaultCrypto.PayloadAssociatedData(2),
            VaultCrypto.PayloadAssociatedData(3)
        ];
        Assert.Equal(all.Length, all.Select(Convert.ToHexString).Distinct().Count());
    }

    public static TheoryData<string, bool> TamperedFields => new()
    {
        { "app", true }, { "version", true },
        { "slots.password.kdf", true }, { "slots.password.memoryKiB", false }, { "slots.password.passes", false },
        { "slots.password.lanes", true }, { "slots.password.salt", false }, { "slots.password.nonce", false },
        { "slots.password.wrappedKey", false },
        { "slots.hello.kdf", true }, { "slots.hello.challenge", false }, { "slots.hello.nonce", false }, { "slots.hello.wrappedKey", false },
        { "slots.recovery.kdf", true }, { "slots.recovery.publicKey", false }, { "slots.recovery.ephemeralKey", false },
        { "slots.recovery.nonce", false }, { "slots.recovery.wrappedKey", false },
        { "payload.nonce", true }, { "payload.ciphertext", true }
    };

    [Theory]
    [MemberData(nameof(TamperedFields))]
    public void Tampering_with_any_field_is_detected(string path, bool reportedAsCorrupt)
    {
        var original = NewFileJson();
        var names = path.Split('.');
        var slot = names.Length > 2 ? names[1] : "";

        foreach (var value in TamperedValues(Parent(original, names)[names[^1]]!))
        {
            var json = original.DeepClone().AsObject();
            Parent(json, names)[names[^1]] = value;
            WriteJson(json);

            var vault = NewService();
            var error = Record.Exception(() =>
            {
                if (slot == "hello") vault.UnlockWithSignature(Signature);
                else if (slot == "recovery") vault.Recover(Phrase, OtherPassword);
                else vault.Unlock(Password);
            });
            if (reportedAsCorrupt) Assert.IsType<VaultCorruptException>(error);
            else if (slot == "recovery") Assert.IsType<WrongRecoveryPhraseException>(error);
            else Assert.IsType<WrongPasswordException>(error);
            Assert.Equal(VaultState.Locked, vault.State);
        }
    }

    [Theory]
    [MemberData(nameof(TamperedFields))]
    public void A_missing_null_or_mistyped_field_is_corrupt(string path, bool _)
    {
        var original = NewFileJson();
        var names = path.Split('.');
        Action<JsonObject>[] changes =
        [
            parent => parent.Remove(names[^1]),
            parent => parent[names[^1]] = null,
            parent => parent[names[^1]] = new JsonArray(),
            parent => parent[names[^1]] = "",
            parent => parent["x" + names[^1]] = 1
        ];
        foreach (var change in changes)
        {
            var json = original.DeepClone().AsObject();
            change(Parent(json, names));
            WriteJson(json);
            Assert.Throws<VaultCorruptException>(() => NewService().Unlock(Password));
        }
    }

    [Fact]
    public void The_tamper_cases_cover_every_field()
    {
        static IEnumerable<string> Leaves(JsonNode node, string path) =>
            node is JsonObject parent ? parent.SelectMany(p => Leaves(p.Value!, path + "." + p.Key)) : [path[1..]];
        Assert.Equal(Leaves(NewFileJson(), ""), TamperedFields.Select(row => (string)row[0]));
    }

    [Fact]
    public void Parts_cannot_be_swapped_between_files_or_slots()
    {
        var mine = NewFileJson();
        var theirs = NewFileJson(Path.Combine(Dir, "other"));

        void AssertFails<T>(Action<JsonObject> change, string via = "password") where T : Exception
        {
            var json = mine.DeepClone().AsObject();
            change(json);
            WriteJson(json);
            if (via == "hello") Assert.Throws<T>(() => NewService().UnlockWithSignature(Signature));
            else if (via == "recovery") Assert.Throws<T>(() => NewService().Recover(Phrase, OtherPassword));
            else Assert.Throws<T>(() => NewService().Unlock(Password));
        }

        JsonNode Slot(JsonObject json, string name) => json["slots"]![name]!;
        void Splice(JsonNode target, JsonNode source)
        {
            target["nonce"] = source["nonce"]!.DeepClone();
            target["wrappedKey"] = source["wrappedKey"]!.DeepClone();
        }

        // Both files use the same password, signature and phrase, so only the data key gives the swap away.
        AssertFails<VaultCorruptException>(json => json["payload"] = theirs["payload"]!.DeepClone());
        AssertFails<VaultCorruptException>(json => json["slots"]!["password"] = Slot(theirs, "password").DeepClone());
        AssertFails<VaultCorruptException>(json => json["slots"]!["hello"] = Slot(theirs, "hello").DeepClone(), "hello");
        AssertFails<VaultCorruptException>(json => json["slots"]!["recovery"] = Slot(theirs, "recovery").DeepClone(), "recovery");

        AssertFails<WrongPasswordException>(json => Splice(Slot(json, "password"), Slot(theirs, "password")));
        AssertFails<WrongPasswordException>(json => Splice(Slot(json, "password"), Slot(json, "hello")));
        AssertFails<WrongPasswordException>(json => Splice(Slot(json, "hello"), Slot(json, "password")), "hello");
        AssertFails<WrongRecoveryPhraseException>(json => Splice(Slot(json, "recovery"), Slot(theirs, "recovery")), "recovery");
        AssertFails<WrongRecoveryPhraseException>(json => Splice(Slot(json, "recovery"), Slot(json, "password")), "recovery");
    }

    [Fact]
    public void A_damaged_vault_is_set_aside_without_losing_it()
    {
        foreach (var name in new[] { "data.damaged.vault", "data.damaged-2.vault" })
        {
            File.WriteAllText(VaultPath, name);
            var vault = NewService();
            Assert.False(Assert.Throws<VaultCorruptException>(() => vault.Unlock(Password)).NeedsUpdate);
            vault.SetAside();
            Assert.Equal(VaultState.Missing, vault.State);
            Assert.Equal(name, File.ReadAllText(Path.Combine(Dir, name)));
            Assert.Throws<InvalidOperationException>(vault.SetAside);
        }

        var next = NewService();
        next.Create(Password);
        Assert.Throws<InvalidOperationException>(next.SetAside);
        // Only copies from an upgrade may be offered for deletion.
        Assert.Empty(next.FindOldCopies());
    }

    [Fact]
    public void A_truncated_file_is_corrupt_at_every_length()
    {
        NewFileJson();
        var bytes = DiskBytes;
        for (var length = 0; length < bytes.Length; length++)
        {
            Assert.Throws<VaultCorruptException>(() => VaultFile.ReadVersion(bytes.AsMemory(0, length)));
            Assert.Throws<VaultCorruptException>(() => VaultFile.Parse(bytes.AsSpan(0, length)));
        }

        File.WriteAllBytes(VaultPath, bytes[..^1]);
        Assert.Throws<VaultCorruptException>(() => NewService().Unlock(Password));
    }

    [Theory]
    [InlineData("garbage")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("2")]
    [InlineData("\0\0\0\0")]
    [InlineData("<html></html>")]
    [InlineData("{\"version\":2}")]
    [InlineData("{\"version\":0}")]
    [InlineData("{\"version\":-2}")]
    [InlineData("{\"version\":2.5}")]
    [InlineData("{\"\\ud800ersion\":1}")]
    [InlineData("{\"version\":\"2\"}")]
    [InlineData("{\"version\":99999999999}")]
    [InlineData("{\"\\ud800\":1,\"version\":2}")]
    [InlineData("{\"app\":\"\\ud800\",\"version\":2}")]
    [InlineData("{\"version\":2,\"\\ud800\":1}")]
    public void Garbage_is_corrupt(string content)
    {
        File.WriteAllText(VaultPath, content);
        var vault = NewService();
        Assert.Throws<VaultCorruptException>(() => vault.Unlock(Password));
        Assert.Throws<VaultCorruptException>(() => vault.VerifyPassword(Password));
        Assert.Throws<VaultCorruptException>(() => vault.UnlockWithSignature(Signature));
        Assert.Equal(content, File.ReadAllText(VaultPath));
    }

    [Fact]
    public void Random_bytes_deep_nesting_and_huge_files_are_corrupt()
    {
        var noise = new byte[4096];
        new Random(1).NextBytes(noise);
        File.WriteAllBytes(VaultPath, noise);
        Assert.Throws<VaultCorruptException>(() => NewService().Unlock(Password));

        File.WriteAllText(VaultPath, new string('[', 100_000));
        Assert.Throws<VaultCorruptException>(() => NewService().Unlock(Password));

        using (var stream = new FileStream(VaultPath, FileMode.Create)) stream.SetLength(VaultFile.MaxFileSize + 1L);
        Assert.Throws<VaultCorruptException>(() => NewService().Unlock(Password));
    }

    [Theory]
    [InlineData("memoryKiB", "0")]
    [InlineData("memoryKiB", "-1")]
    [InlineData("memoryKiB", "7")]
    [InlineData("memoryKiB", "1048577")]
    [InlineData("memoryKiB", "2147483647")]
    [InlineData("memoryKiB", "4294967296")]
    [InlineData("memoryKiB", "64.5")]
    [InlineData("memoryKiB", "\"64\"")]
    [InlineData("passes", "0")]
    [InlineData("passes", "-1")]
    [InlineData("passes", "17")]
    [InlineData("passes", "2147483647")]
    [InlineData("lanes", "0")]
    [InlineData("lanes", "2")]
    [InlineData("salt", "\"AAAA\"")]
    [InlineData("salt", "\"not base64!\"")]
    public void Hostile_kdf_parameters_are_refused_before_use(string field, string value)
    {
        var json = NewFileJson();
        json["slots"]!["password"]![field] = JsonNode.Parse(value);
        Assert.Throws<VaultCorruptException>(() => VaultFile.Parse(JsonSerializer.SerializeToUtf8Bytes(json)));
        WriteJson(json);
        Assert.Throws<VaultCorruptException>(() => NewService().Unlock(Password));
    }

    [Fact]
    public void The_documented_maximum_cost_is_accepted()
    {
        var json = NewFileJson();
        json["slots"]!["password"]!["memoryKiB"] = 1048576;
        json["slots"]!["password"]!["passes"] = 16;
        Assert.Equal(16, VaultFile.Parse(JsonSerializer.SerializeToUtf8Bytes(json)).Slots.Password.Passes);
    }

    [Fact]
    public void A_newer_vault_or_payload_says_so()
    {
        File.WriteAllText(VaultPath, """{"app":"ApexAuth","version":4,"somethingNew":{}}""");
        var newer = Assert.Throws<VaultCorruptException>(() => NewService().Unlock(Password));
        Assert.Equal(VaultFile.NewerMessage, newer.Message);
        Assert.True(newer.NeedsUpdate);
        Assert.Equal(VaultFile.NewerMessage, Assert.Throws<VaultCorruptException>(() => PayloadCodec.Decode("""{"version":3,"vaults":[]}"""u8.ToArray(), out _)).Message);
    }

    [Theory]
    [InlineData("""{"version":1}""")]
    [InlineData("""{"accounts":[]}""")]
    [InlineData("""{"version":1,"accounts":null}""")]
    [InlineData("""{"version":1,"accounts":[null]}""")]
    [InlineData("""{"version":1,"accounts":[{"issuer":"A"}]}""")]
    [InlineData("""{"version":1,"accounts":[{"secret":"AQID","type":"other"}]}""")]
    [InlineData("""{"version":1,"accounts":[{"secret":"AQID","type":1}]}""")]
    [InlineData("""{"version":1,"accounts":[{"secret":"AQID","issuer":null}]}""")]
    [InlineData("""{"version":1,"accounts":[{"secret":"AQID","digits":0}]}""")]
    [InlineData("""{"version":1,"accounts":[],"extra":1}""")]
    [InlineData("""{"version":1,"recoveryKey":"AQID","accounts":[]}""")]
    [InlineData("""{"version":2,"recoveryKey":"not base64!","accounts":[]}""")]
    [InlineData("""{"version":0,"accounts":[]}""")]
    [InlineData("""{"version":"1","accounts":[]}""")]
    [InlineData("[]")]
    [InlineData("")]
    public void A_malformed_payload_is_corrupt(string json) =>
        Assert.Throws<VaultCorruptException>(() => PayloadCodec.Decode(Encoding.UTF8.GetBytes(json), out _));

    [Fact]
    public void An_authentic_but_unreadable_payload_is_corrupt()
    {
        using var key = VaultCrypto.NewDataKey();
        var file = VaultFile.Seal(key, new KeySlots { Password = VaultCrypto.WrapWithPassword(key, Password, FastCost) }, []);
        File.WriteAllBytes(VaultPath, (file with { Payload = VaultCrypto.Seal(key, new byte[PayloadCodec.BlockSize]) }).Serialize());
        Assert.Throws<VaultCorruptException>(() => NewService().Unlock(Password));
    }

    [Fact]
    public void Padding_hides_the_number_of_accounts()
    {
        var none = PayloadCodec.Encode([]);
        Assert.Equal(1024, none.Length);
        Assert.Equal(none.Length, PayloadCodec.Encode([Totp("A", 1), Totp("B", 2)]).Length);

        var sizes = Enumerable.Range(1, 60).Select(n => PayloadCodec.Encode(Enumerable.Range(0, n).Select(i => Totp("X", (byte)i)).ToList()).Length).ToList();
        Assert.All(sizes, size => Assert.Equal(0, size % 1024));
        Assert.True(sizes.Distinct().Count() < sizes.Count / 2);
    }

    [Fact]
    public void No_nonce_or_ciphertext_ever_repeats()
    {
        const int saves = 200;
        var vault = NewVault(Totp("A", 1));
        var id = vault.Accounts[0].Id;
        var nonces = new HashSet<string>();
        var ciphertexts = new HashSet<string>();
        for (var i = 0; i < saves; i++)
        {
            // Identical content every time, so only the nonce can make a difference.
            vault.Update(vault.Accounts.Single(account => account.Id == id));
            var payload = ParseJson(DiskBytes)["payload"]!;
            Assert.True(nonces.Add((string)payload["nonce"]!));
            Assert.True(ciphertexts.Add((string)payload["ciphertext"]!));
        }

        for (var i = 0; i < 20; i++)
        {
            vault.EnableQuickUnlock(VaultService.NewQuickUnlockChallenge(), Signature);
            vault.ChangePassword(Password, Password);
            Assert.True(nonces.Add((string)ParseJson(DiskBytes)["slots"]!["password"]!["nonce"]!));
            Assert.True(nonces.Add((string)ParseJson(DiskBytes)["payload"]!["nonce"]!));
        }
    }

    private static JsonObject Parent(JsonObject json, string[] names) =>
        names[..^1].Aggregate((JsonNode)json, (node, name) => node[name]!).AsObject();

    private static IEnumerable<JsonNode> TamperedValues(JsonNode value)
    {
        if (value.GetValueKind() == JsonValueKind.Number)
        {
            yield return (int)value + 1;
            yield break;
        }

        var text = (string)value!;
        var bytes = new byte[text.Length];
        if (text.Contains('-') || !Convert.TryFromBase64String(text, bytes, out var length) || length < 16)
        {
            yield return text + "x";
            yield return text.ToUpperInvariant();
            yield break;
        }

        foreach (var index in new[] { 0, length / 2, length - 1 })
        {
            var changed = bytes[..length];
            changed[index] ^= 1;
            yield return Convert.ToBase64String(changed);
        }
    }

    private static byte[] LittleEndian(int value)
    {
        var bytes = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
        return bytes;
    }
}
