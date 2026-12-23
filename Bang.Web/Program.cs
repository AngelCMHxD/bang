using Bang.Database;
using Bang.Web.Auth;
using Bang.Web.Hubs;
using Bang.Web.Services;
using MessagePack;
using MessagePack.Resolvers;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using osu.Game.Online;

var builder = WebApplication.CreateBuilder(args);
builder
	.Services.AddSignalR()
	.AddMessagePackProtocol(options =>
	{
		options.SerializerOptions = MessagePackSerializerOptions.Standard.WithResolver(
			CompositeResolver.Create(new SignalRUnionWorkaroundResolver())
		);
	});
builder.Services.AddControllers().AddNewtonsoftJson();
builder.Services.AddDbContext<BangDbContext>(options =>
	options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection"))
);
builder
	.Services.AddAuthentication(OAuthTokenAuthenticationHandler.SchemeName)
	.AddScheme<AuthenticationSchemeOptions, OAuthTokenAuthenticationHandler>(
		OAuthTokenAuthenticationHandler.SchemeName,
		_ => { }
	);
builder.Services.AddAuthorization();
builder.Services.AddHttpClient();
builder.Services.AddMemoryCache();

builder.Services.AddHttpClient<OsuFileCacheService>();
builder.Services.AddScoped<ScoringCalculatorService>();
builder.Services.AddScoped<ScoreSubmissionService>();
builder.Services.AddSingleton<ReplayBufferService>();
builder.Services.AddSingleton<SpectatorStateService>();
builder.Services.AddSingleton<NotificationWebSocketService>();
builder.Services.AddSingleton<MultiplayerRoomService>();
builder.Services.AddSingleton<PlayerStatusService>();
builder.Services.AddSingleton<DailyChallengeService>();
builder.Services.AddHostedService<RankHistoryService>();
builder.Services.AddHostedService<CleanupService>();

builder.Services.AddTransient<OsuApiAuthHandler>();
builder
	.Services.AddHttpClient("osu", client =>
	{
		client.BaseAddress = new Uri("https://osu.ppy.sh/api/v2/");
		client.DefaultRequestHeaders.UserAgent.ParseAdd("BangServer/1.0");
	})
	.AddHttpMessageHandler<OsuApiAuthHandler>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
	var db = scope.ServiceProvider.GetRequiredService<BangDbContext>();
	await db.Database.MigrateAsync();
	await DbSeeder.SeedAsync(db);
}

app.UseForwardedHeaders(
	new ForwardedHeadersOptions
	{
		ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
	}
);
app.UseStaticFiles();
app.UseWebSockets();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/", () => "Bang server is alive!");

app.MapControllers();
app.MapHub<MetadataHub>("/signalr/metadata");
app.MapHub<SpectatorHub>("/signalr/spectator");
app.MapHub<MultiplayerHub>("/signalr/multiplayer");

app.Run();
