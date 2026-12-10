using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Utils;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.API.Services;

/// <summary>
/// E-mail <c>access-token-expiring</c> 7 days before a personal access token expires (feature 013,
/// research R8). Runs at startup and then every hour. Each token is marked with a conditional
/// <c>UPDATE … WHERE expiry_notice_sent_at IS NULL</c> <b>before</b> the e-mail, so it is sent once
/// even with several replicas; a send failure is only logged (never retried, never with link or
/// token). Tokens with a total lifetime of <see cref="PersonalAccessToken.MIN_LIFETIME_FOR_NOTICE_DAYS"/>
/// days or less get no notice (the "7 days" shortcut ends at the end of the day); revoked and expired
/// tokens neither.
/// </summary>
public class AccessTokenExpiryNoticeService : BackgroundService
{
    public static readonly TimeSpan INTERVAL = TimeSpan.FromHours(1);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<AccessTokenExpiryNoticeService> _logger;

    public AccessTokenExpiryNoticeService(
        IServiceScopeFactory scopeFactory,
        TimeProvider timeProvider = null,
        ILogger<AccessTokenExpiryNoticeService> logger = null)
    {
        _scopeFactory = scopeFactory;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _logger = logger ?? NullLogger<AccessTokenExpiryNoticeService>.Instance;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(INTERVAL, _timeProvider);
        do
        {
            try
            {
                await RunOnceAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                // Never stops the API (database down, configuration missing...): tries again next hour.
                _logger.LogError(ex, "Falha ao verificar os tokens de acesso perto de expirar.");
            }
        }
        while (await WaitNextAsync(timer, stoppingToken));
    }

    /// <summary>One pass: returns how many e-mails were accepted by the provider.</summary>
    public async Task<int> RunOnceAsync(CancellationToken cancellationToken = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var tokenRepository = scope.ServiceProvider.GetRequiredService<IPersonalAccessTokenRepository<PersonalAccessToken>>();
        var userRepository = scope.ServiceProvider.GetRequiredService<IUserRepository<User>>();
        var notificationService = scope.ServiceProvider.GetRequiredService<IEmailNotificationService>();

        var now = DbClock.UtcNow(_timeProvider);
        var pending = await tokenRepository.ListPendingExpiryNoticeAsync(
            now, now.Add(PersonalAccessToken.EXPIRING_WINDOW), PersonalAccessToken.MIN_LIFETIME_FOR_NOTICE);

        var sent = 0;
        foreach (var token in pending)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                // Marked first: another replica (or a later pass) never sends it again.
                if (!await tokenRepository.TryMarkExpiryNoticeAsync(token.PatId, now))
                    continue;

                var user = await userRepository.GetByIdAsync(token.UserId);
                if (user == null || !user.IsActive || string.IsNullOrWhiteSpace(user.Email))
                    continue;

                var days = Math.Max(1, (int)Math.Ceiling((token.ExpiresAt - now).TotalDays));
                if (await notificationService.SendAccessTokenExpiringAsync(user, token, days))
                    sent++;
                else
                    _logger.LogWarning("Aviso de expiração do token de acesso {PatId} não enviado.", token.PatId);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Falha no aviso de expiração do token de acesso {PatId}.", token.PatId);
            }
        }
        return sent;
    }

    private static async Task<bool> WaitNextAsync(PeriodicTimer timer, CancellationToken stoppingToken)
    {
        try
        {
            return await timer.WaitForNextTickAsync(stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }
}
