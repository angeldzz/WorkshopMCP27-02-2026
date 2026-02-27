using System.Collections.Concurrent;
using System.Text.Json;

using Exercise4Server.Models;
using Exercise4Server.Parsers;

namespace Exercise4Server.Orchestration;

public class OrchestratorService
{
    private readonly Dictionary<string, McpServerClient> servers;

    private readonly ConcurrentDictionary<string, (object Result, DateTime CachedAt)> cache;

    private readonly TimeSpan cacheTtl = TimeSpan.FromMinutes(5);

    public OrchestratorService()
    {
        servers = new Dictionary<string, McpServerClient>
        {
            { "sql", new McpServerClient("http://localhost:5010") },
            { "cosmos", new McpServerClient("http://localhost:5011") },
            { "rest", new McpServerClient("http://localhost:5012") }
        };

        cache = new ConcurrentDictionary<string, (object, DateTime)>();
    }

    public async Task<string> ProcessQueryAsync(string userQuery)
    {
        // 1. Parse query
        var parsedQuery = SpanishQueryParser.Parse(userQuery);

        if (parsedQuery.Intent == "unknown")
        {
            return "Lo siento, no entendí la pregunta. ¿Puedes reformularla?";
        }

        // 2. Check cache
        var cacheKey = $"{parsedQuery.Intent}:{string.Join(",", parsedQuery.Parameters.Select(p => $"{p.Key}={p.Value}"))}";
        if (cache.TryGetValue(cacheKey, out var cached))
        {
            if (DateTime.UtcNow - cached.CachedAt < cacheTtl)
            {
                return $"[CACHE] {FormatResult(parsedQuery.Intent, cached.Result)}";
            }

            cache.TryRemove(cacheKey, out _);
        }

        // 3. Execute based on intent
        try
        {
            var result = parsedQuery.Intent switch
            {
                "new_customers" => await ExecuteNewCustomersAsync(parsedQuery.Parameters),
                "abandoned_carts" => await ExecuteAbandonedCartsAsync(parsedQuery.Parameters),
                "order_status" => await ExecuteOrderStatusAsync(parsedQuery.Parameters),
                "top_products" => await ExecuteTopProductsAsync(parsedQuery.Parameters),
                "sales_summary" => await ExecuteSalesSummaryAsync(),
                _ => "Intent no implementado"
            };

            // 4. Cache result
            cache[cacheKey] = (result, DateTime.UtcNow);

            // 5. Format and return
            return FormatResult(parsedQuery.Intent, result);
        }
        catch (InvalidOperationException ex)
        {
            return $"❌ Error al ejecutar la consulta: {ex.Message}. Verifica que los servidores MCP estén corriendo.";
        }
        catch (Exception ex)
        {
            return $"❌ Error inesperado: {ex.Message}";
        }
    }

    private async Task<object> ExecuteNewCustomersAsync(Dictionary<string, string> parameters)
    {
        // Single server: SQL - usa query_customers_by_country
        var sqlClient = servers["sql"];
        var country = parameters.GetValueOrDefault("country", "España");
        var city = parameters.GetValueOrDefault("city", "all");

        var result = await sqlClient.CallToolAsync<dynamic>("query_customers_by_country", new
        {
            country = country,
            city = city != "all" ? city : null
        });
        return result ?? "No data";
    }

    private async Task<object> ExecuteAbandonedCartsAsync(Dictionary<string, string> parameters)
    {
        // Single server: Cosmos - usa get_abandoned_carts
        var cosmosClient = servers["cosmos"];

        // Extraer horas del parámetro timeRange (formato: "24h", "72h", etc.)
        var timeRange = parameters.GetValueOrDefault("timeRange", "24h");
        var hours = 24; // Default

        if (timeRange.EndsWith('h') && int.TryParse(timeRange.TrimEnd('h'), out var parsedHours))
        {
            hours = parsedHours;
        }

        var result = await cosmosClient.CallToolAsync<dynamic>("get_abandoned_carts", new
        {
            hours = hours
        });

        return result ?? "No data";
    }

    private async Task<object> ExecuteOrderStatusAsync(Dictionary<string, string> parameters)
    {
        // Sequential: SQL first, then REST with results
        var sqlClient = servers["sql"];
        var restClient = servers["rest"];

        var orderResponse = await sqlClient.CallToolAsync<JsonElement>("get_order_details", new
        {
            orderId = int.Parse(parameters["orderId"])
        });

        // Check if order was found
        if (!orderResponse.TryGetProperty("found", out var foundProp) || !foundProp.GetBoolean())
        {
            return "Pedido no encontrado";
        }

        var order = orderResponse.GetProperty("order");

        // Use order info to query REST
        var inventory = await restClient.CallToolAsync<dynamic>("check_inventory", new
        {
            productId = order.GetProperty("productId").GetInt32()
        });

        var shipping = await restClient.CallToolAsync<dynamic>("get_shipping_status", new
        {
            orderId = int.Parse(parameters["orderId"])
        });

        return new
        {
            order = JsonSerializer.Deserialize<object>(order.GetRawText()),
            inventory,
            shipping
        };
    }

    private async Task<object> ExecuteTopProductsAsync(Dictionary<string, string> parameters)
    {
        // Single server: REST - usa get_top_products
        var restClient = servers["rest"];
        var limit = int.Parse(parameters.GetValueOrDefault("limit", "10"));

        var result = await restClient.CallToolAsync<dynamic>("get_top_products", new
        {
            limit = limit
        });
        return result ?? "No data";
    }

    private async Task<object> ExecuteSalesSummaryAsync()
    {
        // Parallel: SQL + REST simultaneously
        var sqlClient = servers["sql"];
        var restClient = servers["rest"];

        var salesTask = sqlClient.CallToolAsync<dynamic>("get_sales_summary", new
        {
            // Opcional: startDate, endDate, status
        });

        var topProductsTask = restClient.CallToolAsync<dynamic>("get_top_products", new
        {
            limit = 5
        });

        await Task.WhenAll(salesTask, topProductsTask);

        return new
        {
            sales = salesTask.Result,
            topProducts = topProductsTask.Result
        };
    }

    private static string FormatResult(string intent, object result)
    {
        return intent switch
        {
            "new_customers" => $"Clientes nuevos: {result}",
            "abandoned_carts" => $"Carritos abandonados: {result}",
            "order_status" => $"Estado del pedido: {result}",
            "top_products" => $"Productos más vendidos: {result}",
            "sales_summary" => $"Resumen de ventas: {result}",
            _ => result.ToString() ?? "Sin resultado"
        };
    }
}