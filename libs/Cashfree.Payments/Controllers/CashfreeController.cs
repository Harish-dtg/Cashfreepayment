using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.Http;
using System.Text;
using System.Text.RegularExpressions;
using Cashfree.Payments.DTOs;
using Cashfree.Payments.Services;
using Microsoft.AspNetCore.Mvc;

namespace Cashfree.Payments.Controllers;

[ApiController]
[Route("api/payments/cashfree")]
public partial class CashfreeController(ICashfreePaymentService payments, ILogger<CashfreeController> logger) : ControllerBase
{
    [GeneratedRegex("^[A-Za-z0-9_-]{3,45}$")]
    private static partial Regex OrderIdPattern();

    /// <summary>Creates a Cashfree order and returns the payment session id for the JS checkout.</summary>
    [HttpPost("create-order")]
    [ProducesResponseType(typeof(CreatePaymentResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> CreateOrder([FromBody] CreatePaymentRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var result = await payments.CreateOrderAsync(request, cancellationToken);
            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new ProblemDetails { Title = "Invalid payment request", Detail = ex.Message });
        }
        catch (CashfreeApiException ex)
        {
            logger.LogWarning("Create order failed: {Message}", ex.Message);
            return GatewayProblem(ex);
        }
        catch (HttpRequestException)
        {
            logger.LogError("Could not reach the payment gateway while creating an order");
            return GatewayUnavailable();
        }
    }

    /// <summary>Returns the status verified directly with Cashfree. The frontend must use this, not its own redirect state.</summary>
    [HttpGet("status/{orderId}")]
    [ProducesResponseType(typeof(PaymentStatusResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetStatus(string orderId, CancellationToken cancellationToken)
    {
        if (!OrderIdPattern().IsMatch(orderId))
        {
            return BadRequest(new ProblemDetails { Title = "Invalid order id" });
        }

        try
        {
            var status = await payments.GetVerifiedStatusAsync(orderId, cancellationToken);
            return status is null ? NotFound() : Ok(status);
        }
        catch (CashfreeApiException ex)
        {
            logger.LogWarning("Status check failed: {Message}", ex.Message);
            return GatewayProblem(ex);
        }
        catch (HttpRequestException)
        {
            logger.LogError("Could not reach the payment gateway while checking status");
            return GatewayUnavailable();
        }
    }

    /// <summary>
    /// Receives Cashfree webhooks. Reads the raw body so the HMAC signature is checked against the exact bytes sent.
    /// This endpoint is intentionally anonymous; authenticity comes from the signature.
    /// </summary>
    [HttpPost("webhook")]
    public async Task<IActionResult> Webhook(CancellationToken cancellationToken)
    {
        Request.EnableBuffering();

        string rawBody;
        using (var reader = new StreamReader(
                   Request.Body,
                   new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
                   detectEncodingFromByteOrderMarks: false,
                   leaveOpen: true))
        {
            rawBody = await reader.ReadToEndAsync(cancellationToken);
        }
        Request.Body.Position = 0;

        var result = await payments.ProcessWebhookAsync(
            rawBody,
            Request.Headers["x-webhook-timestamp"].FirstOrDefault(),
            Request.Headers["x-webhook-signature"].FirstOrDefault(),
            cancellationToken);

        return result.Outcome switch
        {
            WebhookOutcome.InvalidSignature => Unauthorized(),
            _ => Ok(new { received = true, outcome = result.Outcome.ToString() }),
        };
    }

    private IActionResult GatewayProblem(CashfreeApiException ex) =>
        ex.StatusCode is 401 or 403
            ? StatusCode(StatusCodes.Status502BadGateway, new ProblemDetails
            {
                Title = "Payment gateway configuration error",
                Detail = ex.Message,
            })
            : StatusCode(StatusCodes.Status502BadGateway, new ProblemDetails
            {
                Title = "Payment gateway error",
                Detail = ex.Message,
            });

    private IActionResult GatewayUnavailable() =>
        StatusCode(StatusCodes.Status503ServiceUnavailable, new ProblemDetails
        {
            Title = "Payment gateway unavailable",
            Detail = "Could not reach the payment gateway. Please try again.",
        });
}
