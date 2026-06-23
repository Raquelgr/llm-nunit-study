using LlmNUnitStudy.Api.Services.Retry;
using Microsoft.AspNetCore.Mvc;

namespace LlmNUnitStudy.Api.Controllers;

[ApiController]
[Route("api/retry")]
public class RetryController(IRetryService retryService) : ControllerBase
{
    [HttpGet("orders/{orderId}")]
    public async Task<ActionResult<RetryResult>> FetchOrder(string orderId, CancellationToken cancellationToken)
    {
        var result = await retryService.FetchOrderAsync(orderId, cancellationToken);
        return Ok(result);
    }
}
