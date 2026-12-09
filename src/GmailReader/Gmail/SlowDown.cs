namespace GmailReader.Gmail;

/// <summary>
/// Gmail's "slow down" answers. Each account may only make so many requests a minute, and the
/// allowance resets each minute, so the cure is to wait a minute and try again.
/// </summary>
public static class SlowDown
{
    public static readonly TimeSpan Wait = TimeSpan.FromMinutes(1);

    public static bool IsRateLimit(Exception ex) =>
        ex.Message.Contains("Quota exceeded", StringComparison.OrdinalIgnoreCase)
        || ex.Message.Contains("rateLimitExceeded", StringComparison.OrdinalIgnoreCase)
        || ex.Message.Contains("Rate Limit", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Runs <paramref name="action"/>. If Gmail says slow down, calls <paramref name="onWait"/>, waits
    /// <paramref name="delay"/> and tries again, up to <paramref name="attempts"/> tries in all.
    /// The last slow-down, or any other error, is thrown. Cancelling <paramref name="waitCancel"/> stops a wait.
    /// </summary>
    public static async Task RetryAsync(Func<Task> action, int attempts, TimeSpan delay, Action onWait, CancellationToken waitCancel)
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                await action();
                return;
            }
            catch (Exception ex) when (IsRateLimit(ex) && attempt < attempts)
            {
                onWait();
                await Task.Delay(delay, waitCancel);
            }
        }
    }
}
