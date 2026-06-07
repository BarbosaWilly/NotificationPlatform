using Polly;
using Polly.CircuitBreaker;
using Polly.Retry;
using Polly.Timeout;

namespace Notification.Infrastructure.Resilience;

/// <summary>
/// Standard Polly v8 pipeline used by outbound HTTP calls to channel
/// providers. Applies rate-limited retries, a per-request timeout,
/// and a circuit breaker that opens when a provider starts
/// misbehaving. Wired through the IHttpClientBuilder.AddResilienceHandler
/// API in <see cref="Microsoft.Extensions.Http.Resilience"/>.
/// </summary>
public static class HttpResiliencePolicies
{
    public const string ChannelProvider = "ChannelProvider";

    public static ResiliencePipelineBuilder<HttpResponseMessage> AddChannelProviderDefaults(
        this ResiliencePipelineBuilder<HttpResponseMessage> builder)
    {
        return builder
            .AddRetry(new RetryStrategyOptions<HttpResponseMessage>
            {
                MaxRetryAttempts = 3,
                BackoffType = DelayBackoffType.Exponential,
                UseJitter = true,
                Delay = TimeSpan.FromMilliseconds(500),
                ShouldHandle = new PredicateBuilder<HttpResponseMessage>()
                    .Handle<HttpRequestException>()
                    .HandleResult(r => (int)r.StatusCode >= 500)
            })
            .AddCircuitBreaker(new CircuitBreakerStrategyOptions<HttpResponseMessage>
            {
                FailureRatio = 0.5,
                MinimumThroughput = 10,
                SamplingDuration = TimeSpan.FromSeconds(30),
                BreakDuration = TimeSpan.FromSeconds(15),
                ShouldHandle = new PredicateBuilder<HttpResponseMessage>()
                    .Handle<HttpRequestException>()
                    .HandleResult(r => (int)r.StatusCode >= 500)
            })
            .AddTimeout(new TimeoutStrategyOptions
            {
                Timeout = TimeSpan.FromSeconds(20)
            });
    }
}
