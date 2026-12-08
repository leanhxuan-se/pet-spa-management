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

        // Nhóm tuyến đọc, sửa hồ sơ và sửa riêng ghi chú theo mã thú cưng.
        var group = app.MapGroup("/api/pets").WithTags("Pets")
            .RequireAuthorization(AuthorizationPolicies.AuthenticatedAccount);
        group.MapGet("/{id:long}", GetPetByIdAsync).WithName("GetPet")
            .Produces<PetResponse>()
            .Produces(StatusCodes.Status404NotFound);
        group.MapPut("/{id:long}", UpdatePetAsync).WithName("UpdatePet")
            .WithValidation<UpdatePetRequest>()
            .RequireAuthorization(AuthorizationPolicies.CustomerManagement)
            .Produces<PetResponse>(StatusCodes.Status201Created)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status403Forbidden)
            .ProducesValidationProblem()
            .Produces(StatusCodes.Status404NotFound);
        group.MapPut("/{id:long}/special-note", UpdatePetSpecialNoteAsync).WithName("UpdatePetSpecialNote")
            .WithValidation<UpdatePetSpecialNoteRequest>()
            .RequireAuthorization(AuthorizationPolicies.Receptionist)
            .Produces<PetResponse>()
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status422UnprocessableEntity);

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

        if (pet.Value is null || (!canManage && owner != pet.Value.CustomersId))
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

    // Kiểm tra mã khách hàng trên URL khớp với nội dung trước khi tạo thú cưng.
    private static async Task<IResult> CreatePetAsync(
        long customerId,
        CreatePetRequest req,
        ClaimsPrincipal currentUser,
        IPetServices petServices,
        CancellationToken ct)
    {
        if (req.HasSpecialNote && !currentUser.IsReceptionist())
            return SpecialNoteForbidden();

        if (req.CustomersId != customerId)
            return ApiProblems.Validation(new Dictionary<string, string[]>
            {
                ["customersId"] = ["ID khách hàng trong URL và body phải giống nhau"]
            });

        return (await petServices.CreateAsync(req, ct)).ToHttpResult(onSuccess: pet =>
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

        // Giữ mã 201 hiện có của tuyến cập nhật để không đổi hợp đồng với client.
        return (await petServices.UpdateAsync(id, req, ct)).ToHttpResult(onSuccess: pet =>
            Results.CreatedAtRoute("GetPet", new { id = pet.Id }, pet));
    }

    // Chuyển ghi chú đặc biệt sang yêu cầu cập nhật hồ sơ thú cưng.
    private static async Task<IResult> UpdatePetSpecialNoteAsync(
        long id,
        UpdatePetSpecialNoteRequest req,
        IPetServices petServices,
        CancellationToken ct)
        => (await petServices.UpdateAsync(id, new UpdatePetRequest { SpecialNote = req.SpecialNote }, ct)).ToHttpResult();

    // Chỉ lễ tân được ghi specialNote trên mọi đường tạo hoặc sửa; từ chối trước khi lưu bất kỳ trường nào (BR-CUS-08).
    private static IResult SpecialNoteForbidden()
        => ApiProblems.Forbidden("Chỉ lễ tân được ghi ghi chú đặc biệt của thú cưng.");
}
