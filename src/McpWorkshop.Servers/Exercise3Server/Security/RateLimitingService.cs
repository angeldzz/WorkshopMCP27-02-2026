using System.Collections.Concurrent;
using Exercise3Server.Models;

namespace Exercise3Server.Security;

public class RateLimitingService
{
    private readonly ConcurrentDictionary<string, RateLimitInfo> _userLimits = new();

    public bool IsAllowed(AuthenticatedUser user)
    {
        var limit = user.Tier == "premium" ? 50 : 10;
        var userId = user.UserId;
        var now = DateTime.UtcNow;

        var limitInfo = _userLimits.GetOrAdd(userId, _ => new RateLimitInfo
        {
            RequestCount = 0,
            WindowStart = now,
            Limit = limit
        });

        // Resetear ventana si pasó 1 minuto
        if ((now - limitInfo.WindowStart).TotalMinutes >= 1)
        {
            limitInfo.RequestCount = 0;
            limitInfo.WindowStart = now;
        }

        // Verificar límite
        if (limitInfo.RequestCount >= limit)
        {
            return false;
        }

        limitInfo.RequestCount++;
        return true;
    }

    public RateLimitInfo GetLimitInfo(string userId)
    {
        return _userLimits.GetValueOrDefault(userId) ?? new RateLimitInfo { Limit = 10 };
    }
}