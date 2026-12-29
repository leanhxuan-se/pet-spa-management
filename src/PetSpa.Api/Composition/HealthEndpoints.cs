// Đăng ký tuyến kiểm tra tình trạng hoạt động của API.
using Npgsql;
using PetSpa.SharedKernel.Http;

namespace PetSpa.Api.Composition;

// Phản hồi khi API hoặc kết nối PostgreSQL hoạt động.
internal sealed record HealthResponse(string Status);

public static class HealthEndpoints
{
    public static void MapHealthEndpoint(this IEndpointRouteBuilder app)
    {
        // API đang chạy.
        app.MapGet("/health", () => TypedResults.Ok(new HealthResponse("ok"))).AllowAnonymous();

        // API đang chạy và kết nối được PostgreSQL; không kết nối được thì trả 503.
        app.MapGet("/health/ready", async (IConfiguration configuration, CancellationToken ct) =>
        {
            try
            {
                await using var connection = new NpgsqlConnection(configuration.GetConnectionString("DefaultConnection"));
                await connection.OpenAsync(ct);
                return Results.Ok(new HealthResponse("ok"));
            }
            catch (NpgsqlException)
            {
                return ApiProblems.Unavailable("Không kết nối được cơ sở dữ liệu.");
            }
        }).Produces<HealthResponse>().ProducesProblem(StatusCodes.Status503ServiceUnavailable).AllowAnonymous();
    }
}
