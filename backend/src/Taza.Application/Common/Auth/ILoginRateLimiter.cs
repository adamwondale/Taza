namespace Taza.Application.Common.Auth;

public interface ILoginRateLimiter
{
    bool IsLimited(string userName);

    int? TryGetRetryAfterSeconds(string userName);

    void RecordFailure(string userName);

    void Reset(string userName);

    void ClearAll();
}
