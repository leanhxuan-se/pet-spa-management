// Đăng ký cơ sở dữ liệu và các thành phần của module danh mục dịch vụ.
using System.Threading.RateLimiting;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Routing;
using PetSpa.Modules.Resource.Application.Abstractions;
using PetSpa.Modules.Resource.Application.Services;
using PetSpa.Modules.Resource.Application.Validators;
using PetSpa.Modules.Resource.Endpoints;
using PetSpa.Modules.Resource.Infrastructure.Persistence;
using PetSpa.Modules.Resource.Infrastructure.Persistence.Repositories;
using PetSpa.Modules.Resource.Contracts;
using PetSpa.Modules.Resource.Infrastructure.Configuration;
using PetSpa.Modules.Resource.Infrastructure.Services;
using PetSpa.SharedKernel.Application.Authentication;

namespace PetSpa.Modules.Resource;

public static class ResourceModule
{
    private const int SuggestionsPerMinute = 5;

    // Đăng ký các dịch vụ của module danh mục dịch vụ.
    public static IServiceCollection AddResourceModule(
        this IServiceCollection services, IConfiguration configuration, string connectionString)
    {
        // 1. Đăng ký kết nối cơ sở dữ liệu.
        services.AddDbContext<ResourceDbContext>(options =>
        {
            options.UseNpgsql(connectionString, npgsql =>
            {
                npgsql.MigrationsAssembly(typeof(ResourceDbContext).Assembly.FullName);
                npgsql.MigrationsHistoryTable("__EFMigrationsHistory", "resource");
            });
        });
        // 2. Đăng ký các dịch vụ cần sử dụng.
        services.AddScoped<ICategoryRepository, CategoryRepository>();
        services.AddScoped<IServiceRepository, ServiceRepository>();
        services.AddScoped<IServiceOptionRepository, ServiceOptionRepository>();
        services.AddScoped<CategoryService>();
        services.AddScoped<ServiceCatalogService>();
        services.AddScoped<ServiceOptionService>();
        services.AddScoped<IResourceModule, ResourceModuleContract>();
        services.AddValidatorsFromAssemblyContaining<CreateServiceOptionRequestValidator>(includeInternalTypes: true);
        return services.AddServiceSuggestions(configuration);
    }

    // Đăng ký gợi ý dịch vụ bằng Gemini (D-27). Thiếu khóa API thì ứng dụng vẫn khởi động, chỉ tuyến gợi ý trả 503.
    private static IServiceCollection AddServiceSuggestions(this IServiceCollection services, IConfiguration configuration)
    {
        // 1. Cấu hình và client gọi Gemini.
        services.AddOptions<GeminiOptions>().Bind(configuration.GetSection("Gemini"))
            .Validate(o => !string.IsNullOrWhiteSpace(o.Model) && !string.IsNullOrWhiteSpace(o.ThinkingLevel),
                "Gemini:Model and Gemini:ThinkingLevel must not be empty.")
            .Validate(o => o.TimeoutSeconds is > 0 and <= 120, "Gemini:TimeoutSeconds must be between 1 and 120.")
            .ValidateOnStart();
        services.AddHttpClient<IServiceSuggestionModel, GeminiSuggestionModel>((provider, client) =>
            client.Timeout = TimeSpan.FromSeconds(provider.GetRequiredService<IOptions<GeminiOptions>>().Value.TimeoutSeconds));
        services.AddScoped<ServiceSuggestionService>();

        // 2. Giới hạn theo từng khách để một tài khoản không dùng hết hạn mức của khóa API.
        return services.AddRateLimiter(options => options.AddPolicy(ServiceSuggestionEndpoints.RateLimitPolicy, context =>
            RateLimitPartition.GetFixedWindowLimiter(context.User.GetCustomerId() ?? 0,
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = SuggestionsPerMinute, Window = TimeSpan.FromMinutes(1)
                })));
    }

    // Đăng ký các endpoint của module danh mục dịch vụ.
    public static IEndpointRouteBuilder MapResourceModuleEndpoint(this IEndpointRouteBuilder app)
    {
        // Gắn riêng các nhóm tuyến danh mục, dịch vụ, tùy chọn và gợi ý.
        app.MapCategoryEndpoints();
        app.MapServiceEndpoints();
        app.MapServiceOptionEndpoints();
        app.MapServiceSuggestionEndpoints();
        return app;
    }
}
