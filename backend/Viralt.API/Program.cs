using System;
using System.Linq;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Services;
using Viralt.Infra.Context;

namespace Viralt.API
{
    public class Program
    {
        public const string MIGRATE_ON_STARTUP_KEY = "Database:MigrateOnStartup";

        public const string SEED_ARG = "--seed";
        public const string SEED_ONLY_ARG = "--seed-only";

        /// <summary>
        /// <c>--seed</c>: runs the development seed (T040) and keeps serving.
        /// <c>--seed-only</c>: runs the seed and exits. Both are refused (exit code 1) unless
        /// <c>ASPNETCORE_ENVIRONMENT=Development</c>.
        /// </summary>
        public static int Main(string[] args)
        {
            var seed = args.Any(a => a == SEED_ARG || a == SEED_ONLY_ARG);
            var seedOnly = args.Contains(SEED_ONLY_ARG);
            // Removed before the host sees them: the command-line config provider expects key=value.
            var hostArgs = args.Where(a => a != SEED_ARG && a != SEED_ONLY_ARG).ToArray();

            var host = CreateHostBuilder(hostArgs).Build();
            MigrateDatabaseIfEnabled(host);

            if (seed && !RunDevSeed(host))
                return 1;
            if (seedOnly)
                return 0;

            host.Run();
            return 0;
        }

        public static bool RunDevSeed(IHost host)
        {
            var environment = host.Services.GetRequiredService<IHostEnvironment>();
            var logger = host.Services.GetRequiredService<ILogger<Program>>();
            if (!environment.IsDevelopment())
            {
                logger.LogError("O seed de desenvolvimento só roda com ASPNETCORE_ENVIRONMENT=Development (atual: {Environment}).",
                    environment.EnvironmentName);
                return false;
            }

            using var scope = host.Services.CreateScope();
            var result = scope.ServiceProvider.GetRequiredService<IDevSeedService>().SeedAsync().GetAwaiter().GetResult();
            logger.LogInformation(
                "Seed concluído: usuário {UserId} ({Email}), campanha {CampaignId} (/{Slug}), {Prizes} prêmios, {Entries} ações, " +
                "{Participants} participantes, {Submissions} envio(s), {Winners} ganhador(es).",
                result.UserId, DevSeedService.DEMO_EMAIL, result.CampaignId, result.CampaignSlug, result.Prizes, result.Entries,
                result.Participants, result.Submissions, result.Winners);
            return true;
        }

        /// <summary>
        /// Applies pending EF Core migrations when <c>Database:MigrateOnStartup=true</c>
        /// (default <c>false</c>; <c>true</c> in the cluster, research R9). A failure stops the
        /// startup, so the pod never serves traffic against an outdated schema.
        /// </summary>
        public static void MigrateDatabaseIfEnabled(IHost host)
        {
            var configuration = host.Services.GetRequiredService<IConfiguration>();
            if (!configuration.GetValue(MIGRATE_ON_STARTUP_KEY, false))
                return;

            using var scope = host.Services.CreateScope();
            var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
            var context = scope.ServiceProvider.GetRequiredService<ViraltContext>();

            logger.LogInformation("Database:MigrateOnStartup=true, aplicando migrations pendentes...");
            try
            {
                context.Database.Migrate();
                logger.LogInformation("Migrations aplicadas.");
            }
            catch (Exception ex)
            {
                logger.LogCritical(ex, "Falha ao aplicar as migrations no startup.");
                throw;
            }
        }

        // Kestrel serves plain HTTP (port from ASPNETCORE_HTTP_PORTS / ASPNETCORE_URLS, 8080 in the
        // container); TLS terminates outside (Cloudflare / ingress).
        public static IHostBuilder CreateHostBuilder(string[] args) =>
            Host.CreateDefaultBuilder(args)
                .ConfigureWebHostDefaults(webBuilder =>
                {
                    webBuilder.UseStartup<Startup>();
                });
    }
}
