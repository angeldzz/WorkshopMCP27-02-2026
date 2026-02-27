namespace Exercise4Server.Models;

public record ParsedQuery(
    string Intent,
    Dictionary<string, string> Parameters,
    List<string> RequiredServers
);