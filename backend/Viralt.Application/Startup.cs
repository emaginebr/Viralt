using System;
using System.Text;
using System.Threading;
using System.Threading.RateLimiting;
using System.Threading.Tasks;
using Amazon;
using Amazon.Runtime;
using Amazon.S3;
using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Viralt.Domain.Interfaces.Core;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.Domain.Validators;
using Viralt.DTO.Settings;
using Viralt.Infra;
using Viralt.Infra.AppServices;
using Viralt.Infra.Context;
using Viralt.Infra.Interfaces;
using Viralt.Infra.Interfaces.AppServices;
using Viralt.Infra.Interfaces.Repository;
using Viralt.Infra.Repository;
using Viralt.GraphQL;

namespace Viralt.Application;

public static class Startup
{
    /// <summary>Rate limit policy for the anonymous auth routes (login, register, forgot, reset).</summary>
    public const string AUTH_RATE_LIMIT_POLICY = "auth";
    public const int AUTH_RATE_LIMIT_PERMITS = 10;
    public static readonly TimeSpan AUTH_RATE_LIMIT_WINDOW = TimeSpan.FromMinutes(1);

    /// <summary>Rate limit policy of <c>POST api/Public/complete-entry</c> (feature 008, research R3): 30/min per IP.</summary>
    public const string ENTRY_RATE_LIMIT_POLICY = "entry";
    public const int ENTRY_RATE_LIMIT_PERMITS = 30;
    public static readonly TimeSpan ENTRY_RATE_LIMIT_WINDOW = TimeSpan.FromMinutes(1);

    /// <summary>Rate limit policy of <c>POST api/Public/submit-entry</c> (feature 009, research R5): 5/min per IP.</summary>
    public const string ENTRY_UPLOAD_RATE_LIMIT_POLICY = "entry-upload";
    public const int ENTRY_UPLOAD_RATE_LIMIT_PERMITS = 5;
    public static readonly TimeSpan ENTRY_UPLOAD_RATE_LIMIT_WINDOW = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Rate limit "email" of the routes that send e-mail on request (feature 010, research R10):
    /// <c>api/Public/send-confirmation</c>, <c>api/Public/invite-friends</c>,
    /// <c>api/auth/resend-confirmation</c> and <c>api/auth/forgot-password</c>: 10/min per IP, one
    /// counter for all of them. Applied with <see cref="EmailRateLimitAttribute"/> (global limiter).
    /// </summary>
    public const string EMAIL_RATE_LIMIT_POLICY = "email";
    public const int EMAIL_RATE_LIMIT_PERMITS = 10;
    public static readonly TimeSpan EMAIL_RATE_LIMIT_WINDOW = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Rate limit "payment" of the billing actions that talk to the payment provider (feature 017):
    /// <c>POST/DELETE api/Billing/subscription</c>, <c>PUT api/Billing/plan</c>, <c>PUT
    /// api/Billing/subscription/card</c>, <c>PUT api/Billing/profile</c>, <c>POST
    /// api/Billing/orders/{id}/cancel</c>: 10/min per IP (the limiter runs before the authentication).
    /// </summary>
    public const string PAYMENT_RATE_LIMIT_POLICY = "payment";
    public const int PAYMENT_RATE_LIMIT_PERMITS = 10;
    public static readonly TimeSpan PAYMENT_RATE_LIMIT_WINDOW = TimeSpan.FromMinutes(1);

    public static IServiceCollection ConfigureServices(
        this IServiceCollection services,
        string connectionString,
        IConfiguration configuration,
        bool scoped = true)
    {
        #region DbContext
        if (scoped)
            services.AddDbContext<ViraltContext>(x => x.UseLazyLoadingProxies().UseNpgsql(connectionString));
        else
            services.AddDbContextFactory<ViraltContext>(x => x.UseLazyLoadingProxies().UseNpgsql(connectionString));
        #endregion

        #region External integrations
        // Default IHttpClientFactory, required by WebhookService.
        services.AddHttpClient();

        services.Configure<MailerSendSetting>(configuration.GetSection("MailerSend"));
        services.Configure<S3Setting>(configuration.GetSection("S3"));

        services.AddHttpClient(MailerSendAppService.HttpClientName, (sp, client) =>
        {
            var setting = sp.GetRequiredService<IOptions<MailerSendSetting>>().Value;
            var apiUrl = string.IsNullOrWhiteSpace(setting.ApiUrl)
                ? MailerSendSetting.DEFAULT_API_URL
                : setting.ApiUrl.Trim();
            if (!apiUrl.EndsWith("/"))
                apiUrl += "/";
            client.BaseAddress = new Uri(apiUrl);
            client.Timeout = TimeSpan.FromSeconds(setting.TimeoutSeconds > 0 ? setting.TimeoutSeconds : 30);
        });

        services.AddSingleton<IAmazonS3>(sp => CreateS3Client(sp.GetRequiredService<IOptions<S3Setting>>().Value));
        #endregion

        services.Configure<FrontendSetting>(configuration.GetSection(FrontendSetting.SECTION));
        // Feature 013: public address of the MCP server shown by the panel (Mcp__PublicUrl, default empty).
        services.Configure<McpSettings>(configuration.GetSection(McpSettings.SECTION));
        // Feature 016: team invite limits (Teams__EmailInviteDays, Teams__MaxEmailInvitesPerDay, Teams__LinkInviteMaxDays).
        // Feature 017: the brand and member limits come from the plan of the owner (PlanCatalog).
        services.Configure<TeamSettings>(configuration.GetSection(TeamSettings.SECTION));
        // Feature 020: deployment stage (Deployment__Stage, missing/invalid = Production) and the testing
        // shortcut / test e-mail domain (Testing__ApiKey secret, Testing__EmailDomain).
        services.Configure<DeploymentSettings>(configuration.GetSection(DeploymentSettings.SECTION));
        services.Configure<TestingSettings>(configuration.GetSection(TestingSettings.SECTION));
        // Feature 017: payment provider (optional: without Asaas__ApiKey payments are disabled; with a key the
        // configuration is validated at startup), payment rules and the secret encryption key.
        services.AddOptions<AsaasSettings>()
            .Bind(configuration.GetSection(AsaasSettings.SECTION_NAME))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<AsaasSettings>, AsaasSettingsValidator>();
        // Payment provider HTTP clients (skill dotnet-asaas): base URL of the environment, timeout and
        // User-Agent; the key goes per request in the access_token header (never in DefaultRequestHeaders).
        services.AddHttpClient(AsaasAppService.HTTP_CLIENT_NAME, (sp, client) =>
        {
            var setting = sp.GetRequiredService<IOptions<AsaasSettings>>().Value;
            client.BaseAddress = new Uri(setting.ResolveApiUrl());
            client.Timeout = TimeSpan.FromSeconds(setting.TimeoutSeconds > 0 ? setting.TimeoutSeconds : 30);
            client.DefaultRequestHeaders.UserAgent.ParseAdd(string.IsNullOrWhiteSpace(setting.UserAgent) ? "Viralt" : setting.UserAgent);
        });
        // Boleto PDF download (absolute URL of the provider, checked against its hosts; no key sent).
        services.AddHttpClient(AsaasAppService.FILES_HTTP_CLIENT_NAME, (sp, client) =>
        {
            var setting = sp.GetRequiredService<IOptions<AsaasSettings>>().Value;
            client.Timeout = TimeSpan.FromSeconds(setting.TimeoutSeconds > 0 ? setting.TimeoutSeconds : 30);
            client.DefaultRequestHeaders.UserAgent.ParseAdd(string.IsNullOrWhiteSpace(setting.UserAgent) ? "Viralt" : setting.UserAgent);
        });
        services.Configure<PaymentSettings>(configuration.GetSection(PaymentSettings.SECTION));
        services.Configure<SecuritySettings>(configuration.GetSection(SecuritySettings.SECTION));
        services.AddSingleton(TimeProvider.System);
        // Singleton IMemoryCache: wrong secret code streaks of EntryCompletionService (feature 008).
        services.AddMemoryCache();

        #region Infra
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<ILogCore, LogCore>();
        #endregion

        #region Repository
        services.AddScoped<ICampaignRepository<Campaign>, CampaignRepository>();
        services.AddScoped<ICampaignFieldRepository<CampaignField>, CampaignFieldRepository>();
        services.AddScoped<ICampaignFieldOptionRepository<CampaignFieldOption>, CampaignFieldOptionRepository>();
        services.AddScoped<ICampaignEntryRepository<CampaignEntry>, CampaignEntryRepository>();
        services.AddScoped<ICampaignEntryOptionRepository<CampaignEntryOption>, CampaignEntryOptionRepository>();
        services.AddScoped<IClientRepository<Client>, ClientRepository>();
        services.AddScoped<IClientEntryRepository<ClientEntry>, ClientEntryRepository>();
        services.AddScoped<IPrizeRepository<Prize>, PrizeRepository>();
        services.AddScoped<IWinnerRepository<Winner>, WinnerRepository>();
        services.AddScoped<ICampaignViewRepository<CampaignView>, CampaignViewRepository>();
        services.AddScoped<IBrandRepository<Brand>, BrandRepository>();
        services.AddScoped<IBrandProfileRepository<BrandProfile>, BrandProfileRepository>();
        services.AddScoped<IReferralRepository<Referral>, ReferralRepository>();
        services.AddScoped<ISubmissionRepository<Submission>, SubmissionRepository>();
        services.AddScoped<IVoteRepository<Vote>, VoteRepository>();
        services.AddScoped<IWebhookRepository<Webhook>, WebhookRepository>();
        services.AddScoped<IUnlockRewardRepository<UnlockReward>, UnlockRewardRepository>();
        services.AddScoped<IClientRewardRepository<ClientReward>, ClientRewardRepository>();
        services.AddScoped<IUserRepository<User>, UserRepository>();
        services.AddScoped<IPasswordResetTokenRepository<PasswordResetToken>, PasswordResetTokenRepository>();
        services.AddScoped<IEmailConfirmationTokenRepository<EmailConfirmationToken>, EmailConfirmationTokenRepository>();
        services.AddScoped<IEmailInviteRepository<EmailInvite>, EmailInviteRepository>();
        services.AddScoped<IPersonalAccessTokenRepository<PersonalAccessToken>, PersonalAccessTokenRepository>();
        // Feature 017: plans and payments.
        services.AddScoped<ISubscriptionRepository<Subscription>, SubscriptionRepository>();
        services.AddScoped<IOrderRepository<Order>, OrderRepository>();
        services.AddScoped<IPaymentEventRepository<PaymentEvent>, PaymentEventRepository>();
        services.AddScoped<ISavedCardRepository<UserSavedCard>, SavedCardRepository>();
        // Teams (feature 016).
        services.AddScoped<ITeamMemberRepository<TeamMember>, TeamMemberRepository>();
        services.AddScoped<IBrandWritePermissionRepository<BrandWritePermission>, BrandWritePermissionRepository>();
        services.AddScoped<ITeamInviteRepository<TeamInvite>, TeamInviteRepository>();
        #endregion

        #region AppServices
        services.AddScoped<IImageAppService, ImageAppService>();
        services.AddScoped<IMailerSendAppService, MailerSendAppService>();
        // Feature 017: payment provider adapter (skill dotnet-asaas) and the per-account billing lock.
        services.AddScoped<IAsaasAppService, AsaasAppService>();
        services.AddScoped<IPaymentLockAppService, PaymentLockAppService>();
        services.AddScoped<IPasswordHashAppService, PasswordHashAppService>();
        // E-mail templates (feature 010): embedded files read once.
        services.AddSingleton<IEmailTemplateService>(sp =>
            new EmailTemplateService(sp.GetRequiredService<IOptions<FrontendSetting>>()));
        #endregion

        #region Domain Services
        services.AddScoped<ICampaignService, CampaignService>();
        services.AddScoped<ICampaignPerformanceService, CampaignPerformanceService>();
        services.AddScoped<IDashboardOverviewService, DashboardOverviewService>();
        services.AddScoped<ICampaignEntryService, CampaignEntryService>();
        services.AddScoped<IEntryCompletionService, EntryCompletionService>();
        services.AddScoped<IEntryAnswerService, EntryAnswerService>();
        services.AddScoped<IEntrySubmissionService, EntrySubmissionService>();
        services.AddScoped<INewsletterExportService, NewsletterExportService>();
        services.AddScoped<ICampaignFieldService, CampaignFieldService>();
        services.AddScoped<IClientService, ClientService>();
        services.AddScoped<IPrizeService, PrizeService>();
        services.AddScoped<IWinnerService, WinnerService>();
        services.AddScoped<IReferralService, ReferralService>();
        services.AddScoped<ISubmissionService, SubmissionService>();
        services.AddScoped<IWebhookService, WebhookService>();
        services.AddScoped<IBrandService, BrandService>();
        services.AddScoped<ICampaignImageCleanupService, CampaignImageCleanupService>();
        // Transactional e-mails, e-mail confirmation and invites (feature 010).
        services.AddScoped<IEmailNotificationService, EmailNotificationService>();
        services.AddScoped<IEmailConfirmationService, EmailConfirmationService>();
        services.AddScoped<IEmailInviteService, EmailInviteService>();
        // Personal access tokens (feature 013): used by the MCP server through the API.
        services.AddScoped<IAccessTokenService, AccessTokenService>();
        // Teams (feature 016): central access check (scoped: readable owners computed once per request),
        // team management and invites.
        services.AddScoped<IAccessService, AccessService>();
        // Feature 017: effective plan (30 s cache) and plan limits.
        services.AddScoped<IPlanService, PlanService>();
        services.AddScoped<IPlanLimitService, PlanLimitService>();
        // Feature 017: payments (skill pagamento-asaas). SecretProtector = AES-GCM of the saved card token.
        services.AddSingleton<ISecretProtector, SecretProtector>();
        services.AddScoped<IPaymentApplyService, PaymentApplyService>();
        services.AddScoped<IBillingService, BillingService>();
        services.AddScoped<IPaymentWebhookService, PaymentWebhookService>();
        services.AddScoped<IPaymentReconciliationService, PaymentReconciliationService>();
        services.AddScoped<ITeamService, TeamService>();
        services.AddScoped<ITeamInviteService, TeamInviteService>();
        // Development-only seed; invoked by "Viralt.API --seed" (refused outside Development).
        services.AddScoped<IDevSeedService, DevSeedService>();
        #endregion

        #region Validators (FluentValidation)
        services.AddValidatorsFromAssemblyContaining<CampaignEntryValidator>(ServiceLifetime.Scoped);
        #endregion

        #region GraphQL
        services.AddViraltGraphQL();
        #endregion

        return services;
    }

    /// <summary>
    /// Organizer authentication (skill dotnet-auth): JWT Bearer HS256, token issuing, AuthService
    /// and the <see cref="AUTH_RATE_LIMIT_POLICY"/> / <see cref="ENTRY_RATE_LIMIT_POLICY"/> /
    /// <see cref="ENTRY_UPLOAD_RATE_LIMIT_POLICY"/> / <see cref="EMAIL_RATE_LIMIT_POLICY"/> rate limit policies. Only the HTTP API calls it,
    /// so the background worker does not need <c>Jwt:Secret</c>.
    /// Fails fast (throws at startup) when <c>Jwt:Secret</c> is missing or shorter than 32 bytes.
    /// </summary>
    public static IServiceCollection AddViraltAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(JwtSettings.SECTION);
        var jwt = section.Get<JwtSettings>() ?? new JwtSettings();
        jwt.Validate();

        services.Configure<JwtSettings>(section);
        services.AddScoped<ITokenService, TokenService>();
        services.AddScoped<IAuthService, AuthService>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audience,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Secret)),
                    ValidAlgorithms = new[] { SecurityAlgorithms.HmacSha256 },
                    ClockSkew = TimeSpan.FromMinutes(1),
                    NameClaimType = "name",
                    RoleClaimType = "role"
                };
            });
        services.AddAuthorization();

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(AUTH_RATE_LIMIT_POLICY, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    // Client IP; behind the ingress it comes from X-Forwarded-For (UseForwardedHeaders).
                    httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = AUTH_RATE_LIMIT_PERMITS,
                        Window = AUTH_RATE_LIMIT_WINDOW,
                        QueueLimit = 0,
                        AutoReplenishment = true
                    }));
            options.AddPolicy(ENTRY_RATE_LIMIT_POLICY, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = ENTRY_RATE_LIMIT_PERMITS,
                        Window = ENTRY_RATE_LIMIT_WINDOW,
                        QueueLimit = 0,
                        AutoReplenishment = true
                    }));
            options.AddPolicy(ENTRY_UPLOAD_RATE_LIMIT_POLICY, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = ENTRY_UPLOAD_RATE_LIMIT_PERMITS,
                        Window = ENTRY_UPLOAD_RATE_LIMIT_WINDOW,
                        QueueLimit = 0,
                        AutoReplenishment = true
                    }));
            options.AddPolicy(PAYMENT_RATE_LIMIT_POLICY, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = PAYMENT_RATE_LIMIT_PERMITS,
                        Window = PAYMENT_RATE_LIMIT_WINDOW,
                        QueueLimit = 0,
                        AutoReplenishment = true
                    }));
            // "email" (feature 010): global limiter that only counts the endpoints marked with
            // [EmailRateLimit], so it stacks with their own policy (forgot-password: auth + email).
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
                httpContext.GetEndpoint()?.Metadata.GetMetadata<EmailRateLimitAttribute>() == null
                    ? RateLimitPartition.GetNoLimiter(string.Empty)
                    : RateLimitPartition.GetFixedWindowLimiter(
                        $"{EMAIL_RATE_LIMIT_POLICY}:{httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown"}",
                        _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = EMAIL_RATE_LIMIT_PERMITS,
                            Window = EMAIL_RATE_LIMIT_WINDOW,
                            QueueLimit = 0,
                            AutoReplenishment = true
                        }));
            options.OnRejected = async (context, cancellationToken) =>
            {
                context.HttpContext.Response.ContentType = "application/json";
                await context.HttpContext.Response.WriteAsync(
                    "{\"sucesso\":false,\"mensagem\":\"Muitas tentativas. Aguarde um minuto e tente novamente.\",\"erros\":[]}",
                    cancellationToken);
            };
        });

        return services;
    }

    /// <summary>
    /// Builds the S3 client from <see cref="S3Setting"/> without ever throwing because of missing or
    /// invalid configuration, so the API always starts. <see cref="S3Setting.Validate"/> runs on the
    /// first use, inside <see cref="ImageAppService"/>, with a clear message (constitution V,
    /// feature 007 research R1). Checksums are only computed/validated when the operation requires
    /// them (AWSSDK.S3 &gt;= 3.7.410 computes them by default, which MinIO/Spaces/R2 may refuse).
    /// </summary>
    private static IAmazonS3 CreateS3Client(S3Setting setting)
    {
        var config = new AmazonS3Config
        {
            // Compatibility with S3-compatible providers (MinIO, DigitalOcean Spaces, R2).
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED
        };
        // An invalid ServiceUrl is reported by S3Setting.Validate() on first use, not here.
        if (!string.IsNullOrWhiteSpace(setting.ServiceUrl)
            && Uri.TryCreate(setting.ServiceUrl.Trim(), UriKind.Absolute, out var serviceUri)
            && (serviceUri.Scheme == Uri.UriSchemeHttp || serviceUri.Scheme == Uri.UriSchemeHttps))
        {
            config.ServiceURL = setting.ServiceUrl.Trim();
            config.ForcePathStyle = true;
            config.AuthenticationRegion = string.IsNullOrWhiteSpace(setting.Region) ? "us-east-1" : setting.Region.Trim();
        }
        else
        {
            // Placeholder when Region is missing, so the app still starts; the AppService
            // rejects an empty Region before any request is sent.
            config.RegionEndpoint = string.IsNullOrWhiteSpace(setting.Region)
                ? RegionEndpoint.USEast1
                : RegionEndpoint.GetBySystemName(setting.Region.Trim());
        }

        var hasAccessKey = !string.IsNullOrWhiteSpace(setting.AccessKey);
        var hasSecretKey = !string.IsNullOrWhiteSpace(setting.SecretKey);

        AWSCredentials credentials;
        if (hasAccessKey && hasSecretKey)
            credentials = new BasicAWSCredentials(setting.AccessKey.Trim(), setting.SecretKey.Trim());
        else if (!hasAccessKey && !hasSecretKey)
            credentials = new DeferredCredentials(() => FallbackCredentialsFactory.GetCredentials());
        else
            credentials = new DeferredCredentials(() => throw new InvalidOperationException(
                "S3__AccessKey e S3__SecretKey devem ser informadas juntas (ou ambas vazias para usar a cadeia padrão de credenciais)."));

        return new AmazonS3Client(credentials, config);
    }

    /// <summary>
    /// Resolves the underlying credentials only on the first S3 request, so a missing credential
    /// chain does not break application startup or DI resolution.
    /// </summary>
    private sealed class DeferredCredentials : AWSCredentials
    {
        private readonly Lazy<AWSCredentials> _inner;

        public DeferredCredentials(Func<AWSCredentials> factory)
        {
            _inner = new Lazy<AWSCredentials>(factory, LazyThreadSafetyMode.PublicationOnly);
        }

        public override ImmutableCredentials GetCredentials() => _inner.Value.GetCredentials();

        public override Task<ImmutableCredentials> GetCredentialsAsync() => _inner.Value.GetCredentialsAsync();
    }
}
