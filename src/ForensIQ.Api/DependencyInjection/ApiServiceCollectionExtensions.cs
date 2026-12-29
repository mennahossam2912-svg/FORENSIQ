using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Threading.RateLimiting;
using FluentValidation;
using ForensIQ.Api.Middleware;
using ForensIQ.Api.Security;
using ForensIQ.Api.Services;
using ForensIQ.Api.Validation;
using ForensIQ.Core.Configuration;
using ForensIQ.Core.Entities;
using ForensIQ.Infrastructure.Configuration;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

namespace ForensIQ.Api.DependencyInjection;

public static class ApiServiceCollectionExtensions
{
    public const string FrontendCorsPolicy = "frontend";

    public const string AuthRateLimitPolicy = "auth";

    public static IServiceCollection AddApiServices(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var jwtOptions = ReadJwtOptions(configuration);
        var corsSettings = ReadCorsSettings(configuration);
        var allowedOrigins = ValidateOrigins(corsSettings);

        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateOnStart();

        services.AddOptions<CorsSettings>()
            .Bind(configuration.GetSection(CorsSettings.SectionName))
            .ValidateOnStart();

        services.AddOptions<RateLimitingOptions>()
            .Bind(configuration.GetSection(RateLimitingOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<AnalysisOptions>()
            .Bind(configuration.GetSection(AnalysisOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddSingleton<IValidateOptions<JwtOptions>, JwtOptionsValidator>();

        services.AddControllers(options => options.Filters.Add<ValidationFilter>());
        services.AddEndpointsApiExplorer();
        services.AddResponseCompression(options =>
        {
            options.EnableForHttps = true;
            options.Providers.Add<BrotliCompressionProvider>();
            options.Providers.Add<GzipCompressionProvider>();
            options.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(
                ["application/problem+json"]);
        });

        services.AddProblemDetails(options =>
        {
            options.CustomizeProblemDetails = context =>
            {
                var httpContext = context.HttpContext;
                context.ProblemDetails.Instance ??= httpContext.Request.Path;
                context.ProblemDetails.Extensions["correlationId"] =
                    CorrelationIdMiddleware.GetCorrelationId(httpContext);
                context.ProblemDetails.Extensions["traceId"] =
                    Activity.Current?.Id ?? httpContext.TraceIdentifier;
            };
        });

        services.AddExceptionHandler<GlobalExceptionHandler>();

        services.AddCors(options =>
        {
            options.AddPolicy(FrontendCorsPolicy, policy =>
            {
                policy.WithOrigins(allowedOrigins)
                    .AllowAnyHeader()
                    .AllowAnyMethod()
                    .AllowCredentials()
                    .WithExposedHeaders(CorrelationIdMiddleware.HeaderName);
            });
        });

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.AddPolicy(AuthRateLimitPolicy, httpContext =>
            {
                var limiterOptions = httpContext.RequestServices
                    .GetRequiredService<IOptions<RateLimitingOptions>>()
                    .Value;

                var partitionKey = "auth:" + (httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown");

                return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = limiterOptions.AuthPermitLimit,
                    Window = TimeSpan.FromSeconds(limiterOptions.AuthWindowSeconds),
                    QueueLimit = 0,
                    AutoReplenishment = true,
                });
            });

            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
            {
                if (httpContext.Request.Path.StartsWithSegments("/health", StringComparison.OrdinalIgnoreCase))
                {
                    return RateLimitPartition.GetNoLimiter("health");
                }

                var limiterOptions = httpContext.RequestServices
                    .GetRequiredService<IOptions<RateLimitingOptions>>()
                    .Value;

                var partitionKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

                return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = limiterOptions.PermitLimit,
                    Window = TimeSpan.FromSeconds(limiterOptions.WindowSeconds),
                    QueueLimit = 0,
                    AutoReplenishment = true,
                });
            });

            options.OnRejected = async (rejectedContext, cancellationToken) =>
            {
                var httpContext = rejectedContext.HttpContext;
                httpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;

                if (rejectedContext.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    httpContext.Response.Headers["Retry-After"] = ((int)retryAfter.TotalSeconds)
                        .ToString(CultureInfo.InvariantCulture);
                }

                await httpContext.RequestServices.GetRequiredService<IProblemDetailsService>()
                    .WriteAsync(new ProblemDetailsContext
                    {
                        HttpContext = httpContext,
                        ProblemDetails = new ProblemDetails
                        {
                            Status = StatusCodes.Status429TooManyRequests,
                            Title = "Too many requests.",
                            Detail = "The request rate limit was exceeded. Retry later.",
                            Type = "https://httpstatuses.io/429",
                            Instance = httpContext.Request.Path,
                        },
                    })
                    .ConfigureAwait(false);
            };
        });

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.RequireHttpsMetadata = true;
                options.SaveToken = false;

                // Keep the JWT claim names (sub/email/name) exactly as issued so CurrentUser reads
                // them without depending on the legacy inbound claim mapping table.
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwtOptions.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwtOptions.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SigningKey)),
                    ValidateLifetime = true,
                    RequireExpirationTime = true,
                    ClockSkew = TimeSpan.FromSeconds(jwtOptions.ClockSkewSeconds),
                };
            });

        services.AddAuthorization(options =>
        {
            options.DefaultPolicy = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build();
            options.FallbackPolicy = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build();
        });

        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "ForensIQ API",
                Version = "v1",
                Description = "AI-assisted memory-forensics platform API.",
            });

            options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Name = "Authorization",
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header,
                Description = "Paste a JWT access token. Tokens are issued by /api/v1/auth endpoints (Phase 3).",
            });

            options.AddSecurityRequirement(new OpenApiSecurityRequirement
            {
                [new OpenApiSecurityScheme
                {
                    Reference = new OpenApiReference
                    {
                        Type = ReferenceType.SecurityScheme,
                        Id = "Bearer",
                    },
                }] = Array.Empty<string>(),
            });
        });

        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, CurrentUser>();
        services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
        services.Configure<PasswordHasherOptions>(options =>
        {
            options.CompatibilityMode = PasswordHasherCompatibilityMode.IdentityV3;
            options.IterationCount = ForensIQ.Core.Security.AuthenticationRules.PasswordHashIterations;
        });
        services.AddScoped<AccessTokenIssuer>();
        services.AddScoped<AuditService>();
        services.AddScoped<AuthService>();
        services.AddScoped<AuthCookieWriter>();
        services.AddScoped<WorkspaceAccessService>();
        services.AddScoped<WorkspaceService>();
        services.AddScoped<CaseAccessService>();
        services.AddScoped<CaseService>();
        services.AddScoped<EvidenceAccessService>();
        services.AddScoped<CustodyService>();
        services.AddScoped<RawDumpDeletionService>();
        services.AddScoped<RawDumpSweeper>();
        services.AddScoped<EvidenceService>();
        services.AddHostedService<RawDumpSweepWorker>();
        services.AddHostedService<AnalysisJobWorker>();
        services.AddScoped<HistoryService>();
        services.AddScoped<DashboardService>();
        services.AddScoped<UserService>();
        services.AddScoped<AnalysisAccessService>();
        services.AddScoped<NormalizationService>();
        services.AddScoped<AiCorrelationService>();
        services.AddScoped<ScoringService>();
        services.AddScoped<AnalysisPipelineService>();
        services.AddScoped<AnalysisService>();
        services.AddScoped<NotificationService>();
        services.AddScoped<TimelineService>();
        services.AddScoped<FindingService>();
        services.AddScoped<SearchService>();
        services.AddScoped<AssistantService>();
        services.AddScoped<ReportService>();
        services.AddScoped<ValidationFilter>();

        RegisterRequestValidators(services);

        return services;
    }

    private static void RegisterRequestValidators(IServiceCollection services)
    {
        var validatorInterface = typeof(IValidator<>);

        foreach (var type in typeof(RegisterRequestValidator).Assembly.GetTypes())
        {
            if (type.IsAbstract || type.IsGenericTypeDefinition)
            {
                continue;
            }

            foreach (var contract in type.GetInterfaces().Where(candidate =>
                         candidate.IsGenericType &&
                         candidate.GetGenericTypeDefinition() == validatorInterface))
            {
                services.AddScoped(contract, type);
            }
        }
    }

    private static JwtOptions ReadJwtOptions(IConfiguration configuration)
    {
        var options = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>()
            ?? throw new InvalidOperationException(
                "The Jwt configuration section is mandatory. Provide Jwt:Issuer, Jwt:Audience and Jwt:SigningKey " +
                "through user secrets or environment variables (Jwt__Issuer, Jwt__Audience, Jwt__SigningKey).");

        var errors = JwtOptionsValidation.Validate(options);
        if (errors.Count > 0)
        {
            throw new InvalidOperationException(
                "Invalid JWT configuration: " + string.Join(" ", errors));
        }

        return options;
    }

    private static CorsSettings ReadCorsSettings(IConfiguration configuration)
    {
        var settings = configuration.GetSection(CorsSettings.SectionName).Get<CorsSettings>()
            ?? throw new InvalidOperationException(
                "The Cors configuration section is mandatory. Set Cors__AllowedOrigins to the browser origins " +
                "allowed to call the API.");

        return settings;
    }

    private static string[] ValidateOrigins(CorsSettings settings)
    {
        var origins = settings.ParseOrigins();
        var errors = new List<string>();

        if (origins.Length == 0)
        {
            errors.Add("Cors:AllowedOrigins must contain at least one origin.");
        }

        foreach (var origin in origins)
        {
            if (string.Equals(origin, "*", StringComparison.Ordinal))
            {
                errors.Add("Cors:AllowedOrigins must not contain a wildcard origin.");
                continue;
            }

            if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            {
                errors.Add($"Cors:AllowedOrigins contains an invalid origin '{origin}'.");
                continue;
            }

            if (uri.Scheme == Uri.UriSchemeHttp && !uri.IsLoopback)
            {
                errors.Add($"Cors:AllowedOrigins must use https outside loopback origins ('{origin}').");
            }
        }

        if (errors.Count > 0)
        {
            throw new InvalidOperationException("Invalid CORS configuration: " + string.Join(" ", errors));
        }

        return origins;
    }
}
