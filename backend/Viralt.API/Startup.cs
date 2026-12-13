using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.OpenApi.Models;
using System;
using System.Linq;
using System.Net.Mime;
using System.Text.Json;
using Viralt.API.Auth;
using Viralt.API.Services;
using Viralt.Application;
using Viralt.Infra.Context;

namespace Viralt.API;

public class Startup
{
    public const string CORS_POLICY = "ViraltCors";
    public const string CORS_ALLOWED_ORIGINS_KEY = "Cors:AllowedOrigins";
    public const string HEALTH_PATH = "/health";

    public Startup(IConfiguration configuration, IWebHostEnvironment environment)
    {
        Configuration = configuration;
        Environment = environment;
    }

    public IConfiguration Configuration { get; }
    public IWebHostEnvironment Environment { get; }

    public void ConfigureServices(IServiceCollection services)
    {
        var connectionString = Configuration.GetConnectionString("ViraltContext");
        services.ConfigureServices(connectionString, Configuration);
        // JWT Bearer + rate limiter. Throws at startup when Jwt:Secret is missing or < 32 bytes.
        services.AddViraltAuthentication(Configuration);
        // Feature 013: personal access tokens (vrt_pat_…) next to the JWT, default policy scheme
        // "Smart" and the "InteractiveSession" policy (routes that refuse tokens).
        services.AddPersonalAccessTokenAuthentication();
        // Feature 013: e-mail 7 days before a personal access token expires (every hour).
        services.AddHostedService<AccessTokenExpiryNoticeService>();
        // Feature 017: payment reconciliation (every 10 min + daily round from 06:00 UTC).
        services.AddHostedService<PaymentReconciliationService>();

        // Feature 016 (FR-015): accounts with an unconfirmed e-mail only reach the actions marked
        // [AllowUnconfirmedEmail] (profile, password, confirmation).
        services.AddControllers(o => o.Filters.Add<RequireConfirmedEmailFilter>());
        services.AddHealthChecks()
            .AddDbContextCheck<ViraltContext>("database");

        // Behind the ingress / Cloudflare: trust X-Forwarded-For and X-Forwarded-Proto from the
        // cluster network (skill k8s-deploy). Gives the real client IP to the rate limiter.
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.KnownNetworks.Clear();
            options.KnownProxies.Clear();
        });

        services.AddSwaggerGen(c =>
        {
            c.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "Viralt.API",
                Version = "v1"
            });
            // ApiKey-in-header form so it also works with the OpenAPI 2.0 serialization used below.
            c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.ApiKey,
                Name = "Authorization",
                In = ParameterLocation.Header,
                Description = "JWT do organizador ou token de acesso pessoal, no formato: Bearer {token}"
            });
            c.AddSecurityRequirement(new OpenApiSecurityRequirement
            {
                {
                    new OpenApiSecurityScheme
                    {
                        Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
                    },
                    Array.Empty<string>()
                }
            });
        });

        var allowedOrigins = (Configuration.GetSection(CORS_ALLOWED_ORIGINS_KEY).Get<string[]>() ?? Array.Empty<string>())
            .Where(origin => !string.IsNullOrWhiteSpace(origin))
            .Select(origin => origin.Trim().TrimEnd('/'))
            .ToArray();
        services.AddCors(o => o.AddPolicy(CORS_POLICY, builder =>
        {
            if (Environment.IsDevelopment())
                builder.AllowAnyOrigin();
            else
                // Empty list = no cross-origin access (same origin through the ingress still works).
                builder.WithOrigins(allowedOrigins);

            builder.AllowAnyMethod()
                   .AllowAnyHeader();
        }));
    }

    public void Configure(IApplicationBuilder app, IWebHostEnvironment env)
    {
        // Must run first: scheme, remote IP and host come from the proxy headers.
        app.UseForwardedHeaders();

        if (env.IsDevelopment())
        {
            app.UseDeveloperExceptionPage();
            app.UseSwagger(c =>
            {
                c.OpenApiVersion = Microsoft.OpenApi.OpenApiSpecVersion.OpenApi2_0;
            });
            app.UseSwaggerUI(c =>
            {
                c.SwaggerEndpoint("/swagger/v1/swagger.json", "Viralt.API v1");
            });
        }
        // No UseHttpsRedirection: TLS terminates outside the container (Cloudflare / ingress /
        // nginx) and Kestrel serves plain HTTP on 8080. Probes hit /health over HTTP.

        // Liveness at "/" (no dependency checks), kept for compatibility.
        app.UseHealthChecks("/",
            new HealthCheckOptions()
            {
                Predicate = _ => false,
                ResponseWriter = async (context, report) =>
                {
                    var result = JsonSerializer.Serialize(
                        new
                        {
                            currentTime = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss"),
                            statusApplication = report.Status.ToString(),
                        });

                    context.Response.ContentType = MediaTypeNames.Application.Json;
                    await context.Response.WriteAsync(result);
                }
            });

        app.UseRouting();
        app.UseCors(CORS_POLICY);
        app.UseRateLimiter();

        app.UseAuthentication();
        // Invalid personal access token → 401 TOKEN_INVALID on every route (also /graphql).
        app.UseRejectInvalidPersonalAccessToken();
        app.UseAuthorization();

        app.UseEndpoints(endpoints =>
        {
            // Readiness: includes the database check (no details in the body).
            endpoints.MapHealthChecks(HEALTH_PATH);
            endpoints.MapControllers();
            endpoints.MapGraphQL("/graphql");
        });
    }
}
