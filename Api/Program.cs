using System.Security.Claims;
using Api.Authentication;
using Api.Extensions;
using Api.Middleware;
using Api.RateLimiting;
using Api.Workers;
using BusinessLogic.Interfaces;
using BusinessLogic.Options;
using BusinessLogic.Services;
using DataAccess;
using DataAccess.Entities;
using DataAccess.Interfaces;
using DataAccess.Repositories;
using DotNetEnv;
using FeatureHubHelper;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;

// Load variables from the .env file (searching parent directories) without
// overriding variables already set in the real environment.
Env.NoClobber().TraversePath().Load();

var builder = WebApplication.CreateBuilder(args);

// Sentry stays off while Sentry:Dsn (env SENTRY__DSN) is empty. The 500s caught by
// AppExceptionHandler reach Sentry through its LogError call.
builder.WebHost.UseSentry(o =>
{
    o.Dsn = builder.Configuration["Sentry:Dsn"] ?? "";
    o.Environment = builder.Environment.EnvironmentName;
    o.SendDefaultPii = false;
});

builder.UsePlaceholderConfigForOpenApiBuild();
builder.EnsureLocalDatabase();

builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<AppExceptionHandler>();

builder.Services.AddAppOpenApi();

// Data access
var connectionString =
    builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "ConnectionStrings:DefaultConnection is not configured."
    );
builder.Services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddSingleton<IFeatureFlags, FeatureStateProvider>();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IUserSessionRepository, UserSessionRepository>();
builder.Services.AddScoped<IFridgeRepository, FridgeRepository>();
builder.Services.AddScoped<IProductCatalogRepository, ProductCatalogRepository>();
builder.Services.AddScoped<IContainerRepository, ContainerRepository>();
builder.Services.AddScoped<INotificationSettingsRepository, NotificationSettingsRepository>();
builder.Services.AddScoped<INotificationDispatchRepository, NotificationDispatchRepository>();
builder.Services.AddScoped<IItemRepository, ItemRepository>();
builder.Services.AddScoped<IProductCatalogRepository, ProductCatalogRepository>();

// Business logic
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddSingleton<ITokenService, JwtTokenService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddSingleton<IFridgeLimitDefaults, FridgeLimitDefaults>();
builder.Services.AddScoped<IFridgeService, FridgeService>();
builder.Services.AddScoped<IProductCatalogService, ProductCatalogService>();
builder.Services.AddScoped<IContainerService, ContainerService>();
builder.Services.AddScoped<INotificationSettingsService, NotificationSettingsService>();
builder.Services.AddScoped<INotificationDispatchService, NotificationDispatchService>();
builder.Services.AddScoped<INotificationItemsService, NotificationItemsService>();
builder.Services.AddScoped<IItemService, ItemService>();
builder.Services.AddScoped<IProductCatalogService, ProductCatalogService>();
builder
    .Services.AddOptions<BarcodeDatabaseOptions>()
    .Bind(builder.Configuration.GetSection(BarcodeDatabaseOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder
    .Services.AddOptions<RetentionOptions>()
    .Bind(builder.Configuration.GetSection(RetentionOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.AddScoped<IDataPurgeRepository, DataPurgeRepository>();
builder.Services.AddScoped<IDataPurgeService, DataPurgeService>();
// Not in the API tests (they reset the database underneath it) or while the OpenAPI document is generated at build.
if (!builder.Environment.IsEnvironment("Testing") && !OpenApiExtensions.IsGeneratingDocument)
    builder.Services.AddHostedService<DataPurgeWorker>();
builder.Services.AddScoped<IBarcodeDatabaseRepository, BarcodeDatabaseRepository>();
builder.Services.AddScoped<IBarcodeDatabaseService, BarcodeDatabaseService>();

// Google / Apple sign-in. Singleton so the providers' signing keys stay cached.
builder
    .Services.AddOptions<ExternalAuthOptions>()
    .Bind(builder.Configuration.GetSection(ExternalAuthOptions.SectionName));
if (builder.Environment.IsDevelopment())
{
    // Lets the simulator sign in with a fake Apple token (see DevAppleTokenValidator).
    builder.Services.AddSingleton<OidcExternalTokenValidator>();
    builder.Services.AddSingleton<IExternalTokenValidator>(sp => new DevAppleTokenValidator(
        sp.GetRequiredService<OidcExternalTokenValidator>()
    ));
}
else
{
    builder.Services.AddSingleton<IExternalTokenValidator, OidcExternalTokenValidator>();
}

// JWT authentication
builder
    .Services.AddOptions<JwtOptions>()
    .Bind(builder.Configuration.GetSection(JwtOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();

builder.Services.ConfigureOptions<ConfigureJwtBearerOptions>();
builder.Services.AddScoped<AppJwtBearerEvents>();

builder.Services.AddAuthorization();

// Rate limiting
builder
    .Services.AddOptions<AuthRateLimitOptions>()
    .Bind(builder.Configuration.GetSection(AuthRateLimitOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder
    .Services.AddOptions<InviteCodeRateLimitOptions>()
    .Bind(builder.Configuration.GetSection(InviteCodeRateLimitOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder
    .Services.AddOptions<FeatureToggleRateLimitOptions>()
    .Bind(builder.Configuration.GetSection(FeatureToggleRateLimitOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder
    .Services.AddOptions<CatalogRateLimitOptions>()
    .Bind(builder.Configuration.GetSection(CatalogRateLimitOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder
    .Services.AddOptions<BarcodeDatabaseRateLimitOptions>()
    .Bind(builder.Configuration.GetSection(BarcodeDatabaseRateLimitOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.AddRateLimiter(_ => { });
builder.Services.ConfigureOptions<ConfigureRateLimiterOptions>();

// The client's IP when the API runs behind a reverse proxy
var reverseProxy =
    builder.Configuration.GetSection(ReverseProxyOptions.SectionName).Get<ReverseProxyOptions>()
    ?? new();
builder.Services.Configure<ForwardedHeadersOptions>(reverseProxy.Apply);

var app = builder.Build();

// First, so everything after it sees the client's IP.
if (reverseProxy.KnownNetworks.Length > 0)
    app.UseForwardedHeaders();

app.UseExceptionHandler();

// The Api tests and the build's OpenAPI document generation run without a database.
if (!app.Environment.IsEnvironment("Testing") && !OpenApiExtensions.IsGeneratingDocument)
{
    using var scope = app.Services.CreateScope();
    await DbInitializer.SeedAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>());

    // Builds the singleton now, so missing FEATUREHUB_* settings fail on boot instead of on the first request.
    app.Services.GetRequiredService<IFeatureFlags>();
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "FridgeFriend API");
        options.RoutePrefix = "swagger";
    });
}

app.UseAuthentication();
app.UseAuthorization();

// After authentication, so a policy can count per user. Valid tokens get their DB checks before a 429.
app.UseRateLimiter();

app.MapGet("/", () => "Hello World!").ExcludeFromDescription();

app.MapGet(
        "/feature-toggles/{feature}",
        (
            IFeatureFlags flags,
            string feature,
            string? country,
            string? platform,
            string? version,
            string? planTier,
            ClaimsPrincipal user
        ) =>
            flags.IsEnabledAsync(
                feature,
                user.FindFirstValue(JwtRegisteredClaimNames.Sub),
                country,
                platform,
                version,
                planTier
            )
    )
    .RequireAuthorization()
    .RequireRateLimiting(RateLimitPolicies.FeatureToggles)
    .WithName("FeatureToggles");

app.MapControllers();

app.Run();

// Exposed for WebApplicationFactory in integration tests.
public partial class Program;
