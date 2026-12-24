using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ApexPass.Core;

// Unencrypted JSON exports of Bitwarden, for one person or an organisation.
// Read token by token, because a JsonDocument or a model would leave copies of the passwords behind.
internal static class BitwardenJson
{
    // Item types from 4 on (identities, SSH keys, bank accounts, documents) become notes that list everything they hold.
    private const int Login = 1, Card = 3;

    private const int LinkedField = 3;

    // Throws IOException with a message for the user. `json` starts with a brace.
    public static ImportedFile Read(ReadOnlySpan<byte> json, DateTime nowUtc)
    {
        var folders = new Dictionary<string, string>();
        var items = FindItems(json, folders);

        using var list = new ImportList("Bitwarden");
        // FindItems went through all of it, so what is wrong from here on is wrong with one item.
        var reader = new Utf8JsonReader(items);
        reader.Read();
        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
        {
            var start = (int)reader.TokenStartIndex;
            reader.Skip();
            var entry = ReadItem(items[start..(int)reader.BytesConsumed], folders, nowUtc, out var hadCode);
            list.Add(entry, hadCode);
        }
        return list.Finish();
    }

    // Checks the whole file and collects the names of folders and collections. Returns the list of items.
    private static ReadOnlySpan<byte> FindItems(ReadOnlySpan<byte> json, Dictionary<string, string> folders)
    {
        ReadOnlySpan<byte> items = [];
        var isBitwarden = false;
        try
        {
            var reader = new Utf8JsonReader(json);
            reader.Read();
            while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
            {
                var property = reader.GetString();
                reader.Read();
                switch (property)
                {
                    case "encrypted":
                        if (reader.TokenType == JsonTokenType.True) throw ImportProblem.Encrypted();
                        isBitwarden = true;
                        break;
                    case "folders" or "collections":
                        isBitwarden = true;
                        ReadFolders(ref reader, folders);
                        break;
                    case "items" when reader.TokenType == JsonTokenType.StartArray:
                        var start = (int)reader.TokenStartIndex;
                        reader.Skip();
                        items = json[start..(int)reader.BytesConsumed];
                        break;
                    default:
                        reader.Skip();
                        break;
                }
            }
            // Refuses anything behind the closing brace.
            reader.Read();
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException)
        {
            // Not passed on: the original message can repeat a part of the file.
            throw isBitwarden ? ImportProblem.Damaged() : ImportProblem.Unknown();
        }
        return isBitwarden && !items.IsEmpty ? items : throw ImportProblem.Unknown();
    }

    private static void ReadFolders(ref Utf8JsonReader reader, Dictionary<string, string> folders)
    {
        while (NextObject(ref reader))
        {
            string id = "", name = "";
            while (NextProperty(ref reader, out var property))
            {
                if (property == "id") id = ReadText(ref reader);
                else if (property == "name") name = ReadText(ref reader);
                else reader.Skip();
            }
            folders[id] = name;
            if (folders.Count > ImportLimits.MaxEntries) throw ImportProblem.TooMany();
        }
    }

    // Null when the item can't be used.
    private static Entry? ReadItem(ReadOnlySpan<byte> json, Dictionary<string, string> folders, DateTime nowUtc, out bool hadCode)
    {
        hadCode = false;
        try
        {
            if (json[0] != '{' || FindType(json) is not (> 0 and var type)) return null;

            using var draft = new ImportDraft(type switch { Login => EntryKind.Login, Card => EntryKind.Card, _ => EntryKind.Note }, nowUtc);
            DateTime? created = null, replaced = null;
            var reader = new Utf8JsonReader(json);
            reader.Read();
            while (NextProperty(ref reader, out var property))
            {
                switch (property)
                {
                    case "name": draft.Title = ReadText(ref reader); break;
                    case "notes": draft.Notes = ReadBytes(ref reader); break;
                    case "favorite": draft.Favourite = reader.TokenType == JsonTokenType.True; break;
                    case "folderId" or "collectionIds": ReadFolder(ref reader, folders, draft); break;
                    case "creationDate": draft.Created = created = ReadTime(reader); break;
                    case "revisionDate": draft.Changed = ReadTime(reader); break;
                    case "fields": ReadFields(ref reader, draft); break;
                    case "passwordHistory" when type == Login: replaced = ReadOldPasswords(ref reader, draft); break;
                    case "login" when type == Login: ReadLogin(ref reader, draft, out hadCode); break;
                    case "card" when type == Card: ReadCard(ref reader, draft); break;
                    default:
                        if (type > Card && reader.TokenType == JsonTokenType.StartObject) ReadDetails(ref reader, draft);
                        else reader.Skip();
                        break;
                }
            }
            // Bitwarden keeps the last password with the time it was replaced. Without one, the password is as old as the item.
            draft.PasswordChanged = replaced ?? created;
            return draft.Finish();
        }
        // The reader's word for text that isn't valid or a value of another kind, and ours for one that breaks a rule.
        catch (Exception ex) when (ex is InvalidOperationException or FormatException)
        {
            return null;
        }
    }

    // The type decides how the rest is read, and it could come last.
    private static int FindType(ReadOnlySpan<byte> json)
    {
        var type = 0;
        var reader = new Utf8JsonReader(json);
        reader.Read();
        while (NextProperty(ref reader, out var property))
        {
            if (property == "type") type = reader.TryGetInt32(out var number) ? number : 0;
            else reader.Skip();
        }
        return type;
    }

    private static void ReadLogin(ref Utf8JsonReader reader, ImportDraft draft, out bool hadCode)
    {
        hadCode = false;
        if (reader.TokenType == JsonTokenType.Null) return;
        Expect(reader, JsonTokenType.StartObject);
        while (NextProperty(ref reader, out var property))
        {
            switch (property)
            {
                case "username": draft.User = ReadText(ref reader); break;
                case "password": draft.Password = ReadBytes(ref reader); break;
                case "totp": hadCode = reader.TokenType == JsonTokenType.String && !reader.ValueTextEquals(""u8); break;
                case "uris":
                    foreach (var address in ReadEach(ref reader, "uri")) draft.AddWebsite(address);
                    break;
                // A passkey can't leave Bitwarden this way, so the notes at least say that there is one.
                case "fido2Credentials":
                    foreach (var website in ReadEach(ref reader, "rpId")) draft.AddDetail("Passkey not imported"u8, Encoding.UTF8.GetBytes(website));
                    break;
                default: reader.Skip(); break;
            }
        }
    }

    private static void ReadCard(ref Utf8JsonReader reader, ImportDraft draft)
    {
        if (reader.TokenType == JsonTokenType.Null) return;
        Expect(reader, JsonTokenType.StartObject);
        string month = "", year = "";
        while (NextProperty(ref reader, out var property))
        {
            switch (property)
            {
                case "cardholderName": draft.Holder = ReadText(ref reader); break;
                case "brand" when reader.TokenType != JsonTokenType.Null: draft.AddDetail("Brand"u8, ReadBytes(ref reader)); break;
                case "number": draft.CardNumber = ReadBytes(ref reader); break;
                case "code": draft.SecurityCode = ReadBytes(ref reader); break;
                case "expMonth": month = ReadText(ref reader); break;
                case "expYear": year = ReadText(ref reader); break;
                default: reader.Skip(); break;
            }
        }
        draft.SetExpiry(month, year);
    }

    private static void ReadFields(ref Utf8JsonReader reader, ImportDraft draft)
    {
        while (NextObject(ref reader))
        {
            byte[] name = [], value = [];
            var isLinked = false;
            try
            {
                while (NextProperty(ref reader, out var property))
                {
                    if (property == "name") name = ImportDraft.Replace(name, ReadBytes(ref reader));
                    else if (property == "value") value = ImportDraft.Replace(value, ReadBytes(ref reader));
                    else if (property == "type") isLinked = reader.GetInt32() == LinkedField;
                    else reader.Skip();
                }
                // A linked field only points at the user name or password.
                if (!isLinked) draft.AddDetail(name, value);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(name);
                CryptographicOperations.ZeroMemory(value);
            }
        }
    }

    // Returns when the newest of them was replaced.
    private static DateTime? ReadOldPasswords(ref Utf8JsonReader reader, ImportDraft draft)
    {
        DateTime? newest = null;
        while (NextObject(ref reader))
        {
            byte[] password = [];
            DateTime? replaced = null;
            try
            {
                while (NextProperty(ref reader, out var property))
                {
                    if (property == "password") password = ImportDraft.Replace(password, ReadBytes(ref reader));
                    else if (property == "lastUsedDate") replaced = ReadTime(reader);
                    else reader.Skip();
                }
            }
            catch
            {
                CryptographicOperations.ZeroMemory(password);
                throw;
            }
            if (password.Length == 0) continue;
            draft.AddOldPassword(password, replaced);
            if (newest is null || replaced > newest) newest = replaced;
        }
        return newest;
    }

    // One line for each property, such as "First name: Ada". Works for every kind of item, also for ones Bitwarden adds later.
    private static void ReadDetails(ref Utf8JsonReader reader, ImportDraft draft)
    {
        while (NextProperty(ref reader, out var property))
        {
            Expect(reader, JsonTokenType.String, JsonTokenType.Number, JsonTokenType.True, JsonTokenType.False, JsonTokenType.Null);
            var value = reader.TokenType is JsonTokenType.String or JsonTokenType.Null ? ReadBytes(ref reader) : reader.ValueSpan.ToArray();
            try
            {
                if (value.Length > 0) draft.AddDetail(Encoding.UTF8.GetBytes(LabelOf(property)), value);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(value);
            }
        }
    }

    // "firstName" becomes "First name" and "address1" becomes "Address 1".
    private static string LabelOf(string property)
    {
        if (property is "ssn" or "iban" or "pin") return property.ToUpperInvariant();
        var label = new StringBuilder();
        foreach (var c in property)
        {
            if (label.Length == 0) label.Append(char.ToUpperInvariant(c));
            else if (char.IsAsciiLetterUpper(c) || char.IsAsciiDigit(c)) label.Append(' ').Append(char.ToLowerInvariant(c));
            else label.Append(c);
        }
        return label.ToString();
    }

    // Exports have a list of collections or, in Bitwarden's own example, a single one. Items in several get all the names.
    private static void ReadFolder(ref Utf8JsonReader reader, Dictionary<string, string> folders, ImportDraft draft)
    {
        var names = new StringBuilder();
        if (reader.TokenType != JsonTokenType.StartArray) Add(ReadText(ref reader));
        else while (reader.Read() && reader.TokenType != JsonTokenType.EndArray) Add(ReadText(ref reader));
        if (names.Length > 0) draft.Folder = names.ToString();

        void Add(string id)
        {
            if (!folders.TryGetValue(id, out var name)) return;
            if (names.Length + name.Length > ImportLimits.MaxNameLength) throw new FormatException("The folder's name is too long.");
            names.Append(names.Length > 0 ? ", " : "").Append(name);
        }
    }

    // One text from each object of a list.
    private static List<string> ReadEach(ref Utf8JsonReader reader, string wanted)
    {
        var texts = new List<string>();
        while (NextObject(ref reader))
        {
            while (NextProperty(ref reader, out var property))
            {
                if (property == wanted) texts.Add(ReadText(ref reader));
                else reader.Skip();
            }
            if (texts.Count > ImportLimits.MaxWebsites) throw new FormatException("The list is too long.");
        }
        return texts;
    }

    // Goes from the start of a list, or from the end of an object in it, into the next object. False at the end, and when there is no list.
    private static bool NextObject(ref Utf8JsonReader reader)
    {
        if (reader.TokenType == JsonTokenType.Null) return false;
        Expect(reader, JsonTokenType.StartArray, JsonTokenType.EndObject);
        reader.Read();
        Expect(reader, JsonTokenType.StartObject, JsonTokenType.EndArray);
        return reader.TokenType == JsonTokenType.StartObject;
    }

    // Goes to the value of the next property. False at the end of the object.
    private static bool NextProperty(ref Utf8JsonReader reader, out string name)
    {
        name = "";
        if (!reader.Read() || reader.TokenType != JsonTokenType.PropertyName) return false;
        name = reader.GetString()!;
        reader.Read();
        return true;
    }

    private static string ReadText(ref Utf8JsonReader reader) => Encoding.UTF8.GetString(ReadBytes(ref reader));

    // Straight from the file into an array, so a secret never becomes a string. Empty for null. The caller wipes it.
    private static byte[] ReadBytes(ref Utf8JsonReader reader)
    {
        if (reader.TokenType == JsonTokenType.Null) return [];
        Expect(reader, JsonTokenType.String);
        var buffer = new byte[reader.ValueSpan.Length];
        try
        {
            var text = buffer.AsSpan(0, reader.CopyString(buffer));
            return text.Contains((byte)0) ? throw new FormatException("The text holds a zero byte.") : text.ToArray();
        }
        finally
        {
            CryptographicOperations.ZeroMemory(buffer);
        }
    }

    private static DateTime? ReadTime(Utf8JsonReader reader) =>
        reader.TokenType == JsonTokenType.String && reader.TryGetDateTimeOffset(out var time) ? time.UtcDateTime : null;

    private static void Expect(Utf8JsonReader reader, params ReadOnlySpan<JsonTokenType> types)
    {
        if (!types.Contains(reader.TokenType)) throw new FormatException("The value is of another kind.");
    }
}
