using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

internal static class LayerBoundaries
{
    // Ghi rõ các phụ thuộc cũ để ca kiểm thử phát hiện những phụ thuộc mới.
    private static readonly HashSet<(string File, string Target)> ExistingDependencies =
    [
        ("Auth/Application/Services/AccountService.cs", "Infrastructure.Persistence"),
        ("Auth/Application/Services/AccountService.cs", "Infrastructure.Tokens"),
        ("Auth/Application/Services/LoginService.cs", "Infrastructure.Persistence"),
        ("Auth/Application/Services/LoginService.cs", "Infrastructure.Tokens"),
        ("Customer/Application/Services/CustomerService.cs", "Infrastructure.Persistence"),
        ("Customer/Application/Services/CustomerService.cs", "Infrastructure.Persistence.Configurations"),
        ("Customer/Application/Services/PetService.cs", "Infrastructure.Persistence"),
        ("Customer/Application/Validators/CreatePetRequestValidator.cs", "Infrastructure.Persistence.Configurations"),
        ("Customer/Application/Validators/UpdatePetRequestValidator.cs", "Infrastructure.Persistence.Configurations"),
        ("Customer/Contracts/Dtos/CustomerDto.cs", "Endpoints.Responses"),
        ("Operation/Application/Services/StaffService.cs", "Infrastructure.Persistence")
    ];

    internal static void Check(string[] projects, string assemblyDirectory, ISet<string> violations)
    {
        var runtimeAssemblies = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator);
        var references = Directory.EnumerateFiles(assemblyDirectory, "*.dll")
            .Concat(runtimeAssemblies)
            .DistinctBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)
            .Select(path => MetadataReference.CreateFromFile(path))
            .ToArray();

        foreach (var project in projects)
        {
            var moduleDirectory = Path.GetDirectoryName(project)!;
            var module = Path.GetFileNameWithoutExtension(project);
            var files = Directory.EnumerateDirectories(moduleDirectory)
                .Where(path => Path.GetFileName(path) is "Domain" or "Application" or "Contracts" or "Endpoints" or "Infrastructure")
                .SelectMany(path => Directory.EnumerateFiles(path, "*.cs", SearchOption.AllDirectories))
                .ToArray();
            if (files.Length == 0)
            {
                violations.Add($"{module}: no layer source files found for architecture checks.");
                continue;
            }
            var trees = files.Select(path => CSharpSyntaxTree.ParseText(File.ReadAllText(path), path: path)).ToArray();
            var configuration = new DirectoryInfo(Path.GetFullPath(assemblyDirectory)).Parent!.Name;
            var targetFramework = Path.GetFileName(Path.TrimEndingDirectorySeparator(assemblyDirectory));
            var globalUsings = Path.Combine(moduleDirectory, "obj", configuration, targetFramework, module + ".GlobalUsings.g.cs");
            var compilation = CSharpCompilation.Create(module, trees,
                references.Where(reference => Path.GetFileNameWithoutExtension(reference.FilePath) != module));
            if (File.Exists(globalUsings))
                compilation = compilation.AddSyntaxTrees(CSharpSyntaxTree.ParseText(File.ReadAllText(globalUsings)));

            foreach (var tree in trees)
            {
                var relative = Path.GetRelativePath(moduleDirectory, tree.FilePath).Replace('\\', '/');
                var layer = relative.Split('/')[0];

                var file = Path.GetFileName(moduleDirectory) + "/" + relative;
                var model = compilation.GetSemanticModel(tree);
                foreach (var node in tree.GetRoot().DescendantNodes())
                {
                    var target = node switch
                    {
                        UsingDirectiveSyntax { Name: { } name } => NamespaceOf(model.GetSymbolInfo(name).Symbol),
                        SimpleNameSyntax name when model.GetSymbolInfo(name).Symbol is { } symbol and not INamespaceSymbol
                            => NamespaceOf(symbol),
                        _ => null
                    };
                    if (target is not null && !Allowed(layer, module, file, target))
                    {
                        var line = node.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                        violations.Add($"{file}:{line} -> {target}: dependency crosses a layer boundary.");
                    }
                }
            }
        }
    }

    private static string? NamespaceOf(ISymbol? symbol) => symbol switch
    {
        INamespaceSymbol ns => ns.ToDisplayString(),
        IAliasSymbol alias => NamespaceOf(alias.Target),
        _ => symbol?.ContainingNamespace?.ToDisplayString()
    };

    private static bool Allowed(string layer, string module, string file, string target)
    {
        if (!target.StartsWith(module + ".", StringComparison.Ordinal))
            return layer != "Domain" || !(Under(target, "PetSpa.Modules") || Under(target, "PetSpa.Api") ||
                Under(target, "Microsoft.AspNetCore") || Under(target, "Microsoft.EntityFrameworkCore") || Under(target, "Npgsql"));

        var local = target[(module.Length + 1)..];
        if (ExistingDependencies.Contains((file, local)))
            return true;

        return layer switch
        {
            "Domain" => Under(local, "Domain"),
            "Contracts" => Under(local, "Contracts") || Under(local, "Domain"),
            "Application" => !Under(local, "Infrastructure") && UsesEndpointDtosOnly(local),
            "Endpoints" => !Under(local, "Infrastructure"),
            "Infrastructure" => UsesEndpointDtosOnly(local),
            _ => true
        };
    }

    private static bool UsesEndpointDtosOnly(string target) =>
        !Under(target, "Endpoints") || Under(target, "Endpoints.Requests") || Under(target, "Endpoints.Responses");

    private static bool Under(string name, string root) => name == root || name.StartsWith(root + ".", StringComparison.Ordinal);
}
