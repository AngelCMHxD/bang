using Bang.Database;
using Microsoft.EntityFrameworkCore;

namespace Bang.Web.Services;

public class CleanupService(
	IServiceScopeFactory scopeFactory,
	ReplayBufferService replayBufferService
) : BackgroundService
{
	private readonly TimeSpan _replayBufferTimeout = TimeSpan.FromMinutes(90);

	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		using PeriodicTimer timer = new(TimeSpan.FromMinutes(5));
		while (await timer.WaitForNextTickAsync(stoppingToken))
		{
			try
			{
				using var scope = scopeFactory.CreateScope();
				var db = scope.ServiceProvider.GetRequiredService<BangDbContext>();

				var cut = DateTimeOffset.UtcNow.AddDays(-30);

				await db
					.OAuthTokens.Where(t => t.RevokedAt != null || t.CreatedAt < cut)
					.ExecuteDeleteAsync(stoppingToken);

				replayBufferService.CleanupOldSessions(_replayBufferTimeout, stoppingToken);
			}
			catch (Exception ex)
			{
				if (ex is OperationCanceledException)
					break;
				Console.WriteLine($"Error during cleanup: {ex}");
			}
		}
	}
}
