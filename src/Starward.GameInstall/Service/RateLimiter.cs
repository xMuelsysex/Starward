using System.Threading.RateLimiting;

namespace Starward.GameInstall.Service;

internal static class RateLimiter
{

    private static readonly Lock Sync = new();
    private static TokenBucketRateLimiter? _limiter;

    public static bool EnableLimit => _limiter is not null;

    public static int BytesPerSecond { get; private set; }


    public static int SetLimit(int bytesPerSec)
    {
        lock (Sync)
        {
            if (BytesPerSecond == bytesPerSec)
            {
                return BytesPerSecond;
            }
            var oldLimiter = _limiter;
            int rate = Math.Max(1, bytesPerSec / 10);
            _limiter = bytesPerSec <= 0 ? null : new TokenBucketRateLimiter(new TokenBucketRateLimiterOptions
            {
                AutoReplenishment = true,
                QueueLimit = int.MaxValue,
                TokenLimit = Math.Max(DownloadService.BUFFER_SIZE, rate),
                ReplenishmentPeriod = TimeSpan.FromMilliseconds(100),
                TokensPerPeriod = rate,
            });
            BytesPerSecond = Math.Max(0, bytesPerSec);
            oldLimiter?.Dispose();
            return BytesPerSecond;
        }
    }


    public static async ValueTask AcquireAsync(int bytes, CancellationToken cancellation = default)
    {
        while (true)
        {
            TokenBucketRateLimiter limiter;
            ValueTask<RateLimitLease> pending;
            lock (Sync)
            {
                if (_limiter is null)
                {
                    return;
                }
                limiter = _limiter;
                pending = limiter.AcquireAsync(bytes, cancellation);
            }
            using RateLimitLease lease = await pending.ConfigureAwait(false);
            if (lease.IsAcquired)
            {
                return;
            }
            if (ReferenceEquals(_limiter, limiter))
            {
                throw new InvalidOperationException("Rate limit acquire failed.");
            }
        }
    }

}