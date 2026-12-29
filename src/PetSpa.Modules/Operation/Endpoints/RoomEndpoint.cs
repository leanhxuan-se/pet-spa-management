// Đăng ký các tuyến HTTP và chính sách truy cập cho phòng dịch vụ.
using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using PetSpa.Modules.Operation.Application.Services;
using PetSpa.Modules.Operation.Endpoints.Requests;
using PetSpa.SharedKernel.Application.Authentication;
using PetSpa.SharedKernel.Http;
using PetSpa.Modules.Operation.Endpoints.Responses;

namespace PetSpa.Modules.Operation.Endpoints
{
    internal static class RoomEndpoint
    {
        // Gắn các tuyến HTTP theo nhóm và khai báo quyền truy cập cho phòng dịch vụ.
        public static IEndpointRouteBuilder MapRoomEndpoint(this IEndpointRouteBuilder app)
        {
            var group = app.MapGroup("/api/rooms").WithTags("Room");
            // Đăng ký các tuyến xem, tạo và cập nhật phòng.
            group.MapGet("", GetRoomsAsync).WithName("GetRooms").RequireAuthorization(AuthorizationPolicies.FrontDesk)
                .Produces<CursorPage<RoomResponse>>().ProducesValidationProblem();
            group.MapGet("/{id:long}", GetRoomAsync).WithName(GetRoomRoute).RequireAuthorization(AuthorizationPolicies.FrontDesk)
                .Produces<RoomResponse>().Produces(StatusCodes.Status404NotFound);
            group.MapPost("", CreateRoomAsync).WithName("CreateRoom").RequireAuthorization(AuthorizationPolicies.Manager)
                .Produces<RoomResponse>(StatusCodes.Status201Created).ProducesValidationProblem()
                .Produces(StatusCodes.Status409Conflict);
            group.MapPatch("/{id:long}", UpdateRoomAsync).WithName("UpdateRoom").RequireAuthorization(AuthorizationPolicies.Manager)
                .Produces<RoomResponse>().ProducesValidationProblem()
                .Produces(StatusCodes.Status404NotFound).Produces(StatusCodes.Status409Conflict);
            // Đăng ký các tuyến tra phòng trống và phòng không khả dụng.
            group.MapGet("/available", GetAvailableRoomsAsync).WithName("GetRoomsAvailable").RequireAuthorization(AuthorizationPolicies.FrontDesk)
                .Produces<List<RoomResponse>>();
            group.MapGet("/unavailable", GetUnavailableRoomsAsync).WithName("GetRoomsUnavailable").RequireAuthorization(AuthorizationPolicies.FrontDesk)
                .Produces<List<RoomResponse>>();
            return app;
        }

        private const string GetRoomRoute = "GetRoomById";

        // Đọc danh sách phòng dịch vụ.
        public async static Task<IResult> GetRoomsAsync(
            string? cursor,
            int? pageSize,
            RoomService service,
            ClaimsPrincipal currentUser,
            CancellationToken ct)
        {
            if (!CursorPaging.TryReadWindow(cursor, pageSize, out var window, out var errors))
                return ApiProblems.Validation(errors);

            return (await service.GetAllRoom(window, currentUser, ct)).ToHttpResult();
        }

        // Đọc một phòng dịch vụ theo mã.
        public async static Task<IResult> GetRoomAsync(
            long id,
            RoomService service,
            ClaimsPrincipal currentUser,
            CancellationToken ct)
        => (await service.GetRoom(id, currentUser, ct)).ToHttpResult();

        // Chuyển yêu cầu HTTP đến nghiệp vụ tạo phòng dịch vụ; 201 kèm Location tới GET /api/rooms/{id}.
        public async static Task<IResult> CreateRoomAsync(
            CreateRoomRequest req,
            RoomService service,
            ClaimsPrincipal currentUser,
            CancellationToken ct)
        => (await service.CreateRoom(req, currentUser, ct))
            .ToHttpResult(onCreated: room => Results.CreatedAtRoute(GetRoomRoute, new { id = room.Id }, room));

        // Cập nhật một phần phòng dịch vụ; trường không gửi giữ nguyên.
        public async static Task<IResult> UpdateRoomAsync(
            long id,
            UpdateRoomRequest req,
            RoomService service,
            ClaimsPrincipal currentUser,
            CancellationToken ct)
        => (await service.UpdateRoom(id, req, currentUser, ct)).ToHttpResult();

        // Tra phòng trống tại thời điểm hiện tại hoặc trong khoảng giờ yêu cầu.
        private static async Task<IResult> GetAvailableRoomsAsync(
            [FromQuery] DateTime? startTime,
            [FromQuery] DateTime? endTime,
            ClaimsPrincipal currentUser,
            RoomService service,
            CancellationToken ct)
        => (await service.GetAvailableRoomsAsync(startTime, endTime, currentUser, ct)).ToHttpResult();

        // Tra phòng không khả dụng tại thời điểm hiện tại hoặc trong khoảng giờ yêu cầu.
        private static async Task<IResult> GetUnavailableRoomsAsync(
            [FromQuery] DateTime? startTime,
            [FromQuery] DateTime? endTime,
            ClaimsPrincipal currentUser,
            RoomService service,
            CancellationToken ct)
        => (await service.GetUnavailableRoomsAsync(startTime, endTime, currentUser, ct)).ToHttpResult();
    }
}
