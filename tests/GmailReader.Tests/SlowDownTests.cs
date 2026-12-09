using GmailReader.Gmail;

namespace GmailReader.Tests;

public class SlowDownTests
{
    static Exception RateLimit() => new Exception("Quota exceeded for quota metric 'Queries' and limit 'Queries per minute per user'");

    [Fact]
    public async Task TriesAgainAfterASlowDown()
    {
        int tries = 0, waits = 0;
        await SlowDown.RetryAsync(() => ++tries == 1 ? throw RateLimit() : Task.CompletedTask,
            attempts: 3, TimeSpan.Zero, () => waits++, CancellationToken.None);
        Assert.Equal(2, tries);
        Assert.Equal(1, waits);
    }

    [Fact]
    public async Task GivesUpAfterTheLastTry()
    {
        int tries = 0;
        var ex = await Assert.ThrowsAsync<Exception>(() => SlowDown.RetryAsync(() => { tries++; throw RateLimit(); },
            attempts: 3, TimeSpan.Zero, () => { }, CancellationToken.None));
        Assert.Equal(3, tries);
        Assert.True(SlowDown.IsRateLimit(ex));
    }

    [Fact]
    public async Task OtherErrorsAreNotRetried()
    {
        int tries = 0;
        await Assert.ThrowsAsync<IOException>(() => SlowDown.RetryAsync(() => { tries++; throw new IOException("No connection"); },
            attempts: 3, TimeSpan.Zero, () => { }, CancellationToken.None));
        Assert.Equal(1, tries);
    }

    [Fact]
    public async Task CancellingStopsTheWait()
    {
        using var cancel = new CancellationTokenSource();
        int tries = 0;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => SlowDown.RetryAsync(() => { tries++; throw RateLimit(); },
            attempts: 3, TimeSpan.FromMinutes(1), () => cancel.Cancel(), cancel.Token));
        Assert.Equal(1, tries);
    }

    [Theory]
    [InlineData("User-rate limit exceeded.  Retry after 2026-12-08T17:00:00Z", true)]
    [InlineData("Google.Apis.Requests.RequestError\nrateLimitExceeded [429]", true)]
    [InlineData("Invalid To header", false)]
    public void RecognizesSlowDownAnswers(string message, bool slowDown) =>
        Assert.Equal(slowDown, SlowDown.IsRateLimit(new Exception(message)));
}
