using System.Text.Json;
using System.Linq;

namespace Exercise4Server.Models;

public class McpServerClient
{
    private readonly string _serverUrl;
    private readonly HttpClient _httpClient;

    public McpServerClient(string serverUrl)
    {
        _serverUrl = serverUrl;
        _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
    }

    public async Task<T?> CallToolAsync<T>(string toolName, object arguments)
    {
        var request = new
        {
            jsonrpc = "2.0",
            method = "tools/call",
            @params = new { name = toolName, arguments },
            id = Guid.NewGuid().ToString()
        };

        var json = JsonSerializer.Serialize(request);
        var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");

        try
        {
            var response = await _httpClient.PostAsync($"{_serverUrl}/mcp", content);
            response.EnsureSuccessStatusCode();

            var responseJson = await response.Content.ReadAsStringAsync();
            var jsonResponse = JsonSerializer.Deserialize<JsonElement>(responseJson);

            // Si tiene "error", lanzar excepción con el mensaje de error
            if (jsonResponse.TryGetProperty("error", out var errorProperty))
            {
                var errorMessage = errorProperty.TryGetProperty("message", out var msgProp)
                    ? msgProp.GetString()
                    : "Unknown error";
                throw new InvalidOperationException($"MCP Server error: {errorMessage}");
            }

            // Verificar si la respuesta tiene la propiedad "result"
            if (!jsonResponse.TryGetProperty("result", out var resultProperty))
            {
                throw new InvalidOperationException("MCP Server returned invalid response: missing 'result' property");
            }

            // El formato MCP estándar es: { result: { content: [ { type: "text", text: "..." } ] } }
            if (resultProperty.TryGetProperty("content", out var contentProperty) && contentProperty.ValueKind == JsonValueKind.Array)
            {
                // Extraer el "text" del primer elemento de content
                var firstContent = contentProperty.EnumerateArray().FirstOrDefault();
                if (firstContent.TryGetProperty("text", out var textProperty))
                {
                    var textValue = textProperty.GetString();
                    if (textValue != null)
                    {
                        return JsonSerializer.Deserialize<T>(textValue);
                    }
                }
            }

            // Fallback: intentar deserializar el result directamente
            return JsonSerializer.Deserialize<T>(resultProperty.GetRawText());
        }
        catch (HttpRequestException ex)
        {
            throw new InvalidOperationException($"Failed to connect to MCP server at {_serverUrl}: {ex.Message}", ex);
        }
        catch (TaskCanceledException ex)
        {
            throw new InvalidOperationException($"Request to MCP server at {_serverUrl} timed out", ex);
        }
    }
}
