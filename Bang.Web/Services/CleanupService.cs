namespace Bang.Web.Services;

public class CleanupService(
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
				replayBufferService.CleanupOldSessions(
					_replayBufferTimeout,
					stoppingToken
				);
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
