using Scalar.AspNetCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
using Microsoft.AspNetCore.OpenApi;
using StackExchange.Redis;
using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;

using Leaderboard.Repositories;
using Leaderboard.Models;
using Leaderboard.Services;
using Leaderboard.Middleware;
using Leaderboard.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseMySql(builder.Configuration.GetConnectionString("DefaultConnection"),
    new MySqlServerVersion(new Version(8, 0, 40)),
    mySqlOptions => mySqlOptions.EnableRetryOnFailure()));

string redisConnectionString = builder.Configuration.GetConnectionString("Redis")!;
ConnectionMultiplexer redis = ConnectionMultiplexer.Connect(redisConnectionString);
builder.Services.AddSingleton(provider => redis);

builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IGameRepository, GameRepository>();
builder.Services.AddScoped<IScoreRepository, ScoreRepository>();
builder.Services.AddScoped<IGameModeratorRepository, GameModeratorRepository>();
builder.Services.AddScoped<ILeaderboardRepository, LeaderboardRepository>();
builder.Services.AddScoped<IApiKeyRepository, ApiKeyRepository>();
builder.Services.AddScoped<IApiKeyService, ApiKeyService>();
builder.Services.AddScoped<IApiKeyAuthorizationService, ApiKeyAuthorizationService>();
builder.Services.AddScoped<IClerkWebhookService, ClerkWebhookService>();
builder.Services.AddScoped<IPlayerReportRepository, PlayerReportRepository>();
builder.Services.AddScoped<IPlayerReportService, PlayerReportService>();
builder.Services.AddScoped<IFriendshipRepository, FriendshipRepository>();
builder.Services.AddScoped<IFriendshipService, FriendshipService>();
builder.Services.AddScoped<IConversationRepository, ConversationRepository>();
builder.Services.AddScoped<IMessageService, MessageService>();
builder.Services.AddScoped<IGameForumRepository, GameForumRepository>();
builder.Services.AddScoped<IGameForumService, GameForumService>();
builder.Services.AddOptions<PlayerReportRetentionOptions>()
    .Bind(builder.Configuration.GetSection(PlayerReportRetentionOptions.SectionName))
    .Validate(
        options => !builder.Environment.IsProduction() ||
            (options.RetentionDays.HasValue && options.RetentionDays.Value > 0),
        "PlayerReports:RetentionDays must be a positive policy-supplied value in Production.")
    .ValidateOnStart();
if (builder.Environment.IsProduction())
{
    builder.Services.AddHostedService<PlayerReportRetentionService>();
}
builder.Services.AddHttpClient<IClerkDirectoryService, ClerkDirectoryService>();

builder.Services.AddLogging(loggingBuilder =>
{
    loggingBuilder.AddConsole();
    loggingBuilder.AddDebug();
});

if(builder.Configuration["Cors:Origins"] is not null)
{
	builder.Services.AddCors(options =>
	{
		options.AddDefaultPolicy(policy =>
		{
			policy.WithOrigins(builder.Configuration["Cors:Origins"]!.Split(","))
				.AllowAnyHeader()
				.AllowAnyMethod();
		});
	});
}


builder.Services.AddControllers();
builder.Services.AddMemoryCache();
builder.Services.Configure<RateLimitOptions>(builder.Configuration.GetSection("RateLimiting"));
builder.Services.Configure<ClerkOptions>(builder.Configuration.GetSection(ClerkOptions.SectionName));


builder.Services.AddOpenApi("v1", options => {
	//Allow for scalar ui to add a field for jwt
	options.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
});

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    var clerkIssuer = builder.Configuration["Clerk:Issuer"]
        ?? throw new InvalidOperationException("Clerk:Issuer must be configured.");
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = false,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = clerkIssuer,
		NameClaimType = ClaimTypes.Name,
        RoleClaimType = ClaimTypes.Role
    };
    options.Authority = clerkIssuer;
    options.RequireHttpsMetadata = true;

	if(builder.Environment.IsDevelopment())
	{
		options.Events = new JwtBearerEvents
		{
			OnAuthenticationFailed = context =>
			{
				Console.WriteLine($"Authentication failed: {context.Exception.Message}");
				return Task.CompletedTask;
			},
			OnTokenValidated = context =>
			{
				Console.WriteLine("Token validated successfully.");
				return Task.CompletedTask;
			}
		};
	}
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
	app.MapScalarApiReference();
}

if(app.Environment.IsProduction())
{
	app.UseHttpsRedirection();
}

app.UseCors();

app.UseMiddleware<ErrorHandlingMiddleware>();

app.UseAuthentication();
app.UseMiddleware<ClerkUserMiddleware>();
app.UseMiddleware<GameClientRateLimitingMiddleware>();
app.UseMiddleware<ApiKeyAuthenticationMiddleware>();
app.UseMiddleware<ForumWriteRateLimitingMiddleware>();
app.UseAuthorization();


app.MapControllers();

app.Run();

//Allow for scalar ui to add a field for jwt
internal sealed class BearerSecuritySchemeTransformer(Microsoft.AspNetCore.Authentication.IAuthenticationSchemeProvider authenticationSchemeProvider) : IOpenApiDocumentTransformer
{
    public async Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        var authenticationSchemes = await authenticationSchemeProvider.GetAllSchemesAsync();
        if (authenticationSchemes.Any(authScheme => authScheme.Name == "Bearer"))
        {
            var requirements = new Dictionary<string, IOpenApiSecurityScheme>
            {
                ["Bearer"] = new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.Http,
                    Scheme = "bearer",
                    In = ParameterLocation.Header,
                    BearerFormat = "Json Web Token"
                }
            };
            document.Components ??= new OpenApiComponents();
            document.Components.SecuritySchemes = requirements;
            document.Components.SecuritySchemes[ApiKeyAuthenticationMiddleware.HeaderName] = new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.ApiKey,
                Name = ApiKeyAuthenticationMiddleware.HeaderName,
                In = ParameterLocation.Header,
                Description = "Game-scoped API key. The key may also be supplied as the apiKey or api_key query parameter for clients that cannot set headers."
            };

            foreach (var path in document.Paths)
            {
                var pathItem = path.Value;
                if (pathItem is null)
                {
                    continue;
                }

                var operations = pathItem.Operations;
                if (operations is null)
                {
                    continue;
                }

                foreach (var operation in operations)
                {
                    var operationItem = operation.Value;
                    if (operationItem is null)
                    {
                        continue;
                    }

                    bool isGameClientEndpoint = path.Key.StartsWith("/api/v1/", StringComparison.OrdinalIgnoreCase);
                    operationItem.Security ??= [];
                    operationItem.Security.Clear();
                    operationItem.Security.Add(new OpenApiSecurityRequirement
                    {
                        [new OpenApiSecuritySchemeReference(
                            isGameClientEndpoint ? ApiKeyAuthenticationMiddleware.HeaderName : "Bearer",
                            document)] = new List<string>()
                    });
                }
            }
        }
    }
}
