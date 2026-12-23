namespace ApexAuth.Core.Vault;

internal static class AtomicFile
{
    public const string TempSuffix = ".apexauth-tmp";

    // Whatever fails, the target holds either its old content or all of the new content.
    // A rename rather than File.Replace: without a backup file, ReplaceFile can fail after the original is already gone.
    public static void Write(string path, ReadOnlySpan<byte> content, bool overwrite)
    {
        var temp = path + TempSuffix;
        try
        {
            using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(content);
                stream.Flush(flushToDisk: true);
            }

            File.Move(temp, path, overwrite);
        }
        catch
        {
            TryDelete(temp);
            throw;
        }
    }

    public static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}
