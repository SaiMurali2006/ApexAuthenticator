using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace Apex.Modules.Tests;

// What a compiled assembly refers to, read from the file without running it.
internal sealed class Compiled
{
    public string Name { get; }
    public string TargetFramework { get; }
    // Assemblies outside .NET itself.
    public IReadOnlySet<string> References { get; }
    // "Namespace.Type" and "Namespace.Type.Member" of everything outside the assembly that its code mentions.
    public IReadOnlySet<string> Uses { get; }
    // "library.dll!Function"
    public IReadOnlySet<string> NativeCalls { get; }

    private Compiled(PEReader file)
    {
        var reader = file.GetMetadataReader();
        Name = reader.GetString(reader.GetAssemblyDefinition().Name);
        References = reader.AssemblyReferences.Select(handle => reader.GetString(reader.GetAssemblyReference(handle).Name)).Where(name => !IsRuntime(name)).ToHashSet();

        var types = reader.TypeReferences.ToDictionary(handle => (EntityHandle)handle, handle => NameOf(reader, handle));
        var uses = new HashSet<string>(types.Values);
        foreach (var handle in reader.MemberReferences)
        {
            var member = reader.GetMemberReference(handle);
            var parent = member.Parent;
            if (parent.Kind == HandleKind.TypeSpecification) parent = Generic(reader, (TypeSpecificationHandle)parent);
            if (types.TryGetValue(parent, out var type)) uses.Add($"{type}.{reader.GetString(member.Name)}");
        }
        Uses = uses;

        NativeCalls = reader.MethodDefinitions
            .Select(reader.GetMethodDefinition)
            .Where(method => method.Attributes.HasFlag(MethodAttributes.PinvokeImpl))
            .Select(method => method.GetImport())
            .Select(import => $"{reader.GetString(reader.GetModuleReference(import.Module).Name).ToLowerInvariant()}!{reader.GetString(import.Name)}")
            .ToHashSet();

        TargetFramework = reader.GetAssemblyDefinition().GetCustomAttributes()
            .Select(reader.GetCustomAttribute)
            .Where(attribute => attribute.Constructor.Kind == HandleKind.MemberReference
                && types.TryGetValue(reader.GetMemberReference((MemberReferenceHandle)attribute.Constructor).Parent, out var type)
                && type == "System.Runtime.Versioning.TargetFrameworkAttribute")
            .Select(attribute =>
            {
                var blob = reader.GetBlobReader(attribute.Value);
                blob.ReadUInt16();
                return blob.ReadSerializedString() ?? "";
            })
            .FirstOrDefault("");
    }

    // Null for a file that holds native code only.
    public static Compiled? Read(string path)
    {
        using var file = new PEReader(File.OpenRead(path));
        return file.HasMetadata && file.GetMetadataReader().IsAssembly ? new Compiled(file) : null;
    }

    private static bool IsRuntime(string name) => name is "mscorlib" or "netstandard" or "System" or "Microsoft.CSharp" || name.StartsWith("System.", StringComparison.Ordinal) || name.StartsWith("Microsoft.Win32.", StringComparison.Ordinal);

    private static string NameOf(MetadataReader reader, TypeReferenceHandle handle)
    {
        var type = reader.GetTypeReference(handle);
        var name = reader.GetString(type.Name);
        return type.ResolutionScope.Kind == HandleKind.TypeReference
            ? $"{NameOf(reader, (TypeReferenceHandle)type.ResolutionScope)}+{name}"
            : $"{reader.GetString(type.Namespace)}.{name}";
    }

    // List<string>.Add belongs to List<>.
    private static EntityHandle Generic(MetadataReader reader, TypeSpecificationHandle handle)
    {
        var blob = reader.GetBlobReader(reader.GetTypeSpecification(handle).Signature);
        if (blob.ReadSignatureTypeCode() != SignatureTypeCode.GenericTypeInstance) return default;
        blob.ReadByte();
        return blob.ReadTypeHandle();
    }
}
