// Chạy FluentValidation cho body của tuyến trước khi vào handler và trả lỗi theo định dạng ProblemDetails chung.
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace PetSpa.SharedKernel.Http;

public static class ValidationFilterExtensions
{
    // Kiểm tra tham số kiểu TRequest bằng IValidator<TRequest> đã đăng ký.
    // statusCode giữ mã HTTP hiện có của từng tuyến: 400 mặc định, 422 cho các tuyến Customer đã công bố mã này.
    public static RouteHandlerBuilder WithValidation<TRequest>(
        this RouteHandlerBuilder builder, int statusCode = StatusCodes.Status400BadRequest)
        => builder
            .AddEndpointFilter(new ValidationFilter<TRequest>(statusCode))
            .ProducesValidationProblem(statusCode);
}

internal sealed class ValidationFilter<TRequest>(int statusCode) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var validator = context.HttpContext.RequestServices.GetService<IValidator<TRequest>>()
            ?? throw new InvalidOperationException($"No validator is registered for {typeof(TRequest).Name}.");

        foreach (var argument in context.Arguments)
        {
            if (argument is not TRequest request)
                continue;

            var result = await validator.ValidateAsync(request, context.HttpContext.RequestAborted);
            if (!result.IsValid)
                return ApiProblems.Validation(result.ToDictionary(), statusCode);
        }

        return await next(context);
    }
}
