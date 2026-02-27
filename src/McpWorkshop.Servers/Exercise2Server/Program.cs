using System.Text.Json;
using Exercise2Server.Models;
using Exercise2Server.Tools;
using McpWorkshop.Shared.Logging;
using McpWorkshop.Shared.Mcp;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<IStructuredLogger, StructuredLogger>();
builder.Services.Configure<McpWorkshop.Shared.Configuration.WorkshopSettings>(options =>
{
    options.Server.Name = "Exercise2Server";
    options.Server.Version = "1.0.0";
    options.Server.ProtocolVersion = "2024-11-05";
    options.Server.Port = 5002;
});

var app = builder.Build();

// Variables para almacenar los datos cargados durante initialize
List<Customer>? customers = null;
List<Product>? products = null;
List<Order>? orders = null;

// Health check endpoint
app.MapGet("/", (IOptions<McpWorkshop.Shared.Configuration.WorkshopSettings> settings) => Results.Ok(new
{
    status = "healthy",
    server = settings.Value.Server.Name,
    version = settings.Value.Server.Version,
    timestamp = DateTime.UtcNow
}));

// Endpoint MCP
app.MapPost("/mcp", async (
    JsonRpcRequest request,
    IStructuredLogger logger,
    IOptions<McpWorkshop.Shared.Configuration.WorkshopSettings> settings) =>
{
    var requestId = request.Id?.ToString() ?? "unknown";

    IDictionary<string, object>? paramsDict = null;
    if (request.Params != null)
    {
        paramsDict = JsonSerializer.Deserialize<IDictionary<string, object>>(JsonSerializer.Serialize(request.Params));
    }

    logger.LogRequest(request.Method, requestId, paramsDict);

    try
    {
        var response = request.Method switch
        {
            "initialize" => HandleInitialize(request.Id, settings, ref customers, ref products, ref orders),
            "tools/list" => HandleToolsList(request.Id),
            "tools/call" => HandleToolsCall(request.Id, paramsDict, customers, products, orders),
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

app.Run("http://localhost:5002");

// Handlers
static JsonRpcResponse HandleInitialize(
    object? requestId,
    IOptions<McpWorkshop.Shared.Configuration.WorkshopSettings> settings,
    ref List<Customer>? customers,
    ref List<Product>? products,
    ref List<Order>? orders)
{
    // Cargar datos durante la inicialización
    customers = LoadData<Customer>("../../../data/customers.json");
    products = LoadData<Product>("../../../data/products.json");
    orders = LoadData<Order>("../../../data/orders.json");

    return new JsonRpcResponse
    {
        JsonRpc = "2.0",
        Result = new
        {
            protocolVersion = "2024-11-05",
            capabilities = new { tools = new { } },
            serverInfo = new
            {
                name = settings.Value.Server.Name,
                version = settings.Value.Server.Version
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
                SearchCustomersTool.GetDefinition(),
                GetOrderDetailsTool.GetDefinition(),
                CalculateMetricsTool.GetDefinition()
            }
        },
        Id = requestId
    };
}

static JsonRpcResponse HandleToolsCall(
    object? requestId,
    IDictionary<string, object>? parameters,
    List<Customer>? customers,
    List<Product>? products,
    List<Order>? orders)
{
    // Validar que los datos estén inicializados
    if (customers == null || products == null || orders == null)
    {
        throw new InvalidOperationException("Los datos no han sido inicializados. Debe llamar a 'initialize' primero.");
    }

    // Parsear el nombre de la herramienta
    string? toolName = null;
    if (parameters != null && parameters.TryGetValue("name", out var nameValue))
    {
        if (nameValue is JsonElement nameElement)
        {
            toolName = nameElement.GetString();
        }
        else if (nameValue is string strValue)
        {
            toolName = strValue;
        }
    }

    // Parsear los argumentos
    Dictionary<string, JsonElement> arguments;
    if (parameters != null && parameters.TryGetValue("arguments", out var argsValue))
    {
        string argumentsJson;
        if (argsValue is JsonElement argsElement)
        {
            argumentsJson = argsElement.GetRawText();
        }
        else
        {
            argumentsJson = JsonSerializer.Serialize(argsValue);
        }
        arguments = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(argumentsJson)
                    ?? new Dictionary<string, JsonElement>();
    }
    else
    {
        arguments = new Dictionary<string, JsonElement>();
    }

    var result = toolName switch
    {
        "search_customers" => SearchCustomersTool.Execute(arguments, customers),
        "get_order_details" => GetOrderDetailsTool.Execute(arguments, orders, customers, products),
        "calculate_metrics" => CalculateMetricsTool.Execute(arguments, orders, products),
        _ => throw new ArgumentException($"Unknown tool: {toolName}")
    };

    return new JsonRpcResponse
    {
        JsonRpc = "2.0",
        Result = result,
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

static List<T> LoadData<T>(string path)
{
    var json = File.ReadAllText(path);
    var options = new JsonSerializerOptions
    {
        PropertyNameCaseInsensitive = true
    };
    return JsonSerializer.Deserialize<List<T>>(json, options) ?? new List<T>();
}