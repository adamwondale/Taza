namespace Taza.Api.Testing;

internal sealed class MutableTimeProvider : TimeProvider
{
    private const long SystemTime = -1;
    private long _utcTicks = SystemTime;

    public override DateTimeOffset GetUtcNow()
    {
        var ticks = Interlocked.Read(ref _utcTicks);
        return ticks == SystemTime ? System.GetUtcNow() : new DateTimeOffset(ticks, TimeSpan.Zero);
    }

    public void SetUtcNow(DateTimeOffset utcNow) => Interlocked.Exchange(ref _utcTicks, utcNow.UtcTicks);

    public void Reset() => Interlocked.Exchange(ref _utcTicks, SystemTime);
}
