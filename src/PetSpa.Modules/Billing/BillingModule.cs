// Đăng ký cơ sở dữ liệu và các thành phần của module thanh toán.
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Routing;
using PetSpa.Modules.Billing.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using PetSpa.Modules.Billing.Application.Abstractions;
using PetSpa.Modules.Billing.Application.Services;
using PetSpa.Modules.Billing.Contracts;
using PetSpa.Modules.Billing.Endpoints;
using PetSpa.Modules.Billing.Infrastructure.Services;

namespace PetSpa.Modules.Billing;

public static class BillingModule
{
    // Đăng ký các dịch vụ của module thanh toán.
    public static IServiceCollection AddBillingModule(this IServiceCollection services, string ConnectionString)
    {
        // Cấu hình kết nối PostgreSQL và bảng lịch sử migration của module.
        services.AddDbContext<BillingDbContext>(options =>
        {
            options.UseNpgsql(ConnectionString, npgsql =>
            {
                // Ghi lịch sử migration riêng trong schema của module.
                npgsql.MigrationsHistoryTable("__EFMigrationsHistory", "billing");
            });
        });
        // Đăng ký repository, dịch vụ hoặc hợp đồng nghiệp vụ vào bộ chứa phụ thuộc.
        services.AddScoped<IBillingModule, BillingModuleContract>();
        services.AddScoped<IBillingRepository, BillingRepository>();
        services.AddScoped<BillingService>();
        return services;
    }

    public static IEndpointRouteBuilder MapBillingModuleEndpoint(this IEndpointRouteBuilder app)
        => app.MapBillingEndpoints();
}
