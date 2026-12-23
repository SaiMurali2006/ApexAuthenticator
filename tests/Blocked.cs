using System.Runtime.Versioning;

namespace Apex.Tests;

internal static class Blocked
{
    // Keeps a file readable but makes replacing it fail, as an antivirus scan or a sync client can.
    public static IDisposable Replace(string path) => OperatingSystem.IsWindows()
        ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read)
        : new ReadOnlyFolder(Path.GetDirectoryName(path)!);

    // A Mac replaces a file even while it's open, so there the folder refuses changes.
    [UnsupportedOSPlatform("windows")]
    private sealed class ReadOnlyFolder : IDisposable
    {
        private readonly string _folder;
        private readonly UnixFileMode _before;

        public ReadOnlyFolder(string folder)
        {
            (_folder, _before) = (folder, File.GetUnixFileMode(folder));
            File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        }

        public void Dispose() => File.SetUnixFileMode(_folder, _before);
    }
}
