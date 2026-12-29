// Đăng ký cơ sở dữ liệu và các thành phần của module khách hàng và thú cưng.
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PetSpa.Modules.Customer.Infrastructure.Persistence;
using PetSpa.Modules.Customer.Infrastructure.Persistence.Repositories;
using Microsoft.AspNetCore.Routing;
using PetSpa.Modules.Customer.Endpoints;
using FluentValidation;
using PetSpa.Modules.Customer.Application.Validators;
using PetSpa.Modules.Customer.Application.Abstractions;
using PetSpa.Modules.Customer.Application.Services;
using PetSpa.Modules.Customer.Infrastructure.Services;
using PetSpa.Modules.Customer.Contracts;
using PetSpa.SharedKernel.Application.Authentication;


namespace PetSpa.Modules.Customer;

public static class CustomerModule
{
    // Đăng ký các dịch vụ của module khách hàng.
    public static IServiceCollection AddCustomerModule(this IServiceCollection services, string connectionString)
    {
        // 1. Đăng ký kết nối cơ sở dữ liệu.
        services.AddDbContext<CustomerDbContext>(options =>
        {
            options.UseNpgsql(connectionString, npgsql =>
            {

                npgsql.MigrationsAssembly("PetSpa.Modules.Customer");

                // Ghi lịch sử migration riêng trong schema của module.
                npgsql.MigrationsHistoryTable("__EFMigrationsHistory", "customer");
            });
        });
        // Tự động đăng ký các bộ kiểm tra dữ liệu trong module khách hàng.
        services.AddValidatorsFromAssemblyContaining<UpdateCustomerRequestValidator>(includeInternalTypes: true);
        // 2. Đăng ký các dịch vụ cần sử dụng.

        // Đăng ký các interface và dịch vụ liên quan đến CustomerModule
        services.AddScoped<ICustomerRepository, CustomerRepository>();
        services.AddScoped<IPetRepository, PetRepository>();
        services.AddScoped<IPetService, PetService>();
        services.AddScoped<ICustomerService, CustomerService>();
        services.AddScoped<ICustomerAuthProfiles, CustomerAuthProfiles>();
        services.AddScoped<ICustomerModule, CustomerModuleContract>();
        return services;
    }

    // Đăng ký các endpoint của module khách hàng.
    public static IEndpointRouteBuilder MapCustomerModuleEndpoint(this IEndpointRouteBuilder app) // Gắn các tuyến khách hàng và thú cưng.
    {
        app.MapCustomerEndpoint();
        app.MapPetEndpoint();

        return app;
    }
}
