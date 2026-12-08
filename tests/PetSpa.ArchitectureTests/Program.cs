using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Xml.Linq;

const string modulePrefix = "PetSpa.Modules.";
const string sharedKernel = "PetSpa.SharedKernel";
const string api = "PetSpa.Api";
const string booking = modulePrefix + "Booking";
const string customer = modulePrefix + "Customer";
const string operation = modulePrefix + "Operation";
const string resource = modulePrefix + "Resource";
const string billing = modulePrefix + "Billing";
const string auth = modulePrefix + "Auth";
const string bookingStatus = booking + ".Domain.Enums.BookingStatus";
const string bookingDetailStatus = booking + ".Domain.Enums.BookingDetailStatus";

if (args is not [var assemblyDirectory])
{
    Console.Error.WriteLine("Run from the repository root and pass the path to the PetSpa.Api build output.");
    return 2;
}

var policyCases = new (string From, string To, string? Type, bool Allowed)[]
{
    (booking, customer, customer + ".Contracts.ICustomerModule", true),
    (booking, customer, customer + ".Infrastructure.Persistence.CustomerDbContext", false),
    (booking, resource, resource + ".Infrastructure.Persistence.Repositories.ServiceRepository", false),
    (operation, booking, booking + ".Domain.Entities.Booking", false),
    (operation, customer, customer + ".Contracts.ICustomerModule", false),
    (operation, booking, bookingStatus, true),
    (operation, booking, bookingDetailStatus, true),
    (auth, operation, null, false),
    (customer, booking, null, false),
    (resource, billing, null, false),
    (billing, api, null, false),
    (billing, booking, booking + ".Contracts.IBookingModule", true),
    (billing, booking, bookingStatus, false),
    (billing, resource, resource + ".Contracts.IResourceModule", true),
    (billing, resource, resource + ".Infrastructure.Persistence.ResourceDbContext", false),
    (sharedKernel, auth, null, false)
};

var violations = new SortedSet<string>(StringComparer.Ordinal);
foreach (var (from, to, type, allowed) in policyCases)
{
    var actual = type is null ? CanReference(from, to) : CanUseType(from, to, type);
    if (actual != allowed)
        violations.Add($"Policy case {from} -> {type ?? to}: expected allowed={allowed}, got {actual}.");
}

var source = Path.Combine(Directory.GetCurrentDirectory(), "src");
var modules = Directory.EnumerateDirectories(Path.Combine(source, "PetSpa.Modules"))
    .SelectMany(directory => Directory.EnumerateFiles(directory, "PetSpa.Modules.*.csproj"))
    .ToArray();
var knownModules = new[] { auth, billing, booking, customer, operation, resource };
var discoveredModules = modules.Select(Path.GetFileNameWithoutExtension).ToHashSet(StringComparer.Ordinal);
foreach (var missing in knownModules.Where(module => !discoveredModules.Contains(module)))
    violations.Add($"{missing}: expected module project was not found for architecture checks.");
var sharedProject = Path.Combine(source, sharedKernel, sharedKernel + ".csproj");
LayerBoundaries.Check(modules, assemblyDirectory, violations);
EndpointAuthorization.Check(source, violations);
foreach (var project in modules.Append(sharedProject))
{
    var from = Path.GetFileNameWithoutExtension(project);
    var projectXml = XDocument.Load(project);
    foreach (var reference in projectXml.Descendants("ProjectReference"))
    {
        if ((string?)reference.Attribute("Include") is not { } include)
            continue;

        var to = Path.GetFileNameWithoutExtension(include.Replace('\\', '/'));
        if (!CanReference(from, to))
            violations.Add($"{from} -> {to}: ProjectReference is outside the allowed dependencies.");
    }

    // Metadata giữ tham chiếu kiểu dù mã nguồn dùng alias hoặc tên đầy đủ.
    using var file = File.OpenRead(Path.Combine(assemblyDirectory, from + ".dll"));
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
        if (to != api && to != sharedKernel && !to.StartsWith(modulePrefix, StringComparison.Ordinal))
            continue;

        var fullName = metadata.GetString(type.Namespace) + "." + metadata.GetString(type.Name);
        if (!CanUseType(from, to, fullName))
            violations.Add($"{from} -> {fullName}: type is outside the allowed module contract.");
    }
}

foreach (var violation in violations)
    Console.Error.WriteLine(violation);

if (violations.Count > 0)
    return 1;

foreach (var module in modules.Select(Path.GetFileNameWithoutExtension).Order())
    Console.WriteLine($"PASS Architecture {module}: module and layer boundaries.");
Console.WriteLine("PASS Architecture SharedKernel: module dependencies.");
Console.WriteLine("PASS Architecture Endpoints: every route uses a named authorization policy.");
return 0;

static bool CanReference(string from, string to) => (from, to) switch
{
    (sharedKernel, _) => false,
    (_, sharedKernel) => true,
    (booking, customer or resource) => true,
    (billing, booking or resource) => true,
    (operation, booking or billing or resource) => true,
    _ => false
};

static bool CanUseType(string from, string to, string type) => CanReference(from, to) &&
    (to == sharedKernel || type.StartsWith(to + ".Contracts.", StringComparison.Ordinal) ||
     (from == operation && to == booking && type is bookingStatus or bookingDetailStatus));
