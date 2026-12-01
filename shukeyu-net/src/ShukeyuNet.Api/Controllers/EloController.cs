using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Dtos;
using ShukeyuNet.Api.Services;

namespace ShukeyuNet.Api.Controllers;

[ApiController]
[Route("elo")]
public sealed class EloController(EloService service) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet("rules")]
    public ApiResponse<EloRulesDto> Rules() => ApiResponse<EloRulesDto>.Ok(service.Rules());

    [AllowAnonymous]
    [HttpPost("simulate")]
    public ApiResponse<EloSimulateDto> Simulate([FromBody] EloSimulateRequest request) =>
        ApiResponse<EloSimulateDto>.Ok(service.Simulate(request));
}
