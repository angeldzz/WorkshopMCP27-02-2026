namespace Exercise3Server.Models;

public class AuthenticatedUser
{
    public string UserId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public List<string> Scopes { get; set; } = new();
    public string Tier { get; set; } = "base"; // "base" o "premium"
}