using System.Diagnostics;
using System.Net.Http;
using System.Runtime.Versioning;

namespace Apex.Modules.Tests;

// Each test looks at every module, so the message names the module that breaks the rule.
public sealed class ModuleTests
{
    private static readonly string[] WindowsLibraries =
        ["comctl32.dll", "dwmapi.dll", "gdi32.dll", "kernel32.dll", "shcore.dll", "shell32.dll", "user32.dll", "uxtheme.dll", "wtsapi32.dll"];

    // The Windows App SDK compiles this into every app, to load WinUI. It also sets two environment variables for its own process.
    private const string SdkStart = "microsoft.windowsappruntime.dll!WindowsAppRuntime_EnsureIsLoaded";
    private static readonly string[] SdkWithoutCompanyName = ["Microsoft.InteractiveExperiences.Projection", "Microsoft.Web.WebView2.Core.Projection", "Microsoft.WinUI"];

    public static TheoryData<string> Names => [.. Module.All.Select(module => module.Name)];

    public static TheoryData<string> SharedNames => [.. Module.All.Where(module => module.RunsAnywhere).Select(module => module.Name)];

    private static Module Get(string name) => Module.All.Single(module => module.Name == name);

    [Theory]
    [MemberData(nameof(Names))]
    public void Can_reach_no_network_registry_or_other_program(string name) =>
        Assert.Empty(Powers.Of(Get(name).Code).Intersect(Powers.Forbidden));

    [Theory]
    [MemberData(nameof(Names))]
    public void Touches_exactly_what_its_readme_says(string name) =>
        Assert.Equal(Get(name).Listed("What it may touch").Order(), Powers.Of(Get(name).Code).Order());

    [Theory]
    [MemberData(nameof(Names))]
    public void Builds_on_exactly_what_its_readme_says(string name) =>
        Assert.Equal(Get(name).Listed("What it builds on").Order(), Get(name).Code.References.Select(PackageOf).Distinct().Order());

    [Theory]
    [MemberData(nameof(Names))]
    public void Stays_on_its_side_of_the_borders(string name)
    {
        var module = Get(name);
        var builds = module.Code.References.Select(PackageOf).ToHashSet();
        if (module.IsShared) Assert.DoesNotContain(builds, other => Module.Apps.Any(app => other.StartsWith(app, StringComparison.Ordinal)));
        if (module.RunsAnywhere)
        {
            Assert.DoesNotContain(builds, other => other == "WinUI" || other.EndsWith(".Windows", StringComparison.Ordinal));
            Assert.Empty(module.Code.NativeCalls);
        }

        var project = File.ReadAllText(Path.Combine(module.Folder, module.Name + ".csproj"));
        Assert.Equal(name == "Apex.Platform.Windows", project.Contains("AllowUnsafeBlocks", StringComparison.Ordinal));
        if (name == "Apex.Platform.Windows") Assert.All(module.Code.NativeCalls, call => Assert.Contains(call.Split('!')[0], WindowsLibraries));
        else Assert.Equal(module.IsShared || module.RunsAnywhere ? [] : [SdkStart], module.Code.NativeCalls);
    }

    // The same compiled file runs on Windows and on a Mac, so nothing in it may be made for one of them.
    [Theory]
    [MemberData(nameof(SharedNames))]
    public void Shared_code_is_not_made_for_one_system(string name)
    {
        Assert.Equal(".NETCoreApp,Version=v10.0", Get(name).Code.TargetFramework);
        Assert.DoesNotContain(Get(name).Code.Uses, use => use.StartsWith("Windows.", StringComparison.Ordinal) || use.StartsWith("Microsoft.UI.", StringComparison.Ordinal) || use.StartsWith("Microsoft.Win32.", StringComparison.Ordinal));
        // The user reads these words on every system.
        Assert.All(Get(name).SourceFiles("*.cs"), path => Assert.All(File.ReadLines(path).Where(line => !line.TrimStart().StartsWith("//", StringComparison.Ordinal)),
            line => Assert.DoesNotContain("Windows", line, StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("win-x64", "libsodium.dll")]
    [InlineData("osx-arm64", "libsodium.dylib")]
    [InlineData("osx-x64", "libsodium.dylib")]
    public void The_encryption_library_is_there_for_every_system(string system, string file) =>
        Assert.True(File.Exists(Path.Combine(AppContext.BaseDirectory, "runtimes", system, "native", file)));

    // Addresses in XAML end up in resources, where the scan of the compiled code can't see them.
    [Theory]
    [MemberData(nameof(Names))]
    public void Has_no_web_address_in_its_screens(string name) =>
        Assert.All(Get(name).SourceFiles("*.xaml"), path => Assert.All(File.ReadLines(path), line =>
        {
            Assert.DoesNotContain("NavigateUri", line);
            Assert.DoesNotContain("WebView", line);
            Assert.True(line.Split("://").Length - 1 == line.Split("xmlns").Skip(1).Count(part => part.Contains("://")) + line.Split("ms-appx://").Length - 1, line);
        }));

    [Theory]
    [InlineData("ApexAuth")]
    [InlineData("ApexPass")]
    public void Nothing_unknown_ships_with_the_app(string app)
    {
        var known = Module.All.Select(module => module.Name).Concat(["NSec.Cryptography", "libsodium", "zxing"]).Concat(SdkWithoutCompanyName).ToHashSet();
        var others = Directory.GetFiles(Module.AppFolder(app), "*.dll").Where(path => !known.Contains(Path.GetFileNameWithoutExtension(path))).ToList();
        // The rest is WinUI. A package that slips in names another company here.
        Assert.All(others, path => Assert.Equal("Microsoft Corporation", FileVersionInfo.GetVersionInfo(path).CompanyName));
    }

    [Theory]
    [InlineData("NSec.Cryptography")]
    [InlineData("zxing")]
    public void Packages_reach_no_network_either(string file)
    {
        var powers = Powers.Of(Compiled.Read(Path.Combine(Module.AppFolder("ApexAuth"), file + ".dll"))!);
        Assert.DoesNotContain("Network", powers);
        Assert.DoesNotContain("Web pages and other apps", powers);
        Assert.DoesNotContain("Files", powers);
    }

    // A check that never finds anything proves nothing, so it has to find what is planted here.
    [Fact]
    public void The_scan_finds_what_it_looks_for()
    {
        var powers = Powers.Of(Compiled.Read(typeof(ModuleTests).Assembly.Location)!);
        Assert.Superset(new HashSet<string> { "Network", "Web pages and other apps", "Registry", "Loading code", "Files", "Environment variables", "Other running programs", "Cryptography" }, powers.ToHashSet());
    }

    // Never runs.
    [SupportedOSPlatform("windows")]
    private static void Planted()
    {
        using var client = new HttpClient();
        using var process = Process.Start("never");
        using var key = Microsoft.Win32.Registry.CurrentUser;
        using var mutex = new Mutex();
        _ = Activator.CreateInstance(Type.GetType("never")!);
        _ = Environment.GetEnvironmentVariable("never") + File.ReadAllText("never");
        _ = System.Security.Cryptography.SHA256.HashData([]);
    }

    private static string PackageOf(string assembly) => assembly switch
    {
        "zxing" => "ZXing.Net",
        "WinRT.Runtime" or "Microsoft.WinUI" or "Microsoft.Windows.SDK.NET" => "WinUI",
        _ when assembly.StartsWith("Microsoft.", StringComparison.Ordinal) && assembly.EndsWith(".Projection", StringComparison.Ordinal) => "WinUI",
        _ => assembly
    };
}
