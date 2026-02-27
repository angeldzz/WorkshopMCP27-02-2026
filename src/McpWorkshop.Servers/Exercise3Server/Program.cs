using System.Text.Json;
using Exercise3Server.Models;
using Exercise3Server.Middleware;
using Exercise3Server.Security;
using McpWorkshop.Shared.Logging;
using McpWorkshop.Shared.Mcp;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

// Servicios
builder.Services.AddSingleton<IStructuredLogger, StructuredLogger>();
builder.Services.AddSingleton<JwtAuthenticationService>();
builder.Services.AddSingleton<ScopeAuthorizationService>();
builder.Services.AddSingleton<RateLimitingService>();

builder.Services.Configure<McpWorkshop.Shared.Configuration.WorkshopSettings>(options =>
{
    options.Server.Name = "Exercise3Server";
    options.Server.Version = "1.0.0";
    options.Server.ProtocolVersion = "2024-11-05";
    options.Server.Port = 5003;
});

var app = builder.Build();

// Middlewares de seguridad
app.UseMiddleware<AuthenticationMiddleware>();
app.UseMiddleware<RateLimitingMiddleware>();

// Health check endpoint
app.MapGet("/", (IOptions<McpWorkshop.Shared.Configuration.WorkshopSettings> settings) => Results.Ok(new
{
    status = "healthy",
    server = settings.Value.Server.Name,
    version = settings.Value.Server.Version,
    timestamp = DateTime.UtcNow
}));

// Endpoint para generar tokens (solo para testing)
app.MapPost("/auth/token", (
    [FromBody] TokenRequest request,
    JwtAuthenticationService authService) =>
{
    var token = authService.GenerateToken(
        request.UserId,
        request.Name,
        request.Scopes,
        request.Tier,
        60
    );

    return Results.Ok(new { token });
});

// Endpoint MCP
app.MapPost("/mcp", async (
    HttpContext httpContext,
    JsonRpcRequest request,
    IStructuredLogger logger,
    ScopeAuthorizationService authz,
    IOptions<McpWorkshop.Shared.Configuration.WorkshopSettings> settings) =>
{
    var requestId = request.Id?.ToString() ?? "unknown";
    var user = httpContext.Items["User"] as AuthenticatedUser;

    logger.LogRequest(request.Method, requestId, new Dictionary<string, object>
    {
        ["method"] = request.Method,
        ["userId"] = user?.UserId ?? "anonymous",
        ["scopes"] = user?.Scopes ?? new List<string>()
    });

    try
    {
        // Verificar autorización para métodos que requieren autenticación
        var requiredScope = authz.GetRequiredScopeForMethod(request.Method);

        // Si el método requiere scope y no hay usuario autenticado, denegar acceso
        if (!string.IsNullOrEmpty(requiredScope) && user == null)
        {
            logger.LogError(request.Method, requestId, new Exception("Authentication required"));
            return Results.Ok(CreateErrorResponse(-32004, "Authentication required", new
            {
                requiredScope = requiredScope,
                message = "Este método requiere autenticación"
            }, request.Id));
        }

        // Si hay usuario autenticado, verificar autorización
        if (user != null && !authz.IsAuthorized(user, request.Method))
        {
            logger.LogError(request.Method, requestId, new Exception("Unauthorized"));
            return Results.Ok(CreateErrorResponse(-32004, "Insufficient permissions", new
            {
                requiredScope = requiredScope,
                userScopes = user.Scopes,
                message = $"Requiere scope '{requiredScope}' pero solo tienes: {string.Join(", ", user.Scopes)}"
            }, request.Id));
        }

        var response = request.Method switch
        {
            "initialize" => HandleInitialize(request.Id, settings),
            "resources/list" => HandleResourcesList(request.Id),
            "resources/read" => HandleResourcesRead(request.Id, user, authz),
            "tools/list" => HandleToolsList(request.Id),
            "tools/call" => HandleToolsCall(request.Id, user, authz),
            _ => CreateErrorResponse(-32601, "Method not found", null, request.Id)
        };

        logger.LogResponse(request.Method, requestId, 200, 0);
        return Results.Ok(response);
    }
    catch (Exception ex)
    {
        logger.LogError(request.Method, requestId, ex);
        return Results.Ok(CreateErrorResponse(-32603, "Internal error", ex.Message, request.Id));
    }
});

app.Run("http://localhost:5003");

// Handlers
static JsonRpcResponse HandleInitialize(object? requestId, IOptions<McpWorkshop.Shared.Configuration.WorkshopSettings> settings)
{
    return new JsonRpcResponse
    {
        JsonRpc = "2.0",
        Result = new
        {
            protocolVersion = "2024-11-05",
            capabilities = new { resources = new { }, tools = new { } },
            serverInfo = new
            {
                name = settings.Value.Server.Name,
                version = settings.Value.Server.Version
            }
        },
        Id = requestId
    };
}

static JsonRpcResponse HandleResourcesList(object? requestId)
{
    return new JsonRpcResponse
    {
        JsonRpc = "2.0",
        Result = new
        {
            resources = new[]
            {
                new { uri = "mcp://secure-data", name = "Secure Data", description = "Datos sensibles del sistema (lectura requiere scope 'read')", mimeType = "application/json" }
            }
        },
        Id = requestId
    };
}

static JsonRpcResponse HandleResourcesRead(object? requestId, AuthenticatedUser? user, ScopeAuthorizationService authz)
{
    return new JsonRpcResponse
    {
        JsonRpc = "2.0",
        Result = new
        {
            contents = new[]
            {
                new
                {
                    uri = "mcp://secure-data",
                    mimeType = "application/json",
                    text = JsonSerializer.Serialize(new { message = "Datos sensibles", user = user?.Name ?? "Unknown" }, new JsonSerializerOptions { WriteIndented = true })
                }
            }
        },
        Id = requestId
    };
}

static JsonRpcResponse HandleToolsList(object? requestId)
{
    return new JsonRpcResponse
    {
        JsonRpc = "2.0",
        Result = new
        {
            tools = new[]
            {
                new
                {
                    name = "secure_action",
                    description = "Ejecuta una acción protegida en el sistema (ejecución requiere scope 'write')",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new { action = new { type = "string" } },
                        required = new[] { "action" }
                    }
                }
            }
        },
        Id = requestId
    };
}

static JsonRpcResponse HandleToolsCall(object? requestId, AuthenticatedUser? user, ScopeAuthorizationService authz)
{
    return new JsonRpcResponse
    {
        JsonRpc = "2.0",
        Result = new
        {
            content = new[]
            {
                new
                {
                    type = "text",
                    text = $"Acción ejecutada por {user?.Name ?? "Unknown"} (scopes: {string.Join(", ", user?.Scopes ?? new List<string>())})"
                }
            }
        },
        Id = requestId
    };
}

static JsonRpcResponse CreateErrorResponse(int code, string message, object? data, object? id)
{
    return new JsonRpcResponse
    {
        JsonRpc = "2.0",
        Error = new JsonRpcError { Code = code, Message = message, Data = data },
        Id = id
    };
}

record TokenRequest(string UserId, string Name, List<string> Scopes, string Tier);