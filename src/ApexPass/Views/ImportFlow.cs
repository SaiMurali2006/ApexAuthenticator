using System.Security.Cryptography;
using Apex.App;
using Apex.Design;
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
        // The app may have locked while the file picker was open.
        if (path is null || host.Vault.State != VaultState.Unlocked) return;

        var file = await Task.Run(() => Read(path));
        var result = default(ImportResult);
        try
        {
            if (file.Entries.Count == 0)
            {
                host.Toast($"{Path.GetFileName(path)} holds nothing that {host.App.Name} can read. Export it again, then try once more.", ToastKind.Error);
                return;
            }
            if (!await ConfirmAsync(file) || !await host.TrySaveAsync(vault => result = vault.AddRange(file.Entries))) return;
        }
        finally
        {
            // The vault keeps its own copies.
            file.Clear();
        }

        imported();
        await host.ConfirmAsync("Import finished",
            $"{UserText.Describe(result, host.App.Item)}\n\nThe file {Path.GetFileName(path)} still holds all its passwords without protection. Delete it, and empty the recycle bin.",
            "Done", false, cancelText: "");
    }

    private static ImportedFile Read(string path)
    {
        var bytes = File.ReadAllBytes(path);
        try { return EntryImport.Read(bytes); }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }

    private Task<bool> ConfirmAsync(ImportedFile file)
    {
        var count = file.Entries.Count;
        var message = $"The file is from {file.Source}.";
        if (file.Unreadable > 0)
            message += file.Unreadable == 1 ? "\n\n1 row can't be read. It will be left out." : $"\n\n{file.Unreadable} rows can't be read. They will be left out.";
        if (file.CodesLeftOut > 0)
            message += file.CodesLeftOut == 1
                ? "\n\n1 item also has a 2-step code, which stays out. Keep it in ApexAuth, apart from the password."
                : $"\n\n{file.CodesLeftOut} items also have 2-step codes, which stay out. Keep them in ApexAuth, apart from the passwords.";
        return host.ConfirmAsync(count == 1 ? "Import 1 item?" : $"Import {count} items?", message, "Import", false);
    }
}
