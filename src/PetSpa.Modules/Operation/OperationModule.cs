// Đăng ký cơ sở dữ liệu và các thành phần của module vận hành.
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using PetSpa.Modules.Operation.Infrastructure.Persistence;

using Microsoft.AspNetCore.Routing;
using PetSpa.Modules.Operation.Endpoints;
using PetSpa.Modules.Operation.Application.Abstractions;

using PetSpa.Modules.Operation.Application.Services;
using PetSpa.Modules.Operation.Application.Validators;
using PetSpa.Modules.Operation.Infrastructure.Persistence.Repositories;
using PetSpa.Modules.Operation.Infrastructure.Services;
using PetSpa.SharedKernel.Application.Authentication;

namespace PetSpa.Modules.Operation;

public static class OperationModule
{
    // Đăng ký các dịch vụ của module vận hành.
    public static IServiceCollection AddOperationModule(this IServiceCollection services, string connectionString)
    {
        // 1. Đăng ký kết nối cơ sở dữ liệu.
        services.AddDbContext<OperationDbContext>(options =>
        {
            options.UseNpgsql(connectionString, npgsql =>
            {
                npgsql.MigrationsAssembly(typeof(OperationDbContext).Assembly.FullName);
                npgsql.MigrationsHistoryTable("__EFMigrationsHistory", "operation");

            });
        });

        services.AddValidatorsFromAssemblyContaining<CreateStaffRequestValidator>(includeInternalTypes: true);
        // Đăng ký repository, dịch vụ hoặc hợp đồng nghiệp vụ vào bộ chứa phụ thuộc.
        services.AddScoped<IStaffRepository, StaffRepository>();
        services.AddScoped<IStaffShiftRepository, StaffShiftRepository>();
        services.AddScoped<IRoomRepository, RoomRepository>();
        services.AddScoped<IStaffAuthProfiles, StaffAuthProfiles>();
        services.AddScoped<IServiceSessionRepository, ServiceSessionRepository>();
        services.AddScoped<IStaffAssignmentRepository, StaffAssignmentRepository>();
        services.AddScoped<IStaffNotificationRepository, StaffNotificationRepository>();
        services.AddScoped<RoomService>();
        services.AddScoped<StaffService>();
        services.AddScoped<StaffShiftService>();
        services.AddScoped<ServiceSessionService>();
        services.AddScoped<ServiceSessionGroupService>();
        services.AddScoped<StaffNotificationService>();
        services.AddScoped<StaffAssignmentService>();
        return services;
    }
     // Đăng ký các endpoint của module vận hành.
     public static IEndpointRouteBuilder MapOperationModuleEndpoint(this IEndpointRouteBuilder app) // Gắn nhóm tuyến phòng, nhân viên, ca làm, phiên và thông báo.
    {

        app.MapRoomEndpoints();
        app.MapStaffEndpoints();
        app.MapStaffShiftEndpoints();
        app.MapServiceSessionEndpoints();
        app.MapMeEndpoints();

        return app;
    }
}
