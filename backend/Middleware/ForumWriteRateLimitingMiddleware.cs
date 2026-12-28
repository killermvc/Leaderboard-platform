using System.Collections.Concurrent;
using System.Security.Claims;
using Leaderboard.Options;
using Microsoft.Extensions.Options;

namespace Leaderboard.Middleware;

public sealed class ForumWriteRateLimitingMiddleware(
    RequestDelegate next,
    IOptions<RateLimitOptions> options,
    ILogger<ForumWriteRateLimitingMiddleware> logger)
{
    private readonly RequestDelegate _next = next;
    private readonly ILogger<ForumWriteRateLimitingMiddleware> _logger = logger;
    private readonly ForumWriteRateLimitOptions _options = options.Value.ForumWrite;
    private readonly ConcurrentDictionary<string, ForumTokenBucket> _buckets = new();

    public async Task InvokeAsync(HttpContext context)
    {
        if (!IsForumWrite(context))
        {
            await _next(context);
            return;
        }

        string? actorId = context.User.FindFirstValue(ClaimTypes.Name);
        if (string.IsNullOrWhiteSpace(actorId))
        {
            await _next(context);
            return;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        ForumTokenBucket bucket = _buckets.GetOrAdd(
            actorId,
            _ => new ForumTokenBucket(_options.Capacity, now));

        if (!bucket.TryConsume(_options.Capacity, _options.RefillPerSecond, now, out TimeSpan retryAfter))
        {
            int retryAfterSeconds = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds));
            _logger.LogWarning(
                "Forum write rate limit exceeded for local user {UserId}.",
                actorId);
            context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
            context.Response.Headers.RetryAfter =
                retryAfterSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
            await context.Response.WriteAsJsonAsync(new
            {
                message = "Too many forum writes. Try again later.",
                retryAfterSeconds
            });
            return;
        }

        await _next(context);
        CleanupExpiredBuckets(now);
    }

    private static bool IsForumWrite(HttpContext context)
    {
        if (!HttpMethods.IsPost(context.Request.Method))
            return false;

        string path = context.Request.Path.Value ?? string.Empty;
        return System.Text.RegularExpressions.Regex.IsMatch(
            path,
            @"^/api/games/\d+/forum/posts(?:/\d+/(?:replies|report))?$",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    }

    private void CleanupExpiredBuckets(DateTimeOffset now)
    {
        TimeSpan ttl = TimeSpan.FromSeconds(Math.Max(1, _options.StateTtlSeconds));
        foreach (var entry in _buckets)
        {
            if (now - entry.Value.LastSeen > ttl)
                _buckets.TryRemove(entry.Key, out _);
        }
    }

    private sealed class ForumTokenBucket(int capacity, DateTimeOffset now)
    {
        private readonly object _gate = new();
        private double _tokens = capacity;
        private DateTimeOffset _lastRefill = now;

        public DateTimeOffset LastSeen { get; private set; } = now;

        public bool TryConsume(
            int capacity,
            double refillPerSecond,
            DateTimeOffset now,
            out TimeSpan retryAfter)
        {
            lock (_gate)
            {
                TimeSpan elapsed = now - _lastRefill;
                _tokens = Math.Min(
                    capacity,
                    _tokens + elapsed.TotalSeconds * refillPerSecond);
                _lastRefill = now;
                LastSeen = now;

                if (_tokens >= 1)
                {
                    _tokens--;
                    retryAfter = TimeSpan.Zero;
                    return true;
                }

                retryAfter = TimeSpan.FromSeconds((1 - _tokens) / Math.Max(refillPerSecond, 0.001));
                return false;
            }
        }
    }
}
