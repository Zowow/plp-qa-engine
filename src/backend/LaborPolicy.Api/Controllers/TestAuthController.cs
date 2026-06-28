using LaborPolicy.Core.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LaborPolicy.Api.Controllers;

[ApiController]
[Route("api/test")]
public class TestAuthController : ControllerBase
{
    [HttpGet("auth")]
    [Authorize(Policy = "AllowAllAuthenticated")]
    public IActionResult GetAuthenticatedInfo()
    {
        var userId = User.FindFirst(CustomClaims.UserId)?.Value 
                     ?? User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        var role = User.FindFirst(CustomClaims.Role)?.Value;
        var scopes = User.FindAll(CustomClaims.DocumentScopeIds).Select(c => c.Value);

        return Ok(new
        {
            Message = "You are authenticated.",
            UserId = userId,
            Role = role,
            DocumentScopeIds = scopes
        });
    }

    [HttpGet("admin")]
    [Authorize(Policy = "RequireHRAdminOrSuperAdmin")]
    public IActionResult GetAdminOnlyData()
    {
        return Ok(new { Message = "You have HR Admin or Super Admin access." });
    }
}
