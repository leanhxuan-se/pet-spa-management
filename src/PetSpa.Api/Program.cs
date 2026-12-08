using System.Text.Json.Serialization;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using PetSpa.Api.Composition;
using PetSpa.Modules.Auth;
using PetSpa.Modules.Billing;
using PetSpa.Modules.Booking;
using PetSpa.Modules.Customer;
using PetSpa.Modules.Operation;
using PetSpa.Modules.Resource;

PetSpaApplication.Build(WebApplication.CreateBuilder(args)).Run();

internal static class PetSpaApplication
{
    internal static WebApplication Build(WebApplicationBuilder builder)
    {
        var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("Set ConnectionStrings:DefaultConnection in appsettings.json or in the process environment.");

        builder.Services.AddBillingModule(connectionString);
        builder.Services.AddBookingModule(connectionString);
        builder.Services.AddCustomerModule(connectionString);
        builder.Services.AddOperationModule(connectionString);
        builder.Services.AddResourceModule(connectionString);
        builder.Services.AddAuthModule(builder.Configuration, connectionString);
        builder.Services.AddHealthChecks().Add(new HealthCheckRegistration(
            "postgres", new PostgreSqlReadinessCheck(connectionString),
            failureStatus: HealthStatus.Unhealthy, tags: null, timeout: TimeSpan.FromSeconds(5)));

        builder.Services.AddCors(options =>
        {
            options.AddPolicy("AllowAll", policy =>
            {
                policy.AllowAnyHeader()
                      .AllowAnyMethod()
                      .AllowAnyOrigin();
            });
        });
        builder.Services.AddPetSpaErrorHandling();
        builder.Services.AddPetSpaOpenApi();
        builder.Services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
            // Từ chối trường ngoài hợp đồng thay vì bỏ qua im lặng (BR-GEN-06, BOOK-03).
            options.SerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
        });

        var app = builder.Build();
        app.UsePetSpaErrorHandling();
        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi().AllowAnonymous();
            app.MapOpenApi("/swagger/{documentName}/swagger.json").AllowAnonymous();
            app.UseSwaggerUI();
        }

        app.UseHttpsRedirection();
        app.UseCors("AllowAll");
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseRateLimiter();

        app.MapHealthEndpoint();
        app.MapAuthModuleEndpoint();
        app.MapCustomerModuleEndpoint();
        app.MapOperationModuleEndpoint();
        app.MapResourceModuleEndpoint();
        app.MapBookingModuleEndpoint();
        app.MapBillingModuleEndpoint();
        return app;
    }
}
