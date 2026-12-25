using System.Buffers;
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Unicode;

namespace ApexPass.Core;

// In the order in which the user reads about them.
public enum LeftOutKind
{
    // A whole entry.
    Unreadable,
    // A 2-step code. ApexPass doesn't keep those: they belong in ApexAuth.
    Code,
    Passkey,
    // Bitwarden asks for the master password again before it shows such an entry.
    Reprompt,
    // Something that this version doesn't know.
    Details
}

// Names has the title of each entry, or its place in the file when that can't be told.
public sealed record LeftOut(LeftOutKind Kind, IReadOnlyList<string> Names);

// What a file from another password manager holds. The caller adds the entries to the vault and then wipes them with Clear.
public sealed record ImportedFile(string Source, IReadOnlyList<Entry> Entries, IReadOnlyList<LeftOut> LeftOut)
{
    // Another export of the same app would bring more.
    public bool IsPartial { get; init; }

    public void Clear()
    {
        foreach (var entry in Entries) Wipe(entry);
    }

    internal static void Wipe(Entry entry)
    {
        foreach (var secret in new EntryItems().SecretsOf(entry)) CryptographicOperations.ZeroMemory(secret);
    }
}

public static class EntryImport
{
    // Reads exports of Chrome, Edge, Brave, Opera, Firefox and Bitwarden, told apart by their content.
    // Throws IOException with a message for the user when the file is something else. The caller wipes `file`, which holds every password.
    public static ImportedFile Read(byte[] file) => Read(file, DateTime.UtcNow);

    // For a look at the size before the whole file is in memory. Throws like Read.
    public static void CheckSize(long bytes)
    {
        if (bytes > ImportLimits.MaxFileSize) throw ImportProblem.TooBig();
    }

    internal static ImportedFile Read(byte[] file, DateTime nowUtc)
    {
        CheckSize(file.Length);

        byte[] converted = [];
        try
        {
            ReadOnlySpan<byte> text = file;
            if (text.StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF])) text = text[3..];
            else if (text.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xFE]) || text.StartsWith((ReadOnlySpan<byte>)[0xFE, 0xFF]))
                
            {
                converted = FromUtf16(text[2..], bigEndian: text[0] == 0xFE, out var length);
                text = converted.AsSpan(0, length);
            }

            text = text.TrimStart(" \t\r\n"u8);
            if (text.IsEmpty) throw ImportProblem.Empty();
            return text[0] == '{' ? BitwardenJson.Read(text, nowUtc) : CsvImport.Read(text, nowUtc);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(converted);
        }
    }

    private static byte[] FromUtf16(ReadOnlySpan<byte> file, bool bigEndian, out int length)
    {
        if (int.IsOddInteger(file.Length)) throw ImportProblem.Damaged();

        var text = new char[file.Length / 2];
        var buffer = new byte[text.Length * 3];
        try
        {
            for (var i = 0; i < text.Length; i++)
                text[i] = (char)(bigEndian ? BinaryPrimitives.ReadUInt16BigEndian(file[(2 * i)..]) : BinaryPrimitives.ReadUInt16LittleEndian(file[(2 * i)..]));

            length = 0;
            var read = 0;
            while (true)
            {
                var status = Utf8.FromUtf16(text.AsSpan(read), buffer.AsSpan(length), out var charsRead, out var bytesWritten, replaceInvalidSequences: false);
                length += bytesWritten;
                if (status == OperationStatus.Done) return buffer;
                // Half a character. It becomes a byte that is never valid, so its entry counts as unreadable instead of getting another password.
                read += charsRead + 1;
                buffer[length++] = 0xFF;
            }
        }
        finally
        {
            Array.Clear(text);
        }
    }
}
