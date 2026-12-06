using HotChocolate;
using HotChocolate.Execution;
using HotChocolate.Types;
using Microsoft.Extensions.DependencyInjection;
using Viralt.GraphQL;
using Viralt.GraphQL.Types;

namespace Viralt.Tests.GraphQL;

/// <summary>
/// T022 (feature 008, contracts/api.md) — the GraphQL <see cref="CampaignEntryType"/> never exposes the
/// private secret code (<c>entryValue</c>) nor <c>externalProvider</c>/<c>externalEntryId</c>, and exposes
/// <c>eventStartAt</c>/<c>eventEndAt</c>. The real schema (<see cref="GraphQLServiceExtensions.AddViraltGraphQL"/>)
/// is built and the type's fields are inspected.
/// </summary>
public class CampaignEntryTypeTests
{
    private static async Task<ObjectType> BuildCampaignEntryTypeAsync()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddViraltGraphQL();
        await using var provider = services.BuildServiceProvider();
        var executor = await provider.GetRequestExecutorAsync();
        return executor.Schema.Types.OfType<ObjectType>().Single(t => t is CampaignEntryType);
    }

    [Fact]
    public async Task Schema_ShouldNotExposePrivateFields_OnCampaignEntry()
    {
        var type = await BuildCampaignEntryTypeAsync();
        var fields = type.Fields.Select(f => f.Name).ToList();

        Assert.DoesNotContain("entryValue", fields);
        Assert.DoesNotContain("externalProvider", fields);
        Assert.DoesNotContain("externalEntryId", fields);
        Assert.DoesNotContain("clientEntries", fields);
    }

    [Fact]
    public async Task Schema_ShouldExposeContractFields_OnCampaignEntry()
    {
        var type = await BuildCampaignEntryTypeAsync();
        var fields = type.Fields.Select(f => f.Name).ToHashSet();

        foreach (var name in new[]
                 {
                     "entryId", "entryType", "title", "entries", "daily", "mandatory", "unlockAfterPoints",
                     "sortOrder", "icon", "targetUrl", "entryLabel", "instructions", "eventStartAt", "eventEndAt"
                 })
        {
            Assert.Contains(name, fields);
        }
    }

    [Fact]
    public async Task Schema_ShouldNotHaveEntryValueAnywhere_OnCampaignEntryTypes()
    {
        // No object type bound to CampaignEntry (public or admin) may carry the secret code.
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddViraltGraphQL();
        await using var provider = services.BuildServiceProvider();
        var executor = await provider.GetRequestExecutorAsync();

        var entryTypes = executor.Schema.Types.OfType<ObjectType>()
            .Where(t => t.RuntimeType == typeof(Viralt.Domain.Models.CampaignEntry))
            .ToList();

        Assert.NotEmpty(entryTypes);
        Assert.All(entryTypes, t => Assert.DoesNotContain(t.Fields, f => f.Name == "entryValue"));
    }
}
