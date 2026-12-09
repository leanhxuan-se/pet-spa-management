using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using PetSpa.SharedKernel.Http;

namespace PetSpa.UnitTests;

// ETag cho các tuyến polling: 304 khi If-None-Match khớp, giữ nguyên phản hồi lỗi.
public sealed class ConditionalGetTests
{
    [Theory]
    [InlineData("W/\"abc\"", true)]
    [InlineData("\"abc\"", true)]                  // so khớp yếu bỏ qua tiền tố W/
    [InlineData("\"x\", W/\"abc\"", true)]          // danh sách nhiều ETag
    [InlineData("*", true)]
    [InlineData("W/\"other\"", false)]
    [InlineData("", false)]
    public void If_none_match_uses_weak_comparison(string header, bool expected)
        => Assert.Equal(expected, ETagFilter.Matches(header, "W/\"abc\""));

    [Fact]
    public async Task Returns_304_with_headers_when_the_client_already_has_the_same_body()
    {
        var first = await RunAsync(ifNoneMatch: null, Results.Ok(new { unread = 1 }));
        var etag = first.Context.Response.Headers.ETag.ToString();

        var second = await RunAsync(etag, Results.Ok(new { unread = 1 }));

        Assert.Equal(StatusCodes.Status200OK, Assert.IsAssignableFrom<IStatusCodeHttpResult>(first.Result).StatusCode);
        Assert.StartsWith("W/\"", etag);
        Assert.Equal(StatusCodes.Status304NotModified, Assert.IsAssignableFrom<IStatusCodeHttpResult>(second.Result).StatusCode);
        Assert.Equal("private, no-cache", second.Context.Response.Headers.CacheControl.ToString());
    }

    [Fact]
    public async Task A_changed_body_gets_a_new_tag_and_a_full_response()
    {
        var first = await RunAsync(null, Results.Ok(new { unread = 1 }));
        var etag = first.Context.Response.Headers.ETag.ToString();

        var second = await RunAsync(etag, Results.Ok(new { unread = 2 }));

        Assert.NotEqual(etag, second.Context.Response.Headers.ETag.ToString());
        Assert.Equal(StatusCodes.Status200OK, Assert.IsAssignableFrom<IStatusCodeHttpResult>(second.Result).StatusCode);
    }

    [Fact]
    public async Task Error_responses_pass_through_without_a_tag()
    {
        var run = await RunAsync("*", ApiProblems.Forbidden("Thiếu quyền."));

        Assert.IsType<ProblemHttpResult>(run.Result);
        Assert.False(run.Context.Response.Headers.ContainsKey("ETag"));
    }

    private static async Task<(object? Result, HttpContext Context)> RunAsync(string? ifNoneMatch, IResult handlerResult)
    {
        var services = new ServiceCollection().AddOptions().Configure<JsonOptions>(_ => { }).BuildServiceProvider();
        var http = new DefaultHttpContext { RequestServices = services };
        if (ifNoneMatch is not null)
            http.Request.Headers.IfNoneMatch = ifNoneMatch;

        var result = await new ETagFilter().InvokeAsync(
            new DefaultEndpointFilterInvocationContext(http), _ => ValueTask.FromResult<object?>(handlerResult));
        return (result, http);
    }
}
