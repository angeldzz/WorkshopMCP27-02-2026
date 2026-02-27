using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace Exercise5Agent;

/// <summary>
/// Helper para crear y gestionar clientes MCP que se conectan a servidores HTTP
/// </summary>
public static class McpClientHelper
{
    /// <summary>
    /// Crea un cliente MCP que se conecta a un servidor MCP sobre HTTP
    /// </summary>
    /// <param name="serverName">Nombre descriptivo del servidor</param>
    /// <param name="serverUrl">URL base del servidor MCP (ej: http://localhost:5010)</param>
    /// <returns>Cliente MCP configurado</returns>
    public static async Task<McpClient> CreateHttpClientAsync(string serverName, string serverUrl)
    {
        Console.WriteLine($"🔌 Conectando a {serverName} en {serverUrl}...");

        // Crear un cliente HTTP simple para el servidor MCP
        var httpClient = new HttpClient
        {
            BaseAddress = new Uri(serverUrl.TrimEnd('/')),
            Timeout = TimeSpan.FromSeconds(30)
        };

        // Usamos HttpClientTransport del SDK oficial
        var options = new HttpClientTransportOptions
        {
            Endpoint = new Uri(serverUrl.TrimEnd('/') + "/mcp")
        };

        var transport = new HttpClientTransport(options, httpClient);
        var client = await McpClient.CreateAsync(transport);

        Console.WriteLine($"✅ Conectado a {serverName}");
        return client;
    }

    /// <summary>
    /// Crea un cliente MCP que se conecta a un servidor local usando stdio
    /// </summary>
    /// <param name="serverName">Nombre del servidor</param>
    /// <param name="command">Comando para ejecutar (ej: "dotnet")</param>
    /// <param name="args">Argumentos del comando (ej: ["run", "--project", "path/to/server"])</param>
    /// <returns>Cliente MCP configurado</returns>
    public static async Task<McpClient> CreateStdioClientAsync(
        string serverName,
        string command,
        string[] args)
    {
        Console.WriteLine($"🔌 Iniciando servidor local {serverName}...");

        var transport = new StdioClientTransport(new()
        {
            Name = serverName,
            Command = command,
            Arguments = [.. args]
        });

        var client = await McpClient.CreateAsync(transport);

        Console.WriteLine($"✅ Servidor {serverName} iniciado");
        return client;
    }
}
