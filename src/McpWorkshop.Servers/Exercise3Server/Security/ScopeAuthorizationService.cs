using Exercise3Server.Models;

namespace Exercise3Server.Security;

public class ScopeAuthorizationService
{
    public bool HasScope(AuthenticatedUser user, string requiredScope)
    {
        return user.Scopes.Contains(requiredScope, StringComparer.OrdinalIgnoreCase);
    }

    public bool HasAnyScope(AuthenticatedUser user, params string[] requiredScopes)
    {
        return requiredScopes.Any(scope => HasScope(user, scope));
    }

    public string GetRequiredScopeForMethod(string method)
    {
        return method switch
        {
            "initialize" => "",              // Público
            "resources/list" => "",          // Público
            "resources/read" => "read",      // Requiere read
            "tools/list" => "",              // Público
            "tools/call" => "write",         // Requiere write
            _ => "admin"                     // Otros requieren admin
        };
    }

    public bool IsAuthorized(AuthenticatedUser user, string method)
    {
        var requiredScope = GetRequiredScopeForMethod(method);

        if (string.IsNullOrEmpty(requiredScope))
        {
            return true; // Método público
        }

        return HasScope(user, requiredScope);
    }
}