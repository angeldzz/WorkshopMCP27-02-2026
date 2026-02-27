using System.Text.Json;
using Exercise2Server.Models;

namespace Exercise2Server.Tools;

public static class CalculateMetricsTool
{
    public static object GetDefinition()
    {
        return new
        {
            name = "calculate_metrics",
            description = "Calcula métricas de negocio: total de ventas, promedio de pedido, productos más vendidos",
            inputSchema = new
            {
                type = "object",
                properties = new
                {
                    metricType = new
                    {
                        type = "string",
                        @enum = new[] { "sales", "average", "top_products" },
                        description = "Tipo de métrica: 'sales' (ventas totales), 'average' (promedio de pedido), 'top_products' (productos más vendidos)"
                    }
                },
                required = new[] { "metricType" }
            }
        };
    }

    public static object Execute(
        Dictionary<string, JsonElement> arguments,
        List<Order> orders,
        List<Product> products)
    {
        if (!arguments.TryGetValue("metricType", out var metricTypeElement))
        {
            throw new ArgumentException("El parámetro 'metricType' es requerido");
        }

        var metricType = metricTypeElement.GetString();
        string resultText;

        switch (metricType)
        {
            case "sales":
                var totalSales = orders.Sum(o => o.TotalAmount);
                resultText = $"Total de ventas: {totalSales:C}";
                break;

            case "average":
                var averageOrder = orders.Any() ? orders.Average(o => o.TotalAmount) : 0;
                resultText = $"Promedio de pedido: {averageOrder:C}";
                break;

            case "top_products":
                var topProducts = orders
                    .GroupBy(o => o.ProductId)
                    .Select(g => new
                    {
                        ProductId = g.Key,
                        ProductName = products.FirstOrDefault(p => p.Id == g.Key)?.Name ?? "Unknown",
                        TotalQuantity = g.Sum(o => o.Quantity),
                        TotalRevenue = g.Sum(o => o.TotalAmount)
                    })
                    .OrderByDescending(p => p.TotalRevenue)
                    .Take(5)
                    .ToList();

                resultText = "Top 5 productos más vendidos:\n" +
                             JsonSerializer.Serialize(topProducts, new JsonSerializerOptions { WriteIndented = true });
                break;

            default:
                throw new ArgumentException($"Tipo de métrica no válido: {metricType}");
        }

        return new
        {
            content = new[]
            {
                new
                {
                    type = "text",
                    text = resultText
                }
            }
        };
    }
}