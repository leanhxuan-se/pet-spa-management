using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.DependencyInjection;
using PetSpa.SharedKernel.Application.Abstractions;
using PetSpa.SharedKernel.Http;

namespace PetSpa.UnitTests;

// Kết quả nghiệp vụ được trả về theo một định dạng ProblemDetails với "code" ổn định.
public sealed class SharedKernelHttpTests
{
    public static TheoryData<Result<int>, int, string> ProblemCases => new()
    {
        { Result<int>.ValidationFailed(new Dictionary<string, string[]> { ["name"] = ["Bắt buộc."] }), 400, ProblemCodes.ValidationFailed },
        { Result<int>.BadRequest("name", "Sai."), 400, ProblemCodes.ValidationFailed },
        { Result<int>.TimeError("Khoảng giờ sai."), 400, ProblemCodes.InvalidTimeRange },
        { Result<int>.UnActive("staffId", "Ngừng hoạt động."), 400, ProblemCodes.Inactive },
        { Result<int>.Unauthorized("Hết phiên."), 401, ProblemCodes.Unauthorized },
        { Result<int>.Forbidden("Thiếu quyền."), 403, ProblemCodes.Forbidden },
        { Result<int>.NotFound("Không thấy."), 404, ProblemCodes.ResourceNotFound },
        { Result<int>.Duplicate("phone", "Trùng."), 409, ProblemCodes.Duplicate },
        { Result<int>.Conflict("Sai trạng thái."), 409, ProblemCodes.Conflict },
        { Result<int>.Unprocessable(new Dictionary<string, string[]> { ["amount"] = ["Sai số tiền."] }), 422, ProblemCodes.Unprocessable },
        { Result<int>.ServiceUnavailable("Thử lại."), 503, ProblemCodes.TemporaryFailure }
    };

    [Theory]
    [MemberData(nameof(ProblemCases))]
    public void Error_results_map_to_status_code_and_stable_code(Result<int> result, int status, string code)
    {
        var problem = Assert.IsType<ProblemHttpResult>(result.ToHttpResult());

        Assert.Equal(status, problem.StatusCode);
        Assert.Equal(code, problem.ProblemDetails.Extensions["code"]);
        Assert.False(string.IsNullOrEmpty(problem.ProblemDetails.Detail));
    }

    [Fact]
    public void Field_errors_are_returned_in_the_errors_member()
    {
        var problem = Assert.IsType<ProblemHttpResult>(Result<int>.BadRequest("name", "Sai.").ToHttpResult());

        var validation = Assert.IsType<HttpValidationProblemDetails>(problem.ProblemDetails);
        Assert.Single(validation.Errors);
    }

    [Fact]
    public void A_single_message_is_returned_as_detail_without_errors()
    {
        var problem = Assert.IsType<ProblemHttpResult>(Result<int>.NotFound("Không thấy.").ToHttpResult());

        Assert.IsNotType<HttpValidationProblemDetails>(problem.ProblemDetails);
        Assert.Equal("Không thấy.", problem.ProblemDetails.Detail);
    }

    [Theory]
    [InlineData(StatusCodes.Status200OK)]
    [InlineData(StatusCodes.Status201Created)]
    [InlineData(StatusCodes.Status204NoContent)]
    public void Success_results_map_to_2xx(int status)
    {
        var result = status switch
        {
            StatusCodes.Status200OK => Result<int>.Success(1),
            StatusCodes.Status201Created => Result<int>.Created(1),
            _ => Result<int>.NoContent()
        };

        Assert.Equal(status, Assert.IsAssignableFrom<IStatusCodeHttpResult>(result.ToHttpResult()).StatusCode);
    }

    [Fact]
    public async Task Validation_filter_returns_problem_with_route_status_before_the_handler_runs()
    {
        var services = new ServiceCollection()
            .AddSingleton<IValidator<Probe>, ProbeValidator>()
            .BuildServiceProvider();
        var context = new DefaultEndpointFilterInvocationContext(
            new DefaultHttpContext { RequestServices = services }, new Probe(""));
        var handlerRan = false;

        var result = await new ValidationFilter<Probe>(StatusCodes.Status422UnprocessableEntity)
            .InvokeAsync(context, _ => { handlerRan = true; return ValueTask.FromResult<object?>(null); });

        var problem = Assert.IsType<ProblemHttpResult>(result);
        Assert.Equal(422, problem.StatusCode);
        Assert.Contains("Name", Assert.IsType<HttpValidationProblemDetails>(problem.ProblemDetails).Errors.Keys);
        Assert.False(handlerRan);
    }

    public sealed record Probe(string Name);

    private sealed class ProbeValidator : AbstractValidator<Probe>
    {
        public ProbeValidator() => RuleFor(x => x.Name).NotEmpty();
    }
}
