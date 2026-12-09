using PetSpa.Modules.Resource.Contracts;
using static System.Net.Http.HttpMethod;
using static System.Net.HttpStatusCode;
using static PetSpa.ServerTests.ApiAssert;

namespace PetSpa.ServerTests;

// Use case Catalog (Resource): danh mục, dịch vụ, tùy chọn, tìm kiếm và ngừng kinh doanh mà vẫn giữ lịch sử.
public sealed partial class ServerScenarioTests
{
    private const decimal OriginalPrice = 100_000.25m;

    [Fact(Timeout = StepTimeout), Step(30)]
    public Task Catalog_management_search_and_options() => StepAsync(TestContext.Current.CancellationToken, async () =>
    {
        var manager = S.Manager;
        await ExpectAsync(Post, "/api/categories", BadRequest, manager, new { name = " " });
        var categoryId = S.CategoryId = Id(await ExpectAsync(Post, "/api/categories", Created, manager, new { name = "Grooming" }));
        var publicCategories = await ExpectAsync(Get, "/api/categories", OK);
        Require(ContainsId(publicCategories, categoryId), "The public catalog includes the category saved by the manager.");
        await ExpectAsync(Post, "/api/categories", Forbidden, S.Customer, new { name = "Restricted category" });
        var serviceId = S.ServiceId = Id(await ExpectAsync(Post, "/api/services", Created, manager,
            new { categoryId, serviceName = "Bath", description = "Bath services" }));
        var firstOption = S.FirstOption = Id(await ExpectAsync(Post, "/api/service-options", Created, manager, Option(OriginalPrice, 30)));
        S.SecondOption = Id(await ExpectAsync(Post, "/api/service-options", Created, manager, Option(150_000, 60)));
        var catalogCategory = await ExpectAsync(Get, $"/api/categories/{categoryId}", OK);
        Require(Id(catalogCategory) == categoryId && catalogCategory.GetProperty("name").GetString() == "Grooming",
            "The public catalog returns the saved category payload.");
        var resourceContract = Integrations.GetRequiredService<IResourceModule>();
        var activeOptions = await resourceContract.GetActiveServiceOptionsAsync([firstOption, long.MaxValue], server.Token);
        Require(activeOptions.Single() is { UnitPrice: OriginalPrice, DurationMinutes: 30 } active && active.Id == firstOption,
            "The Resource contract reads the active price and duration and ignores unknown options.");
        await ExpectAsync(Put, $"/api/categories/{categoryId}", OK, manager, new { name = "Grooming", status = "INACTIVE" });
        Require((await resourceContract.GetActiveServiceOptionsAsync([firstOption], server.Token)).Count == 0 &&
            (await resourceContract.GetServiceOptionDescriptionsAsync([firstOption], server.Token)).Single().Id == firstOption,
            "An inactive parent hides its option for new bookings but keeps the description for old bookings.");
        await ExpectAsync(Put, $"/api/categories/{categoryId}", OK, manager, new { name = "Grooming", status = "ACTIVE" });
        Require(ContainsId(await ExpectAsync(Get, $"/api/services?categoryId={categoryId}&keyword=Bath", OK), serviceId) &&
            ContainsId(await ExpectAsync(Get, $"/api/services/{serviceId}/options?species=DOG&weight=4&activeOnly=true", OK), firstOption) &&
            (await ExpectAsync(Get, $"/api/services/{serviceId}/options?species=CAT&weight=4&activeOnly=true", OK)).GetArrayLength() == 0,
            "Resource search and option filtering return only the requested catalog/species.");
        var extraCategory = Id(await ExpectAsync(Post, "/api/categories", Created, manager, new { name = "Temporary catalog" }));
        var extraService = Id(await ExpectAsync(Post, "/api/services", Created, manager,
            new { categoryId = extraCategory, serviceName = "Temporary service" }));
        var extraOptionBody = new { serviceId = extraService, species = "CAT", minWeight = 1, maxWeight = 8,
            unitPrice = 60_000, durationMinutes = 20 };
        var extraOption = Id(await ExpectAsync(Post, "/api/service-options", Created, manager, extraOptionBody));
        await ExpectAsync(Put, $"/api/service-options/{extraOption}", OK, manager, extraOptionBody with { durationMinutes = 25 });
        await ExpectAsync(Delete, $"/api/service-options/{extraOption}", NoContent, manager);
        await ExpectAsync(Delete, $"/api/services/{extraService}", NoContent, manager);
        await ExpectAsync(Delete, $"/api/categories/{extraCategory}", NoContent, manager);
        Require((await ExpectAsync(Get, $"/api/categories/{extraCategory}", OK)).GetProperty("status").GetString() == "INACTIVE" &&
            (await ExpectAsync(Get, $"/api/services/{extraService}", OK)).GetProperty("status").GetString() == "INACTIVE" &&
            (await ExpectAsync(Get, $"/api/service-options/{extraOption}", OK)).GetProperty("status").GetString() == "INACTIVE",
            "Catalog removal preserves all three records as INACTIVE.");
        Console.WriteLine("PASS RES-01 and RES-02: catalog management, search, and option selection.");
        Console.WriteLine("PASS Integration Resource: active catalog and historical descriptions on PostgreSQL.");
        Console.WriteLine("PASS API Resource: public reads, write permission and validation.");
    });
}
