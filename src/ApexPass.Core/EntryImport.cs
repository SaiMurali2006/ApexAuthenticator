using System.Buffers;
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Unicode;

namespace ApexPass.Core;

// What a file from another password manager holds. The caller adds the entries to the vault and then wipes them with Clear.
// CodesLeftOut counts entries that also had a 2-step code. ApexPass doesn't keep those: they belong in ApexAuth.
public sealed record ImportedFile(string Source, IReadOnlyList<Entry> Entries, int Unreadable, int CodesLeftOut)
{
    public void Clear()
    {
        foreach (var entry in Entries) Wipe(entry);
    }

    internal static void Wipe(Entry entry)
    {
        CryptographicOperations.ZeroMemory(entry.Notes);
        CryptographicOperations.ZeroMemory(entry.Password);
        CryptographicOperations.ZeroMemory(entry.CardNumber);
        CryptographicOperations.ZeroMemory(entry.SecurityCode);
        foreach (var old in entry.OldPasswords) CryptographicOperations.ZeroMemory(old.Password);
    }
}

public static class EntryImport
{
    // Reads exports of Chrome, Edge, Brave, Opera, Firefox and Bitwarden, told apart by their content.
    // Throws IOException with a message for the user when the file is something else. The caller wipes `file`, which holds every password.
    public static ImportedFile Read(byte[] file) => Read(file, DateTime.UtcNow);

    internal static ImportedFile Read(byte[] file, DateTime nowUtc)
    {
        if (file.Length > ImportLimits.MaxFileSize) throw ImportProblem.TooBig();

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
