using EWallet.Shared;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace EWallet.Identity;

internal sealed record SignUpResponse(string PhoneNumber);

/// <summary>POST /api/customers. Anyone may sign up. It doesn't log the customer in (PRD-007 AU-11).</summary>
internal static class SignUpEndpoint
{
    public static void Map(IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/api/customers", SignUpAsync).AllowAnonymous();

    private static async Task<IResult> SignUpAsync(SignUpRequest request, SignUp signUp, CancellationToken cancellationToken)
    {
        var errors = request.FindErrors();
        if (errors.Count > 0
            || PhoneNumber.Normalize(request.PhoneNumber) is not { } phoneNumber
            || request is not { NationalId: { } nationalId, Password: { } password })
        {
            return TypedResults.ValidationProblem(errors, extensions: [new("code", "invalid_input")]);
        }

        return await signUp.ExecuteAsync(phoneNumber, nationalId, password, cancellationToken) switch
        {
            SignUpResult.PhoneNumberUsed => Used("phone_number_used", "This phone number already has an account."),
            SignUpResult.NationalIdUsed => Used("national_id_used", "This national ID number already has an account."),
            _ => TypedResults.Ok(new SignUpResponse(phoneNumber)),
        };
    }

    private static IResult Used(string code, string title) =>
        TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: title, extensions: [new("code", code)]);
}
