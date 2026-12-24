using System.Reflection;

namespace Apex.Modules.Tests;

// A module's folder, its compiled code and what its README says about it.
internal sealed class Module
{
    private static readonly Dictionary<string, string> Folders = typeof(Module).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().ToDictionary(note => note.Key, note => note.Value!);

    public static string Repository => Folders["Repository"];
    public static readonly string[] Apps = ["ApexAuth", "ApexPass", "ApexSample"];

    public static string AppFolder(string app) => Folders[app];

    public static IReadOnlyList<Module> All { get; } =
        [.. new[] { "src", "samples" }.SelectMany(group => Directory.GetDirectories(Path.Combine(Repository, group))).Select(folder => new Module(folder)).OrderBy(module => module.Name, StringComparer.Ordinal)];

    private Module(string folder)
    {
        Folder = folder;
        Name = Path.GetFileName(folder);
        var file = Apps.Select(app => Path.Combine(Folders[app], Name + ".dll")).FirstOrDefault(File.Exists)
            ?? throw new FileNotFoundException($"{Name} isn't part of any app, so the checks can't see it.");
        Code = Compiled.Read(file)!;
    }

    public string Folder { get; }
    public string Name { get; }
    public Compiled Code { get; }

    // Apps may use everything; the names of shared modules start with "Apex.".
    public bool IsShared => Name.StartsWith("Apex.", StringComparison.Ordinal);
    public bool RunsAnywhere => !Name.EndsWith(".Windows", StringComparison.Ordinal) && !Apps.Contains(Name);

    public IEnumerable<string> SourceFiles(string pattern) =>
        Directory.EnumerateFiles(Folder, pattern, SearchOption.AllDirectories)
            .Where(path => !Path.GetRelativePath(Folder, path).Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"));

    // First column of the table under a heading in the README. Empty when the text under the heading is "Nothing."
    public IReadOnlySet<string> Listed(string heading)
    {
        var lines = File.ReadAllLines(Path.Combine(Folder, "README.md")).SkipWhile(line => line.Trim() != "## " + heading).Skip(1).TakeWhile(line => !line.StartsWith("## ", StringComparison.Ordinal)).ToList();
        if (lines.Any(line => line.Trim() == "Nothing.")) return new HashSet<string>();
        var rows = lines.Where(line => line.StartsWith('|')).Skip(2).Select(line => line.Split('|')[1].Trim().Trim('`')).ToHashSet();
        return rows.Count > 0 ? rows : throw new FormatException($"The README of {Name} needs a table or \"Nothing.\" under \"{heading}\".");
    }

    public override string ToString() => Name;
}
