using System.Text.RegularExpressions;

using Exercise4Server.Models;

namespace Exercise4Server.Parsers;

public static class SpanishQueryParser
{
    public static ParsedQuery Parse(string query)
    {
        query = query.ToLowerInvariant();

        // Intent: Nuevos clientes
        if (query.Contains("clientes nuevos") || query.Contains("nuevos clientes"))
        {
            var country = ExtractCountry(query);
            var city = ExtractCity(query);
            var since = ExtractDateRange(query) ?? DateTime.UtcNow.AddMonths(-1).ToString("yyyy-MM-dd");

            return new ParsedQuery(
                Intent: "new_customers",
                Parameters: new Dictionary<string, string>
                {
                    { "country", country ?? "España" },
                    { "city", city ?? "all" },
                    { "since", since }
                },
                RequiredServers: new List<string> { "sql" }
            );
        }

        // Intent: Carritos abandonados
        if (query.Contains("carrito") && (query.Contains("abandonado") || query.Contains("abandonaron")))
        {
            var hours = ExtractHours(query);
            var timeRange = hours > 0 ? $"{hours}h" : "24h";

            return new ParsedQuery(
                Intent: "abandoned_carts",
                Parameters: new Dictionary<string, string>
                {
                    { "timeRange", timeRange }
                },
                RequiredServers: new List<string> { "cosmos" }
            );
        }

        // Intent: Estado de pedido
        if (query.Contains("estado") && (query.Contains("pedido") || query.Contains("orden") || query.Contains("compra")))
        {
            var orderId = ExtractOrderId(query);

            return new ParsedQuery(
                Intent: "order_status",
                Parameters: new Dictionary<string, string>
                {
                    { "orderId", orderId ?? "0" }
                },
                RequiredServers: ["sql", "rest"]
            );
        }

        // Intent: Productos más vendidos
        if ((query.Contains("productos") || query.Contains("producto")) &&
            (query.Contains("más vendidos") || query.Contains("mas vendidos") || query.Contains("top") || query.Contains("mejores")))
        {
            var limit = ExtractLimit(query);

            return new ParsedQuery(
                Intent: "top_products",
                Parameters: new Dictionary<string, string>
                {
                    { "limit", limit.ToString() }
                },
                RequiredServers: new List<string> { "rest" }
            );
        }

        // Intent: Resumen de ventas
        if (query.Contains("resumen") || query.Contains("ventas"))
        {
            return new ParsedQuery(
                Intent: "sales_summary",
                Parameters: [],
                RequiredServers: ["sql", "rest"]
            );
        }

        // Default: Unknown intent
        return new ParsedQuery(
            Intent: "unknown",
            Parameters: [],
            RequiredServers: []
        );
    }

    private static string? ExtractCountry(string query)
    {
        var countries = new Dictionary<string, string>
        {
            { "españa", "España" },
            { "spain", "España" },
            { "méxico", "México" },
            { "mexico", "México" },
            { "argentina", "Argentina" },
            { "chile", "Chile" },
            { "colombia", "Colombia" },
            { "perú", "Perú" },
            { "peru", "Perú" }
        };

        foreach (var (key, value) in countries)
        {
            if (query.Contains(key))
            {
                return value;
            }
        }

        return null;
    }

    private static string? ExtractCity(string query)
    {
        var cities = new[] { "madrid", "barcelona", "valencia", "sevilla", "bilbao" };

        foreach (var city in cities)
        {
            if (query.Contains(city))
            {
                return char.ToUpper(city[0]) + city.Substring(1);
            }
        }

        return null;
    }

    private static int ExtractHours(string query)
    {
        // Buscar patrones como "últimas 24 horas", "últimas 72 horas", etc.
        var match = Regex.Match(query, @"últimas?\s+(\d+)\s+horas?");
        if (match.Success && int.TryParse(match.Groups[1].Value, out var hours))
        {
            return hours;
        }

        // Buscar patrones como "24h", "72h"
        match = Regex.Match(query, @"(\d+)h");
        if (match.Success && int.TryParse(match.Groups[1].Value, out hours))
        {
            return hours;
        }

        return 0; // No se encontró
    }

    private static string? ExtractOrderId(string query)
    {
        var match = Regex.Match(query, @"#?(\d+)");
        return match.Success ? match.Groups[1].Value : null;
    }

    private static string? ExtractDateRange(string query)
    {
        if (query.Contains("este mes"))
        {
            return new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1).ToString("yyyy-MM-dd");
        }

        if (query.Contains("esta semana"))
        {
            var startOfWeek = DateTime.UtcNow.AddDays(-(int)DateTime.UtcNow.DayOfWeek);
            return startOfWeek.ToString("yyyy-MM-dd");
        }

        return null;
    }

    private static int ExtractLimit(string query)
    {
        // Buscar patrones como "10 productos", "los 5 productos", "top 10"
        var match = Regex.Match(query, @"\b(\d+)\s+productos?|top\s+(\d+)|(\d+)\s+mejores");
        if (match.Success)
        {
            for (var i = 1; i <= match.Groups.Count; i++)
            {
                if (match.Groups[i].Success && int.TryParse(match.Groups[i].Value, out var limit))
                {
                    return limit;
                }
            }
        }

        return 10; // Default
    }
}