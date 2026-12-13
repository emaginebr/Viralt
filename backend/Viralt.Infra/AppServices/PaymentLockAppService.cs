using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using Viralt.Infra.Context;
using Viralt.Infra.Interfaces.AppServices;

namespace Viralt.Infra.AppServices;

/// <summary>
/// Billing lock per account with a PostgreSQL session advisory lock on a dedicated connection
/// (<c>pg_try_advisory_lock(class, userId)</c>): a double click — on this replica or another — finds the
/// lock taken and gets <c>null</c>. Disposing the handle unlocks and closes the connection (closing alone
/// already releases the lock if the unlock fails).
/// </summary>
public class PaymentLockAppService : IPaymentLockAppService
{
    /// <summary>First key of the advisory lock: namespace of the billing locks ("VRTB").</summary>
    public const int LOCK_CLASS = 0x56525442;

    private readonly ViraltContext _context;
    private readonly ILogger<PaymentLockAppService> _logger;

    public PaymentLockAppService(ViraltContext context, ILogger<PaymentLockAppService> logger = null)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<IAsyncDisposable> TryAcquireAsync(long userId, CancellationToken cancellationToken = default)
    {
        var connectionString = _context.Database.GetConnectionString();
        var connection = new NpgsqlConnection(connectionString);
        try
        {
            await connection.OpenAsync(cancellationToken);
            await using var command = new NpgsqlCommand("SELECT pg_try_advisory_lock(@class, @key)", connection);
            command.Parameters.AddWithValue("class", LOCK_CLASS);
            command.Parameters.AddWithValue("key", unchecked((int)userId));
            var acquired = (bool)(await command.ExecuteScalarAsync(cancellationToken) ?? false);
            if (acquired)
                return new Handle(connection, userId, _logger);
            await connection.DisposeAsync();
            return null;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    private sealed class Handle : IAsyncDisposable
    {
        private readonly NpgsqlConnection _connection;
        private readonly long _userId;
        private readonly ILogger _logger;

        public Handle(NpgsqlConnection connection, long userId, ILogger logger)
        {
            _connection = connection;
            _userId = userId;
            _logger = logger;
        }

        public async ValueTask DisposeAsync()
        {
            try
            {
                await using var command = new NpgsqlCommand("SELECT pg_advisory_unlock(@class, @key)", _connection);
                command.Parameters.AddWithValue("class", LOCK_CLASS);
                command.Parameters.AddWithValue("key", unchecked((int)_userId));
                await command.ExecuteScalarAsync();
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "Billing lock of user {UserId} not released explicitly (closing the connection releases it).", _userId);
            }
            finally
            {
                await _connection.DisposeAsync();
            }
        }
    }
}
