// Cấu hình tài liệu OpenAPI, bảo mật Bearer và schema của API.
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi;
using PetSpa.Modules.Billing.Domain.Enums;
using PetSpa.Modules.Booking.Application.Dtos;
using PetSpa.Modules.Booking.Domain.Enums;
using PetSpa.Modules.Booking.Endpoints.Requests;
using PetSpa.SharedKernel.Application.Authentication;
using PetSpa.SharedKernel.Application.Dtos;

namespace PetSpa.Api.Composition;

public static class OpenApiRegistration
{
    private const string BearerScheme = "bearerAuth";

    // Đăng ký tài liệu OpenAPI và cấu hình bảo mật.
    public static IServiceCollection AddPetSpaOpenApi(this IServiceCollection services)
    {
        services.AddOpenApi(options =>
        {
            // Định nghĩa cơ chế xác thực Bearer dùng chung trong tài liệu.
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Components ??= new OpenApiComponents();
                document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
                document.Components.SecuritySchemes[BearerScheme] = new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.Http,
                    Scheme = "bearer",
                    BearerFormat = "JWT"
                };
                return Task.CompletedTask;
            });

            // Gắn yêu cầu xác thực và các phản hồi lỗi theo chính sách của từng tuyến.
            options.AddOperationTransformer((operation, context, _) =>
            {
                if (context.Description.ActionDescriptor.EndpointMetadata.OfType<IAllowAnonymous>().Any())
                {
                    operation.Security = [];
                    return Task.CompletedTask;
                }

                // Mọi tuyến còn lại dùng chính sách riêng hoặc chính sách mặc định khi không có khai báo.
                operation.Security =
                [
                    new OpenApiSecurityRequirement
                    {
                        [new OpenApiSecuritySchemeReference(BearerScheme, context.Document)] = []
                    }
                ];
                operation.Responses ??= new OpenApiResponses();
                operation.Responses.TryAdd("401", new OpenApiResponse { Description = "Authentication required." });
                operation.Responses.TryAdd("403", new OpenApiResponse { Description = "Access denied." });
                if (operation.OperationId == "ListBookings" &&
                    operation.Parameters?.FirstOrDefault(parameter => parameter.Name == "status")?.Schema is OpenApiSchema status)
                {
                    status.Enum = Enum.GetNames<BookingStatus>().Select(name => (JsonNode)JsonValue.Create(name)!).ToList();
                }
                if (operation.OperationId == "ListInvoices" &&
                    operation.Parameters?.FirstOrDefault(parameter => parameter.Name == "status")?.Schema is OpenApiSchema invoiceStatus)
                {
                    invoiceStatus.Enum = Enum.GetNames<InvoiceStatus>().Select(name => (JsonNode)JsonValue.Create(name)!).ToList();
                }
                if (operation.OperationId == "RecordInvoicePayment" &&
                    operation.Parameters?.FirstOrDefault(parameter => parameter.Name == "Idempotency-Key") is OpenApiParameter key)
                {
                    key.Required = true;
                }
                return Task.CompletedTask;
            });

            // Điều chỉnh schema để biểu diễn đúng dữ liệu đăng nhập và hồ sơ.
            options.AddSchemaTransformer((schema, context, _) =>
            {
                if (context.JsonTypeInfo.Type == typeof(LoginResponse) &&
                    schema.Properties?["role"] is OpenApiSchema role)
                {
                    schema.Required = new HashSet<string> { "accessToken", "tokenType", "expiresAtUtc", "role", "user" };
                    role.Enum =
                    [
                        JsonValue.Create(AccountRoles.Customer),
                        JsonValue.Create(AccountRoles.Staff),
                        JsonValue.Create(AccountRoles.Receptionist),
                        JsonValue.Create(AccountRoles.Manager),
                        JsonValue.Create(AccountRoles.Admin)
                    ];
                    if (schema.Properties["tokenType"] is OpenApiSchema tokenType)
                        tokenType.Enum = [JsonValue.Create("Bearer")];
                }
                else if (context.JsonTypeInfo.Type == typeof(LoginUser))
                {
                    schema.Required = new HashSet<string> { "id", "fullName", "phone" };
                }
                else if (context.JsonTypeInfo.Type == typeof(ChangeBookingStatusRequest) &&
                    schema.Properties?["status"] is OpenApiSchema status)
                {
                    schema.AdditionalPropertiesAllowed = false;
                    schema.Required = new HashSet<string> { "status" };
                    status.Enum = [JsonValue.Create("confirmed"), JsonValue.Create("completed")];
                }
                else if (context.JsonTypeInfo.Type == typeof(UpdateBookingCommand))
                {
                    schema.AdditionalPropertiesAllowed = false;
                    schema.MinProperties = 1;
                }
                return Task.CompletedTask;
            });
        });
        return services;
    }
}
