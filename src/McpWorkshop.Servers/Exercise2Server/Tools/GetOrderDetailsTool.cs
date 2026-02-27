using System.Text.Json;
using Exercise2Server.Models;

namespace Exercise2Server.Tools;

public static class GetOrderDetailsTool
{
    public static object GetDefinition()
    {
        return new
        {
            name = "get_order_details",
            description = "Obtiene detalles completos de un pedido incluyendo cliente y producto",
            inputSchema = new
            {
                type = "object",
                properties = new
                {
                    orderId = new
                    {
                        type = "integer",
                        description = "ID del pedido a consultar"
                    }
                },
                required = new[] { "orderId" }
            }
        };
    }

    public static object Execute(
        Dictionary<string, JsonElement> arguments,
        List<Order> orders,
        List<Customer> customers,
        List<Product> products)
    {
        if (!arguments.TryGetValue("orderId", out var orderIdElement))
        {
            throw new ArgumentException("El parámetro 'orderId' es requerido");
        }

        var orderId = orderIdElement.GetInt32();
        var order = orders.FirstOrDefault(o => o.Id == orderId);

        if (order == null)
        {
            return new
            {
                content = new[]
                {
                    new
                    {
                        type = "text",
                        text = $"No se encontró el pedido con ID {orderId}"
                    }
                }
            };
        }

        var customer = customers.FirstOrDefault(c => c.Id == order.CustomerId);
        var product = products.FirstOrDefault(p => p.Id == order.ProductId);

        var details = new
        {
            order,
            customer = customer != null ? new { customer.Id, customer.Name, customer.Email, customer.Country } : null,
            product = product != null ? new { product.Id, product.Name, product.Price, product.Category } : null
        };

        return new
        {
            content = new[]
            {
                new
                {
                    type = "text",
                    text = $"Detalles del pedido #{orderId}:\n" +
                           JsonSerializer.Serialize(details, new JsonSerializerOptions { WriteIndented = true })
                }
            }
        };
    }
}