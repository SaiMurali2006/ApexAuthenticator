using System.Security.Cryptography;
using Apex.App;
using Apex.Platform;
using Apex.Vault;
using ApexPass.Core;

namespace ApexPass.Views;

// Reads a file from another password manager, says what is in it, and adds it once the user agrees.
internal sealed class ImportFlow(AppHost host, Action imported)
{
    public async Task RunAsync()
    {
        var path = await FileDialogs.OpenAsync(host.Hwnd, ".csv", ".json");
        // The app may have locked while the file picker was open or the file was being read.
        if (path is null || host.Vault.State != VaultState.Unlocked) return;

        var name = Path.GetFileName(path);
        var (file, problem) = await Task.Run(() => TryRead(path));
        var result = default(ImportResult);
        try
        {
            if (host.Vault.State != VaultState.Unlocked) return;
            if (file is null or { Entries.Count: 0 })
            {
                await TellAsync("Nothing to import", problem ?? (file!.Unreadable == 0
                    ? $"There are no passwords in {name}."
                    : $"Nothing in {name} can be read. Export your passwords again and choose the new file."));
                return;
            }
            if (!await ConfirmAsync(file) || !await host.TrySaveAsync(vault => result = vault.AddRange(file.Entries))) return;
        }
        finally
        {
            // The vault keeps its own copies.
            file?.Clear();
        }

        imported();
        await TellAsync("Import finished",
            $"{UserText.Describe(result, host.App.Item)}\n\nThe file {name} still holds all its passwords without protection. Delete it, and empty the recycle bin.");
    }

    // Not a toast: these messages are too long for one.
    private Task TellAsync(string title, string message) => host.ConfirmAsync(title, message, "Done", false, cancelText: "");

    private static (ImportedFile? File, string? Problem) TryRead(string path)
    {
        try { return (Read(path), null); }
        catch (Exception ex) { return (null, UserText.Describe(ex)); }
    }

    private static ImportedFile Read(string path)
    {
        EntryImport.CheckSize(new FileInfo(path).Length);
        var bytes = File.ReadAllBytes(path);
        try { return EntryImport.Read(bytes); }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }

    private Task<bool> ConfirmAsync(ImportedFile file)
    {
        var count = file.Entries.Count;
        var message = $"The file is from {file.Source}.";
        if (file.Unreadable > 0)
            message += file.Unreadable == 1 ? "\n\n1 more can't be read. It will be left out." : $"\n\n{file.Unreadable} more can't be read. They will be left out.";
        if (file.CodesLeftOut > 0)
            message += file.CodesLeftOut == 1
                ? "\n\n1 item also has a 2-step code, which stays out. Keep it in ApexAuth, apart from the password."
                : $"\n\n{file.CodesLeftOut} items also have 2-step codes, which stay out. Keep them in ApexAuth, apart from the passwords.";
        return host.ConfirmAsync(count == 1 ? "Import 1 item?" : $"Import {count} items?", message, "Import", false);
    }
}
