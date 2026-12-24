using System.Collections.Concurrent;
using Bang.Database;
using Bang.Database.Entities;
using Microsoft.EntityFrameworkCore;
using osu.Game.Online.Multiplayer;

namespace Bang.Web.Services;

public class RankHistoryService(IServiceScopeFactory scopeFactory) : BackgroundService
{
	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		try
		{
			await TakeSnapshotAsync(stoppingToken);
		}
		catch (Exception ex)
		{
			Console.WriteLine($"Error taking rank history snapshot: {ex}");
		}

		using PeriodicTimer timer = new(TimeSpan.FromHours(1));
		while (await timer.WaitForNextTickAsync(stoppingToken))
		{
			try
			{
				await TakeSnapshotAsync(stoppingToken);
			}
			catch (Exception ex)
			{
				Console.WriteLine($"Error taking rank history snapshot: {ex}");
			}
		}
	}

	private async Task TakeSnapshotAsync(CancellationToken ct)
	{
		using var scope = scopeFactory.CreateScope();
		var dbContext = scope.ServiceProvider.GetRequiredService<BangDbContext>();

		var userStatistics = await dbContext
			.UserStatistics.AsNoTracking()
			.Where(us => us.PP > 0 && !us.User.IsBot)
			.ToListAsync(ct);

		var orderedUserStats = userStatistics
			.OrderByDescending(us => us.PP)
			.GroupBy(us => us.RulesetId)
			.ToList();

		var today = DateOnly.FromDateTime(DateTime.UtcNow);
		var cutoff = today.AddDays(-90);

		var existingRankHistories = await dbContext
			.UserRankHistories.AsNoTracking()
			.Where(h => h.Date == today)
			.ToDictionaryAsync(h => new { h.UserId, h.RulesetId }, h => h, cancellationToken: ct);

		foreach (var group in orderedUserStats)
		{
			int rank = 1;
			foreach (var stat in group)
			{
				existingRankHistories.TryGetValue(
					new { stat.UserId, stat.RulesetId },
					out var existing
				);

				if (existing is not null)
				{
					existing.Rank = rank;
					dbContext.UserRankHistories.Update(existing);
					rank++;
					continue;
				}

				var rankHistory = new UserRankHistory
				{
					UserId = stat.UserId,
					RulesetId = stat.RulesetId,
					Date = today,
					Rank = rank,
				};

				dbContext.UserRankHistories.Add(rankHistory);
				rank++;
			}
		}

		var oldRankHistories = await dbContext
			.UserRankHistories.Where(h => h.Date < cutoff)
			.ToListAsync(ct);

		dbContext.UserRankHistories.RemoveRange(oldRankHistories);

		await dbContext.SaveChangesAsync(ct);
	}
}
