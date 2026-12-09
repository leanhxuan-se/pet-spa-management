// Đăng ký các tuyến HTTP và chính sách truy cập cho thú cưng.
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using PetSpa.Modules.Customer.Application.Abstractions;
using PetSpa.Modules.Customer.Endpoints.Requests;
using PetSpa.Modules.Customer.Endpoints.Responses;
using PetSpa.SharedKernel.Application.Abstractions;
using PetSpa.SharedKernel.Application.Authentication;
using PetSpa.SharedKernel.Http;

namespace PetSpa.Modules.Customer.Endpoints;

public static class PetEndpoints
{
    // Đăng ký các tuyến hồ sơ và ghi chú thú cưng theo quyền truy cập.
    public static IEndpointRouteBuilder MapPetEndpoint(this IEndpointRouteBuilder app)
    {
        // Nhóm tuyến đọc danh sách và tạo thú cưng theo mã khách hàng.
        var customerPets = app.MapGroup("/api/customers/{customerId:long}/pets").WithTags("Pets")
            .RequireAuthorization(AuthorizationPolicies.AuthenticatedAccount);
        customerPets.MapGet("/", GetAllPetsAsync).WithName("GetAllPets")
            .Produces<List<PetResponse>>()
            .Produces(StatusCodes.Status404NotFound);
        customerPets.MapPost("/", CreatePetAsync).WithName("CreatePet")
            .WithValidation<CreatePetRequest>(StatusCodes.Status422UnprocessableEntity)
            .RequireAuthorization(AuthorizationPolicies.CustomerManagement)
            .Produces<PetResponse>(StatusCodes.Status201Created)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status422UnprocessableEntity);

        // Nhóm tuyến đọc và cập nhật một phần hồ sơ thú cưng; specialNote chỉ lễ tân được gửi (BR-CUS-08).
        var group = app.MapGroup("/api/pets").WithTags("Pets")
            .RequireAuthorization(AuthorizationPolicies.AuthenticatedAccount);
        group.MapGet("/{id:long}", GetPetByIdAsync).WithName("GetPet")
            .Produces<PetResponse>()
            .Produces(StatusCodes.Status404NotFound);
        group.MapPatch("/{id:long}", UpdatePetAsync).WithName("UpdatePet")
            .WithValidation<UpdatePetRequest>()
            .RequireAuthorization(AuthorizationPolicies.CustomerManagement)
            .Produces<PetResponse>()
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);

        return app;
    }

    // Đọc thú cưng và kiểm tra người gọi có quyền quản lý hoặc là chủ nuôi.
    private static async Task<IResult> GetPetByIdAsync(
        long id,
        ClaimsPrincipal currentUser,
        IAuthorizationService authorization,
        IPetServices petServices,
        CancellationToken ct)
    {
        // Xác định quyền quản lý và mã khách hàng của người gọi.
        var owner = currentUser.GetCustomerId();
        var canManage = (await authorization.AuthorizeAsync(currentUser, AuthorizationPolicies.CustomerManagement)).Succeeded;
        if (!canManage && owner is null)
            return ApiProblems.Forbidden("Bạn không có quyền xem thú cưng này.");

        // Đọc hồ sơ rồi đối chiếu mã chủ nuôi nếu người gọi không có quyền quản lý.
        var pet = await petServices.GetByIdAsync(id, ct);
        if (pet.Status == ResultStatus.NotFound)
            return pet.ToHttpResult();

        if (pet.Value is null || (!canManage && owner != pet.Value.CustomerId))
            return ApiProblems.NotFound("Không tìm thấy thú cưng.");

        return pet.ToHttpResult();
    }

    // Kiểm tra quyền và trả danh sách thú cưng của khách hàng.
    private static async Task<IResult> GetAllPetsAsync(
        long customerId,
        ClaimsPrincipal currentUser,
        IAuthorizationService authorization,
        IPetServices petServices,
        CancellationToken ct)
    {
        if (currentUser.GetCustomerId() != customerId &&
            !(await authorization.AuthorizeAsync(currentUser, AuthorizationPolicies.CustomerManagement)).Succeeded)
        {
            return ApiProblems.Forbidden("Bạn chỉ được xem thú cưng của chính mình.");
        }

        return (await petServices.GetAllByIdAsync(customerId, ct)).ToHttpResult();
    }

    // Tạo thú cưng cho khách hàng ở đường dẫn.
    private static async Task<IResult> CreatePetAsync(
        long customerId,
        CreatePetRequest req,
        ClaimsPrincipal currentUser,
        IPetServices petServices,
        CancellationToken ct)
    {
        if (req.HasSpecialNote && !currentUser.IsReceptionist())
            return SpecialNoteForbidden();

        return (await petServices.CreateAsync(customerId, req, ct)).ToHttpResult(onSuccess: pet =>
            Results.CreatedAtRoute("GetPet", new { id = pet.Id }, pet));
    }

    // Chuyển yêu cầu cập nhật thú cưng sang nghiệp vụ và trả kết quả HTTP.
    private static async Task<IResult> UpdatePetAsync(
        long id,
        UpdatePetRequest req,
        ClaimsPrincipal currentUser,
        IPetServices petServices,
        CancellationToken ct)
    {
        if (req.HasSpecialNote && !currentUser.IsReceptionist())
            return SpecialNoteForbidden();

        return (await petServices.UpdateAsync(id, req, ct)).ToHttpResult();
    }

    // Chỉ lễ tân được ghi specialNote trên mọi đường tạo hoặc sửa; từ chối trước khi lưu bất kỳ trường nào (BR-CUS-08).
    private static IResult SpecialNoteForbidden()
        => ApiProblems.Forbidden("Chỉ lễ tân được ghi ghi chú đặc biệt của thú cưng.");
}
