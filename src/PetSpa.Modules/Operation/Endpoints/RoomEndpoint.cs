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

namespace PetSpa.Modules.Operation.Endpoints
{
    internal static class RoomEndpoint
    {
        // Gắn các tuyến HTTP theo nhóm và khai báo quyền truy cập cho phòng dịch vụ.
        public static IEndpointRouteBuilder MapRoomEndpoint(this IEndpointRouteBuilder app)
        {
            var group = app.MapGroup("/api/room").WithTags("Room");

            // Đăng ký các tuyến xem, tạo và cập nhật phòng.
            group.MapGet("", GetRoomsAsync).WithName("GetRooms").RequireAuthorization(AuthorizationPolicies.FrontDesk);
            group.MapPost("", CreateRoomAsync).WithName("CreateRoom").RequireAuthorization(AuthorizationPolicies.Manager);
            group.MapPut("/{id:long}", UpdateRoomAsync).WithName("UpdateRoom").RequireAuthorization(AuthorizationPolicies.Manager);
            // Đăng ký các tuyến tra phòng trống và phòng không khả dụng.
            group.MapGet("/available", GetAvailableRoomsAsync).WithName("GetRoomsAvailable").RequireAuthorization(AuthorizationPolicies.FrontDesk);
            group.MapGet("/unavailable", GetUnavailableRoomsAsync).WithName("GetRoomsUnavailable").RequireAuthorization(AuthorizationPolicies.FrontDesk);

            return app;
        }

        // Đọc danh sách phòng dịch vụ.
        public async static Task<IResult> GetRoomsAsync(
            RoomService service,
            ClaimsPrincipal currentUser,
            CancellationToken ct)
        => (await service.GetAllRoom(currentUser, ct)).ToHttpResult();

        // Chuyển yêu cầu HTTP đến nghiệp vụ tạo phòng dịch vụ.
        public async static Task<IResult> CreateRoomAsync(
            CreateRoomRequest req,
            RoomService service,
            ClaimsPrincipal currentUser,
            CancellationToken ct)
        => (await service.CreateRoom(req, currentUser, ct)).ToHttpResult();

        // Chuyển yêu cầu HTTP đến nghiệp vụ cập nhật phòng dịch vụ.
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
