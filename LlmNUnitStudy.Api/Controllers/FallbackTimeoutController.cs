using LlmNUnitStudy.Api.Gateways.Payments;
using LlmNUnitStudy.Api.Services.FallbackTimeout;
using Microsoft.AspNetCore.Mvc;

namespace LlmNUnitStudy.Api.Controllers;

[ApiController]
[Route("api/fallback-timeout")]
public class FallbackTimeoutController(IFallbackTimeoutService fallbackTimeoutService) : ControllerBase
{
    [HttpPost("payments")]
    public async Task<ActionResult<FallbackTimeoutResult>> Pay([FromBody] PaymentRequest request, CancellationToken cancellationToken)
    {
        var result = await fallbackTimeoutService.PayAsync(request, cancellationToken);
        return Ok(result);
    }
}
