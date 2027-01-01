// Cấu hình tài liệu OpenAPI và khai báo xác thực Bearer để thử các tuyến cần đăng nhập trên Swagger UI.
using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi;

namespace PetSpa.Api.Composition;

public static class OpenApiRegistration
{
    private const string BearerScheme = "bearerAuth";

    public static IServiceCollection AddPetSpaOpenApi(this IServiceCollection services)
    {
        services.AddOpenApi(options =>
        {
            // Khai báo cơ chế xác thực Bearer (JWT) dùng chung trong tài liệu.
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

            // Tuyến không cho phép truy cập ẩn danh thì yêu cầu token Bearer và có thể trả 401.
            options.AddOperationTransformer((operation, context, _) =>
            {
                if (!context.Description.ActionDescriptor.EndpointMetadata.OfType<IAllowAnonymous>().Any())
                {
                    operation.Security =
                    [
                        new OpenApiSecurityRequirement
                        {
                            [new OpenApiSecuritySchemeReference(BearerScheme, context.Document)] = []
                        }
                    ];
                    operation.Responses ??= [];
                    operation.Responses.TryAdd("401", new OpenApiResponse { Description = "Unauthorized" });
                }
                return Task.CompletedTask;
            });
        });
        return services;
    }
}
