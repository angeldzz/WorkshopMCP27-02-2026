using Exercise3Server.Security;
using Exercise3Server.Models;

namespace Exercise3Server.Middleware;

public class RateLimitingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly RateLimitingService _rateLimitService;

    public RateLimitingMiddleware(RequestDelegate next, RateLimitingService rateLimitService)
    {
        _next = next;
        _rateLimitService = rateLimitService;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var user = context.Items["User"] as AuthenticatedUser;

        if (user == null)
        {
            // Sin autenticación, pasar al siguiente middleware
            await _next(context);
            return;
        }

        if (!_rateLimitService.IsAllowed(user))
        {
            context.Response.StatusCode = 429; // Too Many Requests
            await context.Response.WriteAsJsonAsync(new
            {
                jsonrpc = "2.0",
                error = new
                {
                    code = -32003,
                    message = "Rate limit exceeded",
                    data = new
                    {
                        userId = user.UserId,
                        limit = _rateLimitService.GetLimitInfo(user.UserId).Limit,
                        tier = user.Tier
                    }
                },
                id = (object?)null
            });
            return;
        }

        await _next(context);
    }
}