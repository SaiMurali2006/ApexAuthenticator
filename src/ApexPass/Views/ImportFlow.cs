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
            problem ??= ImportText.FindProblem(file!, name);
            if (problem is not null)
            {
                await TellAsync("Nothing to import", problem);
                return;
            }
            if (!await host.ConfirmAsync(ImportText.Question(file!), ImportText.Before(file!), "Import", false)
                || !await host.TrySaveAsync(vault => result = vault.AddRange(file!.Entries))) return;
        }
        finally
        {
            // The vault keeps its own copies.
            file?.Clear();
        }

        imported();
        await TellAsync("Import finished", ImportText.After(file!, result, name));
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
}
