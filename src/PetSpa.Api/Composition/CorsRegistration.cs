// CORS chỉ cần cho client chạy trong trình duyệt; WPF gọi API trực tiếp nên không bị CORS chặn.
namespace PetSpa.Api.Composition;

internal static class CorsRegistration
{
    public const string PolicyName = "PetSpaCors";

    // Development cho phép mọi nguồn để thử Swagger và công cụ cục bộ; môi trường khác chỉ cho các nguồn trong Cors:AllowedOrigins.
    public static IServiceCollection AddPetSpaCors(
        this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        var allowedOrigins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        return services.AddCors(options => options.AddPolicy(PolicyName, policy =>
        {
            if (environment.IsDevelopment())
                policy.AllowAnyOrigin();
            else
                policy.WithOrigins(allowedOrigins);

            policy.AllowAnyHeader().AllowAnyMethod()
                .WithExposedHeaders(Observability.CorrelationHeader, "Deprecation", "Link");
        }));
    }
}
