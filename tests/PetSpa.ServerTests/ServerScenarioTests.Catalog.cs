using System.Text.Json;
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
        var categoryServices = $"/api/categories/{categoryId}/services";
        await ExpectAsync(Post, categoryServices, BadRequest, manager, new { categoryId, serviceName = "Body id is not accepted" });
        await ExpectAsync(Post, $"/api/categories/{long.MaxValue}/services", NotFound, manager, new { serviceName = "Orphan" });
        var serviceId = S.ServiceId = Id(await ExpectAsync(Post, categoryServices, Created, manager,
            new { serviceName = "Bath", description = "Bath services" }));
        Require(ContainsId(await ExpectAsync(Get, categoryServices, OK), serviceId), "The category lists the service created under it.");
        var firstOption = S.FirstOption = Id(await ExpectAsync(Post, OptionsPath, Created, manager, Option(OriginalPrice, 30)));
        S.SecondOption = Id(await ExpectAsync(Post, OptionsPath, Created, manager, Option(150_000, 60)));
        Require(Id(await ExpectAsync(Get, $"{OptionsPath}/{firstOption}", OK)) == firstOption, "The option is readable under its service.");
        var catalogCategory = await ExpectAsync(Get, $"/api/categories/{categoryId}", OK);
        Require(Id(catalogCategory) == categoryId && catalogCategory.GetProperty("name").GetString() == "Grooming",
            "The public catalog returns the saved category payload.");
        var resourceContract = Integrations.GetRequiredService<IResourceModule>();
        var activeOptions = await resourceContract.GetActiveServiceOptionsAsync([firstOption, long.MaxValue], server.Token);
        Require(activeOptions.Single() is { UnitPrice: OriginalPrice, DurationMinutes: 30 } active && active.Id == firstOption,
            "The Resource contract reads the active price and duration and ignores unknown options.");
        await ExpectAsync(Patch, $"/api/categories/{categoryId}", BadRequest, manager, new { });
        await ExpectAsync(Patch, $"/api/categories/{categoryId}", OK, manager, new { status = "INACTIVE" });
        Require((await resourceContract.GetActiveServiceOptionsAsync([firstOption], server.Token)).Count == 0 &&
            (await resourceContract.GetServiceOptionDescriptionsAsync([firstOption], server.Token)).Single().Id == firstOption,
            "An inactive parent hides its option for new bookings but keeps the description for old bookings.");
        var reactivated = await ExpectAsync(Patch, $"/api/categories/{categoryId}", OK, manager, new { status = "ACTIVE" });
        Require(reactivated.GetProperty("name").GetString() == "Grooming", "PATCH keeps the fields that were not sent.");
        Require(ContainsId(await ExpectAsync(Get, $"/api/services?categoryId={categoryId}&keyword=Bath", OK), serviceId) &&
            ContainsId(await ExpectAsync(Get, $"/api/services/{serviceId}/options?species=DOG&weight=4&activeOnly=true", OK), firstOption) &&
            (await ExpectAsync(Get, $"/api/services/{serviceId}/options?species=CAT&weight=4&activeOnly=true", OK)).GetArrayLength() == 0,
            "Resource search and option filtering return only the requested catalog/species.");
        // Gợi ý dịch vụ (D-27): bộ test không cấu hình khóa Gemini nên lần hỏi có ứng viên phải trả 503.
        const string suggestions = "/api/services/suggestions";
        var need = new { description = "Chó cần tắm sạch", species = "DOG", weight = 4 };
        await ExpectAsync(Post, suggestions, Unauthorized, body: need);
        await ExpectAsync(Post, suggestions, Forbidden, manager, need);
        await ExpectAsync(Post, suggestions, BadRequest, S.Customer, new { species = "DOG" });
        var noMatch = await ExpectAsync(Post, suggestions, OK, S.Customer, new { description = "Cá cần làm sạch hồ", species = "FISH" });
        Require(noMatch.GetProperty("items").GetArrayLength() == 0, "No bookable option gives an empty suggestion list.");
        var unavailable = await SendAsync(Post, suggestions, S.Customer, need);
        Require(unavailable.Status == ServiceUnavailable, $"A missing Gemini key should return 503, got {(int)unavailable.Status}.");
        RequireProblem(JsonSerializer.Deserialize<JsonElement>(unavailable.Text), 503, "TemporaryFailure", "Missing Gemini key");
        // Ba lần gọi của khách ở trên đã tính vào hạn mức 5 lần/phút.
        await ExpectAsync(Post, suggestions, ServiceUnavailable, S.Customer, need);
        await ExpectAsync(Post, suggestions, ServiceUnavailable, S.Customer, need);
        await ExpectAsync(Post, suggestions, TooManyRequests, S.Customer, need);
        var extraCategory = Id(await ExpectAsync(Post, "/api/categories", Created, manager, new { name = "Temporary catalog" }));
        var extraService = Id(await ExpectAsync(Post, $"/api/categories/{extraCategory}/services", Created, manager,
            new { serviceName = "Temporary service" }));
        var extraOptions = $"/api/services/{extraService}/options";
        var extraOption = Id(await ExpectAsync(Post, extraOptions, Created, manager,
            new { species = "CAT", minWeight = 1, maxWeight = 8, unitPrice = 60_000, durationMinutes = 20 }));
        await ExpectAsync(Patch, $"{OptionsPath}/{extraOption}", NotFound, manager, new { durationMinutes = 25 });
        await ExpectAsync(Patch, $"{extraOptions}/{extraOption}", BadRequest, manager, new { minWeight = 9 });
        var patchedOption = await ExpectAsync(Patch, $"{extraOptions}/{extraOption}", OK, manager, new { durationMinutes = 25 });
        Require(patchedOption.GetProperty("durationMinutes").GetInt32() == 25 && patchedOption.GetProperty("unitPrice").GetDecimal() == 60_000,
            "Option PATCH changes only the duration.");
        await ExpectAsync(Delete, $"{extraOptions}/{extraOption}", NoContent, manager);
        await ExpectAsync(Delete, $"/api/services/{extraService}", NoContent, manager);
        await ExpectAsync(Delete, $"/api/categories/{extraCategory}", NoContent, manager);
        Require((await ExpectAsync(Get, $"/api/categories/{extraCategory}", OK)).GetProperty("status").GetString() == "INACTIVE" &&
            (await ExpectAsync(Get, $"/api/services/{extraService}", OK)).GetProperty("status").GetString() == "INACTIVE" &&
            (await ExpectAsync(Get, $"{extraOptions}/{extraOption}", OK)).GetProperty("status").GetString() == "INACTIVE",
            "Catalog removal preserves all three records as INACTIVE.");
        Console.WriteLine("PASS RES-01 and RES-02: catalog management, search, and option selection.");
        Console.WriteLine("PASS Integration Resource: active catalog and historical descriptions on PostgreSQL.");
        Console.WriteLine("PASS API Resource: public reads, write permission and validation.");
    });
}
