using System.Text.Json;
using Exercise2Server.Models;

namespace Exercise2Server.Tools;

public static class SearchCustomersTool
{
    public static object GetDefinition()
    {
        return new
        {
            name = "search_customers",
            description = "Busca clientes por nombre parcial y/o país",
            inputSchema = new
            {
                type = "object",
                properties = new
                {
                    name = new
                    {
                        type = "string",
                        description = "Nombre parcial del cliente (case-insensitive)"
                    },
                    country = new
                    {
                        type = "string",
                        description = "País del cliente (exacto)"
                    }
                },
                required = new string[] { } // Ambos parámetros son opcionales
            }
        };
    }

    public static object Execute(Dictionary<string, JsonElement> arguments, List<Customer> customers)
    {
        var query = customers.AsEnumerable();

        // Filtrar por nombre si se proporciona
        if (arguments.TryGetValue("name", out var nameElement))
        {
            var name = nameElement.GetString();
            if (!string.IsNullOrEmpty(name))
            {
                query = query.Where(c => c.Name.Contains(name, StringComparison.OrdinalIgnoreCase));
            }
        }

        // Filtrar por país si se proporciona
        if (arguments.TryGetValue("country", out var countryElement))
        {
            var country = countryElement.GetString();
            if (!string.IsNullOrEmpty(country))
            {
                query = query.Where(c => c.Country.Equals(country, StringComparison.OrdinalIgnoreCase));
            }
        }

        var results = query.ToList();

        return new
        {
            content = new[]
            {
                new
                {
                    type = "text",
                    text = $"Se encontraron {results.Count} cliente(s):\n" +
                           JsonSerializer.Serialize(results, new JsonSerializerOptions { WriteIndented = true })
                }
            }
        };
    }
}