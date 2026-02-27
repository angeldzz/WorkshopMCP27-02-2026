using Exercise4Server.Models;
using Exercise4Server.Orchestration;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<OrchestratorService>();

var app = builder.Build();

app.MapPost("/query", async (QueryRequest request, OrchestratorService orchestrator) =>
{
    var result = await orchestrator.ProcessQueryAsync(request.Query);
    return Results.Ok(new { answer = result });
});

Console.WriteLine("✅ Orquestador MCP ejecutándose en http://localhost:5004/query");
Console.WriteLine("📋 Intenciones soportadas:");
Console.WriteLine("  - new_customers: '¿Cuántos clientes nuevos hay en España?'");
Console.WriteLine("  - abandoned_carts: '¿Usuarios con carrito abandonado últimas 24 horas?'");
Console.WriteLine("  - order_status: '¿Estado del pedido 1001?'");
Console.WriteLine("  - sales_summary: 'Resumen de ventas de esta semana'");
Console.WriteLine("  - top_products: 'Top 10 productos más vendidos'");
Console.WriteLine("\n🔧 Servidores MCP requeridos:");
Console.WriteLine("  - SqlMcpServer (http://localhost:5010)");
Console.WriteLine("  - CosmosMcpServer (http://localhost:5011)");
Console.WriteLine("  - RestApiMcpServer (http://localhost:5012) \n");

await app.RunAsync("http://localhost:5004");
