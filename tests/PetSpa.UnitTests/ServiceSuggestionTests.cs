using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PetSpa.Modules.Resource.Application.Abstractions;
using PetSpa.Modules.Resource.Application.Services;
using PetSpa.Modules.Resource.Application.Validators;
using PetSpa.Modules.Resource.Domain.Entities;
using PetSpa.Modules.Resource.Endpoints.Requests;
using PetSpa.Modules.Resource.Infrastructure.Configuration;
using PetSpa.Modules.Resource.Infrastructure.Services;
using PetSpa.SharedKernel.Application.Abstractions;
using PetSpa.SharedKernel.Domain;

namespace PetSpa.UnitTests;

// Gợi ý dịch vụ bằng Gemini (D-27): lọc kết quả của mô hình, đọc phản hồi và xử lý lỗi. Không gọi Gemini thật.
public sealed class ServiceSuggestionTests
{
    private static readonly SuggestServicesRequest Request = new("  Chó rụng lông nhiều  ", Species.DOG, 8.5m);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static ServiceOption Option(long id) => new()
    {
        Id = id, ServiceId = id * 10, Species = Species.DOG, DurationMinutes = 30, UnitPrice = id * 1000m,
        Service = new Service { Id = id * 10, ServiceName = $"Dịch vụ {id}" }
    };

    [Fact]
    public async Task Unknown_and_repeated_ids_are_dropped_and_details_come_from_the_catalog()
    {
        var model = new FakeModel([new(2, "Hợp nhất"), new(99, "Không có"), new(2, "Trùng"), new(1, "Cũng hợp")]);

        var result = await new ServiceSuggestionService(new FakeOptions(Option(1), Option(2)), model).SuggestAsync(Request, Token);

        Assert.Equal(ResultStatus.Success, result.Status);
        Assert.Equal([2L, 1L], result.Value!.Select(item => item.OptionId));
        Assert.Equal((20L, "Dịch vụ 2", 2000m, "Hợp nhất"),
            (result.Value![0].ServiceId, result.Value[0].ServiceName, result.Value[0].UnitPrice, result.Value[0].Reason));
        Assert.Equal("Chó rụng lông nhiều", model.Prompt!.Description);
    }

    [Fact]
    public async Task At_most_five_suggestions_are_returned()
    {
        var options = Enumerable.Range(1, 8).Select(id => Option(id)).ToArray();
        var model = new FakeModel(options.Select(option => new SuggestedOption(option.Id, "Hợp")).ToList());

        var result = await new ServiceSuggestionService(new FakeOptions(options), model).SuggestAsync(Request, Token);

        Assert.Equal(5, result.Value!.Count);
    }

    [Fact]
    public async Task Model_is_not_called_without_bookable_options()
    {
        var model = new FakeModel(null);

        var result = await new ServiceSuggestionService(new FakeOptions(), model).SuggestAsync(Request, Token);

        Assert.Equal(ResultStatus.Success, result.Status);
        Assert.Empty(result.Value!);
        Assert.Null(model.Prompt);
    }

    [Fact]
    public async Task Unavailable_model_is_reported_as_service_unavailable()
    {
        var result = await new ServiceSuggestionService(new FakeOptions(Option(1)), new FakeModel(null)).SuggestAsync(Request, Token);

        Assert.Equal(ResultStatus.ServiceUnavailable, result.Status);
    }

    [Fact]
    public async Task Gemini_request_keeps_the_key_in_the_header_and_the_output_step_is_read()
    {
        var handler = new FakeHandler(HttpStatusCode.OK, Interaction("""{"suggestions":[{"option_id":1,"reason":" Giảm lông rụng "}]}"""));

        var suggestions = await AskAsync(handler);

        Assert.Equal([new SuggestedOption(1, "Giảm lông rụng")], suggestions!);
        Assert.Equal("https://generativelanguage.googleapis.com/v1beta/interactions", handler.Uri);
        Assert.Equal("test-key", handler.Key);
        using var body = JsonDocument.Parse(handler.Body!);
        var root = body.RootElement;
        Assert.Equal("gemini-3.5-flash-lite", root.GetProperty("model").GetString());
        Assert.False(root.GetProperty("store").GetBoolean());
        Assert.Equal("application/json", root.GetProperty("response_format").GetProperty("mime_type").GetString());
        using var input = JsonDocument.Parse(root.GetProperty("input").GetString()!);
        Assert.Equal("Rụng lông", input.RootElement.GetProperty("customer_need").GetString());
        Assert.Equal(1, input.RootElement.GetProperty("options")[0].GetProperty("option_id").GetInt64());
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, "{}")]
    [InlineData(HttpStatusCode.Unauthorized, "{}")]
    [InlineData(HttpStatusCode.InternalServerError, "oops")]
    [InlineData(HttpStatusCode.OK, "not json")]
    [InlineData(HttpStatusCode.OK, "{}")]
    [InlineData(HttpStatusCode.OK, """{"status":"incomplete","steps":[]}""")]
    [InlineData(HttpStatusCode.OK, """{"status":"completed","steps":[]}""")]
    [InlineData(HttpStatusCode.OK, """{"status":"completed","steps":[{"type":"model_output","content":[{"type":"text","text":"{\"suggestions\":["}]}]}""")]
    public async Task Gemini_errors_and_unusable_answers_give_no_result(HttpStatusCode status, string body)
        => Assert.Null(await AskAsync(new FakeHandler(status, body)));

    [Fact]
    public async Task Missing_key_skips_the_call()
    {
        var handler = new FakeHandler(HttpStatusCode.OK, "{}");

        Assert.Null(await AskAsync(handler, apiKey: " "));
        Assert.Null(handler.Uri);
    }

    [Fact]
    public async Task Timeout_gives_no_result_but_client_cancellation_is_passed_on()
    {
        Assert.Null(await AskAsync(new FakeHandler(HttpStatusCode.OK, "{}", hang: true), timeout: TimeSpan.FromMilliseconds(50)));

        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            AskAsync(new FakeHandler(HttpStatusCode.OK, "{}", hang: true), ct: cancelled.Token));
    }

    [Fact]
    public void Request_requires_description_and_species_and_checks_weight()
    {
        var validator = new SuggestServicesRequestValidator();

        Assert.True(validator.Validate(Request).IsValid);
        Assert.True(validator.Validate(Request with { Weight = null }).IsValid);
        Assert.Equal(["Description", "Species"], validator.Validate(new SuggestServicesRequest()).ToDictionary().Keys.Order());
        Assert.Contains("Description", validator.Validate(Request with { Description = " ab " }).ToDictionary().Keys);
        Assert.Contains("Description", validator.Validate(Request with { Description = new string('a', 501) }).ToDictionary().Keys);
        Assert.Contains("Weight", validator.Validate(Request with { Weight = -1 }).ToDictionary().Keys);
    }

    private static async Task<IReadOnlyList<SuggestedOption>?> AskAsync(
        FakeHandler handler, string apiKey = "test-key", TimeSpan? timeout = null, CancellationToken? ct = null)
    {
        using var http = new HttpClient(handler) { Timeout = timeout ?? TimeSpan.FromSeconds(10) };
        var model = new GeminiSuggestionModel(
            http, Options.Create(new GeminiOptions { ApiKey = apiKey }), NullLogger<GeminiSuggestionModel>.Instance);
        return await model.SuggestAsync(new SuggestionPrompt("Rụng lông", Species.DOG, 8.5m, 5, [Option(1)]), ct ?? Token);
    }

    // Phản hồi mẫu theo tài liệu Interactions API, có thêm bước suy luận phải được bỏ qua.
    private static string Interaction(string output) => JsonSerializer.Serialize(new
    {
        status = "completed",
        steps = new object[]
        {
            new { type = "thought", signature = "abc" },
            new { type = "model_output", content = new[] { new { type = "text", text = output } } }
        }
    });

    private sealed class FakeModel(IReadOnlyList<SuggestedOption>? answer) : IServiceSuggestionModel
    {
        public SuggestionPrompt? Prompt { get; private set; }

        public Task<IReadOnlyList<SuggestedOption>?> SuggestAsync(SuggestionPrompt prompt, CancellationToken ct)
        {
            Prompt = prompt;
            return Task.FromResult(answer);
        }
    }

    private sealed class FakeOptions(params ServiceOption[] options) : IServiceOptionRepository
    {
        public Task<IReadOnlyList<ServiceOption>> ListBookableAsync(Species species, decimal? weight, CancellationToken ct)
            => Task.FromResult<IReadOnlyList<ServiceOption>>(options);

        public Task<IReadOnlyList<ServiceOption>> ListAsync(long serviceId, CancellationToken ct, bool activeOnly = false,
            Species? species = null, decimal? weight = null) => throw new NotSupportedException();
        public Task<ServiceOption?> GetByIdAsync(long id, CancellationToken ct) => throw new NotSupportedException();
        public void Add(ServiceOption option) => throw new NotSupportedException();
        public Task SaveChangesAsync(CancellationToken ct) => throw new NotSupportedException();
    }

    private sealed class FakeHandler(HttpStatusCode status, string body, bool hang = false) : HttpMessageHandler
    {
        public string? Uri { get; private set; }
        public string? Key { get; private set; }
        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (hang)
                await Task.Delay(Timeout.Infinite, cancellationToken);
            Uri = request.RequestUri!.ToString();
            Key = request.Headers.GetValues("x-goog-api-key").Single();
            Body = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }
}
