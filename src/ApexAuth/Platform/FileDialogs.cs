using Microsoft.UI;
using Microsoft.Windows.Storage.Pickers;

namespace ApexAuth.Platform;

public static class FileDialogs
{
    // Extensions with or without the dot; none means any file. Null when cancelled.
    public static async Task<string?> OpenAsync(nint owner, params string[] extensions)
    {
        var picker = new FileOpenPicker(Win32Interop.GetWindowIdFromWindow(owner));
        foreach (var extension in extensions) picker.FileTypeFilter.Add(WithDot(extension));
        if (extensions.Length == 0) picker.FileTypeFilter.Add("*");
        return (await picker.PickSingleFileAsync())?.Path;
    }

    // The chosen path; writing the file is up to the caller. Null when cancelled.
    public static async Task<string?> SaveAsync(nint owner, string suggestedName, string typeName, string extension)
    {
        var picker = new FileSavePicker(Win32Interop.GetWindowIdFromWindow(owner))
        {
            SuggestedFileName = suggestedName,
            DefaultFileExtension = WithDot(extension),
        };
        picker.FileTypeChoices.Add(typeName, [WithDot(extension)]);
        return (await picker.PickSaveFileAsync())?.Path;
    }

    private static string WithDot(string extension) => "." + extension.TrimStart('*', '.');
}
