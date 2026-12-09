using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Xml.Linq;
using static ArchitectureRules;

public sealed class ArchitectureTests
{
    private static readonly string[] ModuleProjects = Directory
        .EnumerateDirectories(Path.Combine(RepositoryPaths.Source, "PetSpa.Modules"))
        .SelectMany(directory => Directory.EnumerateFiles(directory, "PetSpa.Modules.*.csproj"))
        .Order()
        .ToArray();

    public static TheoryData<string, string, string?, bool> PolicyCases => new()
    {
        { Booking, Customer, Customer + ".Contracts.ICustomerModule", true },
        { Booking, Customer, Customer + ".Infrastructure.Persistence.CustomerDbContext", false },
        { Booking, Resource, Resource + ".Infrastructure.Persistence.Repositories.ServiceRepository", false },
        { Operation, Booking, Booking + ".Domain.Entities.Booking", false },
        { Operation, Customer, Customer + ".Contracts.ICustomerModule", false },
        { Operation, Booking, BookingStatus, true },
        { Operation, Booking, BookingDetailStatus, true },
        { Auth, Operation, null, false },
        { Customer, Booking, null, false },
        { Resource, Billing, null, false },
        { Billing, Api, null, false },
        { Billing, Booking, Booking + ".Contracts.IBookingModule", true },
        { Billing, Booking, BookingStatus, false },
        { Billing, Resource, Resource + ".Contracts.IResourceModule", true },
        { Billing, Resource, Resource + ".Infrastructure.Persistence.ResourceDbContext", false },
        { SharedKernel, Auth, null, false }
    };

    // Bản thân ma trận quyền phải đúng các ca đã chốt, để luật không bị nới lỏng vô tình.
    [Theory]
    [MemberData(nameof(PolicyCases))]
    public void Dependency_policy_matches_the_agreed_cases(string from, string to, string? type, bool allowed)
        => Assert.Equal(allowed, type is null ? CanReference(from, to) : CanUseType(from, to, type));

    [Fact]
    public void All_known_modules_are_discovered()
        => Assert.Equal(KnownModules.Order(), ModuleProjects.Select(Path.GetFileNameWithoutExtension).Order()!);

    [Fact]
    public void Project_references_stay_within_allowed_dependencies()
    {
        var violations = new SortedSet<string>(StringComparer.Ordinal);
        var sharedProject = Path.Combine(RepositoryPaths.Source, SharedKernel, SharedKernel + ".csproj");
        foreach (var project in ModuleProjects.Append(sharedProject))
        {
            var from = Path.GetFileNameWithoutExtension(project);
            foreach (var reference in XDocument.Load(project).Descendants("ProjectReference"))
            {
                if ((string?)reference.Attribute("Include") is not { } include)
                    continue;

                var to = Path.GetFileNameWithoutExtension(include.Replace('\\', '/'));
                if (!CanReference(from, to))
                    violations.Add($"{from} -> {to}: ProjectReference is outside the allowed dependencies.");
            }
        }

        Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
    }

    // Metadata giữ tham chiếu kiểu dù mã nguồn dùng alias hoặc tên đầy đủ.
    [Fact]
    public void Compiled_modules_use_only_contracts_of_other_modules()
    {
        var violations = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var from in ModuleProjects.Select(Path.GetFileNameWithoutExtension).Append(SharedKernel))
        {
            using var file = File.OpenRead(Path.Combine(RepositoryPaths.AssemblyDirectory, from + ".dll"));
            using var assembly = new PEReader(file);
            var metadata = assembly.GetMetadataReader();
            foreach (var handle in metadata.TypeReferences)
            {
                var type = metadata.GetTypeReference(handle);
                while (type.ResolutionScope.Kind == HandleKind.TypeReference)
                    type = metadata.GetTypeReference((TypeReferenceHandle)type.ResolutionScope);

                if (type.ResolutionScope.Kind != HandleKind.AssemblyReference)
                    continue;

                var to = metadata.GetString(metadata.GetAssemblyReference((AssemblyReferenceHandle)type.ResolutionScope).Name);
                if (to != Api && to != SharedKernel && !to.StartsWith(ModulePrefix, StringComparison.Ordinal))
                    continue;

                var fullName = metadata.GetString(type.Namespace) + "." + metadata.GetString(type.Name);
                if (!CanUseType(from!, to, fullName))
                    violations.Add($"{from} -> {fullName}: type is outside the allowed module contract.");
            }
        }

        Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
    }

    [Fact]
    public void Layers_inside_each_module_respect_their_boundaries()
    {
        var violations = new SortedSet<string>(StringComparer.Ordinal);
        LayerBoundaries.Check(ModuleProjects, RepositoryPaths.AssemblyDirectory, violations);

        Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
    }

    [Fact]
    public void Every_route_uses_a_named_authorization_policy()
    {
        var violations = new SortedSet<string>(StringComparer.Ordinal);
        EndpointAuthorization.Check(RepositoryPaths.Source, violations);

        Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
    }
}
