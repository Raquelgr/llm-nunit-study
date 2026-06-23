using LlmNUnitStudy.Api.Gateways.Notifications;
using LlmNUnitStudy.Api.Services.CircuitBreaker;
using Microsoft.AspNetCore.Mvc;

namespace LlmNUnitStudy.Api.Controllers;

[ApiController]
[Route("api/circuit-breaker")]
public class CircuitBreakerController(ICircuitBreakerService circuitBreakerService) : ControllerBase
{
    [HttpPost("notifications")]
    public async Task<ActionResult<CircuitBreakerResult>> Notify([FromBody] NotificationMessage message, CancellationToken cancellationToken)
    {
        var result = await circuitBreakerService.NotifyAsync(message, cancellationToken);
        return Ok(result);
    }

    [HttpGet("state")]
    public ActionResult<CircuitBreakerState> GetState()
    {
        return Ok(circuitBreakerService.CurrentState);
    }
}
