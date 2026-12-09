// Đăng ký các tuyến HTTP và chính sách truy cập cho lịch hẹn.
using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using PetSpa.Modules.Booking.Application.Dtos;
using PetSpa.Modules.Booking.Application.Services;
using PetSpa.Modules.Booking.Domain.Enums;
using PetSpa.Modules.Booking.Endpoints.Requests;
using PetSpa.SharedKernel.Application.Authentication;
using PetSpa.SharedKernel.Http;

namespace PetSpa.Modules.Booking.Endpoints;

public static class BookingEndpoints
{
    // Gắn các tuyến lịch hẹn và chính sách truy cập tương ứng.
    public static IEndpointRouteBuilder MapBookingEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/bookings").WithTags("Bookings");
        // Cho phép đọc chi tiết theo chính sách tài khoản đã xác thực.
        group.MapGet("/{id:long}", GetByIdAsync).WithName("GetBookingById")
            .RequireAuthorization(AuthorizationPolicies.AuthenticatedAccount)
            .Produces<BookingDto>().Produces(StatusCodes.Status404NotFound);

        // Giới hạn tuyến danh sách và chỉnh sửa cho nhóm lễ tân và quản lý.
        var frontDesk = group.MapGroup(string.Empty).RequireAuthorization(AuthorizationPolicies.FrontDesk);
        frontDesk.MapGet("/", GetPageAsync).WithName("ListBookings")
            .Produces<BookingPageDto>().ProducesValidationProblem();
        frontDesk.MapPost("/", CreateAsync).WithName("CreateBooking")
            .Produces<BookingDto>(StatusCodes.Status201Created).ProducesValidationProblem();
        frontDesk.MapPut("/{id:long}/services", ReplaceServicesAsync).WithName("ReplaceBookingServices")
            .Produces<BookingDto>().ProducesValidationProblem()
            .Produces(StatusCodes.Status404NotFound).Produces(StatusCodes.Status409Conflict);
        frontDesk.MapPut("/{id:long}", UpdateAsync).WithName("UpdateBooking")
            .Produces<BookingDto>().ProducesValidationProblem()
            .Produces(StatusCodes.Status404NotFound).Produces(StatusCodes.Status409Conflict);
        frontDesk.MapDelete("/{id:long}", CancelAsync).WithName("CancelBooking")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status404NotFound).Produces(StatusCodes.Status409Conflict);
        // Đăng ký tuyến chuyển trạng thái (BOOK-06) và chính sách tương ứng.
        frontDesk.MapPatch("/{id:long}", ChangeStatusAsync).WithName("ChangeBookingStatus")
            .Produces<BookingDto>().ProducesValidationProblem()
            .Produces(StatusCodes.Status404NotFound).Produces(StatusCodes.Status409Conflict);
        // Route số ít cũ, giữ trong thời gian client chuyển sang PATCH /api/bookings/{id}.
        app.MapPatch("/api/booking/{id:long}", ChangeStatusAsync).WithName("ChangeBookingStatusLegacy")
            .WithTags("Bookings").RequireAuthorization(AuthorizationPolicies.FrontDesk)
            .AsDeprecatedAlias("/api/bookings/{id}")
            .Produces<BookingDto>().ProducesValidationProblem()
            .Produces(StatusCodes.Status404NotFound).Produces(StatusCodes.Status409Conflict);
        return app;
    }

    // Đọc lịch hẹn theo mã và trả kết quả tìm thấy.
    private static async Task<IResult> GetByIdAsync(
        long id, BookingService service, ClaimsPrincipal user, CancellationToken ct)
        => ToHttpResult(await service.GetByIdAsync(id, Actor(user), ct), Results.Ok);

    // Đọc bộ lọc HTTP, chuyển trạng thái sang enum rồi yêu cầu trang lịch hẹn.
    private static async Task<IResult> GetPageAsync(DateOnly? date, string? status, long? customerId,
        string? contactPhone, string? cursor, int? pageSize, BookingService service, ClaimsPrincipal user,
        CancellationToken ct)
    {
        // Kiểm tra tên trạng thái trong query string.
        BookingStatus? bookingStatus = null;
        if (status is not null)
        {
            if (!Enum.TryParse<BookingStatus>(status, ignoreCase: true, out var parsed) || !Enum.IsDefined(parsed) ||
                !string.Equals(parsed.ToString(), status, StringComparison.OrdinalIgnoreCase))
            {
                return ApiProblems.Validation(new Dictionary<string, string[]>
                {
                    [nameof(status)] = ["Trạng thái lịch hẹn không hợp lệ."]
                });
            }

            bookingStatus = parsed;
        }

        // Chuyển bộ lọc đã đọc sang yêu cầu của tầng nghiệp vụ.
        var query = new BookingListQuery(date, bookingStatus, customerId, contactPhone, cursor, pageSize);
        return ToHttpResult(await service.GetPageAsync(query, Actor(user), ct), Results.Ok);
    }

    // Chuyển yêu cầu HTTP đến nghiệp vụ tạo lịch hẹn.
    private static async Task<IResult> CreateAsync(
        CreateBookingCommand command, BookingService service, ClaimsPrincipal user, CancellationToken ct)
        => ToHttpResult(await service.CreateAsync(command, Actor(user), ct),
            dto => Results.CreatedAtRoute("GetBookingById", new { id = dto.Id }, dto));

    // Đọc danh sách tùy chọn từ yêu cầu HTTP và gọi nghiệp vụ thay dịch vụ của lịch.
    private static async Task<IResult> ReplaceServicesAsync(
        long id, ReplaceBookingServicesCommand command, BookingService service, ClaimsPrincipal user, CancellationToken ct)
        => ToHttpResult(await service.ReplaceServicesAsync(id, command, Actor(user), ct), Results.Ok);

    // Chuyển yêu cầu HTTP đến nghiệp vụ cập nhật lịch hẹn.
    private static async Task<IResult> UpdateAsync(
        long id, UpdateBookingCommand command, BookingService service, ClaimsPrincipal user, CancellationToken ct)
        => ToHttpResult(await service.UpdateAsync(id, command, Actor(user), ct), Results.Ok);

    // Yêu cầu hủy lịch hẹn theo mã được gửi.
    private static async Task<IResult> CancelAsync(
        long id, BookingService service, ClaimsPrincipal user, CancellationToken ct)
        => ToHttpResult(await service.CancelAsync(id, Actor(user), ct), _ => Results.NoContent());

    // Đọc trạng thái xác nhận hoặc hoàn tất rồi gọi nghiệp vụ chuyển trạng thái.
    private static async Task<IResult> ChangeStatusAsync(
        long id, ChangeBookingStatusRequest request, BookingService service, ClaimsPrincipal user, CancellationToken ct)
    {
        // Đổi tên trạng thái HTTP sang trạng thái nghiệp vụ.
        var status = request.Status?.ToLowerInvariant() switch
        {
            "confirmed" => BookingStatus.CONFIRMED,
            "completed" => BookingStatus.COMPLETED,
            _ => (BookingStatus?)null
        };
        if (status is null)
        {
            return ApiProblems.Validation(new Dictionary<string, string[]>
            {
                ["status"] = ["Trạng thái phải là confirmed hoặc completed."]
            });
        }

        // Đóng gói trạng thái và các mốc thời gian để xử lý.
        var command = new ChangeBookingStatusCommand(status.Value);
        return ToHttpResult(await service.ChangeStatusAsync(id, command, Actor(user), ct), Results.Ok);
    }

    // Tạo thông tin người gọi từ vai trò và mã khách hàng trong tài khoản.
    private static BookingActor Actor(ClaimsPrincipal user)
        => new(user.HasFrontDeskRole(), user.GetCustomerId());

    // Chuyển trạng thái nghiệp vụ và dữ liệu đi kèm thành phản hồi HTTP.
    private static IResult ToHttpResult<T>(BookingResult<T> result, Func<T, IResult> onSuccess)
        => result.Status switch
        {
            BookingResultStatus.Success => onSuccess(result.Value!),
            BookingResultStatus.NotFound => ApiProblems.NotFound(result.Message),
            BookingResultStatus.ValidationFailed => ApiProblems.Validation(result.Errors!),
            BookingResultStatus.Conflict => ApiProblems.Conflict(result.Message),
            BookingResultStatus.Forbidden => ApiProblems.Forbidden(result.Message),
            _ => throw new InvalidOperationException("Unsupported booking result.")
        };
}
