// Giữ route cũ chạy song song với route mới trong thời gian client chuyển đổi.
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace PetSpa.SharedKernel.Http;

public static class DeprecatedRoutes
{
    // Đánh dấu route là alias cũ: OpenAPI hiện deprecated, phản hồi có header Deprecation và Link tới route thay thế (RFC 9745, RFC 8288).
    public static TBuilder AsDeprecatedAlias<TBuilder>(this TBuilder builder, string successor)
        where TBuilder : IEndpointConventionBuilder
    {
        builder.WithMetadata(new ObsoleteAttribute($"Use {successor} instead."));
        builder.AddEndpointFilter(async (context, next) =>
        {
            var headers = context.HttpContext.Response.Headers;
            headers["Deprecation"] = "true";
            headers.Link = $"<{successor}>; rel=\"successor-version\"";
            return await next(context);
        });
        return builder;
    }
}
