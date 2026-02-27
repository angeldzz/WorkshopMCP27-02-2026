using System.ComponentModel;
using System.Text.Json;
using Microsoft.Extensions.AI;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace Exercise5Agent;

/// <summary>
/// Adaptador que envuelve herramientas MCP en AIFunctions ejecutables
/// </summary>
public static class McpToolAdapter
{
    /// <summary>
    /// Convierte una lista de McpClientTool a AITool ejecutables
    /// </summary>
    public static List<AITool> ConvertToAITools(
        IList<McpClientTool> mcpTools,
        McpClient mcpClient,
        string serverName)
    {
        var aiTools = new List<AITool>();

        foreach (var mcpTool in mcpTools)
        {
            // Crear un wrapper ejecutable para cada herramienta MCP
            var wrappedTool = CreateExecutableToolWrapper(mcpTool, mcpClient, serverName);
            aiTools.Add(wrappedTool);

            Console.WriteLine($"   ✓ Registrando tool '{mcpTool.Name}' de {serverName}");
        }

        return aiTools;
    }

    /// <summary>
    /// Crea un AIFunction wrapper que ejecuta la herramienta MCP
    /// </summary>
    private static AIFunction CreateExecutableToolWrapper(
        McpClientTool mcpTool,
        McpClient mcpClient,
        string serverName)
    {
        var toolName = mcpTool.Name;
        var toolDescription = mcpTool.Description ?? "Herramienta MCP";

        // Crear el método que ejecutará la tool
        var method = new Func<string, Task<string>>(async (argsJson) =>
        {
            try
            {
                Console.WriteLine($"\n🔧 [{serverName}] Ejecutando '{toolName}'");
                Console.WriteLine($"   Argumentos JSON: {argsJson}\n\n");

                // Parsear argumentos JSON a diccionario
                IReadOnlyDictionary<string, object?>? arguments = null;

                if (!string.IsNullOrWhiteSpace(argsJson) && argsJson != "{}")
                {
                    var argsDict = JsonSerializer.Deserialize<Dictionary<string, object?>>(argsJson);
                    arguments = argsDict;
                }

                // Llamar al servidor MCP
                var result = await mcpClient.CallToolAsync(toolName, arguments);

                // Extraer contenido
                var content = ExtractContent(result);

                Console.WriteLine($"✅ [{serverName}] '{toolName}' completada");
                Console.WriteLine($"   Respuesta: {content}\n\n");

                return content;
            }
            catch (Exception ex)
            {
                var error = $"Error en {toolName}: {ex.Message}";
                Console.WriteLine($"❌ [{serverName}] {error}\n\n");
                return error;
            }
        });

        // Crear AIFunction con el método, nombre y descripción
        return AIFunctionFactory.Create(
            method,
            toolName,
            toolDescription);
    }

    /// <summary>
    /// Extrae el contenido de texto de la respuesta MCP
    /// </summary>
    private static string ExtractContent(CallToolResult result)
    {
        if (result.Content == null || result.Content.Count == 0)
        {
            return "No se recibió respuesta del servidor MCP";
        }

        var contents = new List<string>();

        foreach (var contentBlock in result.Content)
        {
            if (contentBlock.Type == "text")
            {
                contents.Add(contentBlock.ToString()!);
            }
            else if (contentBlock.Type == "image")
            {
                contents.Add("[Imagen recibida]");
            }
            else if (contentBlock.Type == "resource")
            {
                contents.Add($"[Recurso recibido]");
            }
        }

        return contents.Count > 0
            ? string.Join("\n", contents)
            : "Respuesta vacía del servidor MCP";
    }
}
