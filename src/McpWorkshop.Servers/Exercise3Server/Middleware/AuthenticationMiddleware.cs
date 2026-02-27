using Exercise3Server.Security;

namespace Exercise3Server.Middleware;

public class AuthenticationMiddleware
{
    private readonly RequestDelegate _next;
    private readonly JwtAuthenticationService _authService;

    public AuthenticationMiddleware(RequestDelegate next, JwtAuthenticationService authService)
    {
        _next = next;
        _authService = authService;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var authHeader = context.Request.Headers.Authorization.ToString();

        if (authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            var token = authHeader.Substring("Bearer ".Length).Trim();
            var user = _authService.ValidateToken(token);

            if (user != null)
            {
                context.Items["User"] = user;
            }
        }

        await _next(context);
    }
}