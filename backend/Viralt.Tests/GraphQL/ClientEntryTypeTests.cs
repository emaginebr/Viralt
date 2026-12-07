using HotChocolate;
using HotChocolate.Execution;
using HotChocolate.Types;
using Microsoft.Extensions.DependencyInjection;
using Viralt.GraphQL;
using Viralt.GraphQL.Types;

namespace Viralt.Tests.GraphQL;

/// <summary>
/// T022/T030 (feature 009, research R12, contracts/api.md §8) — the type of <c>myEntries(token)</c>
/// exposes the moderation state (<c>status</c>, <c>rejectionReason</c>, <c>reviewedAt</c>) and never the
/// private storage key (<c>fileKey</c>), the detected type (<c>fileContentType</c>) nor the survey
/// snapshot (<c>answerData</c>), in any object type bound to <c>ClientEntry</c>. Feature 009 fields of
/// <see cref="CampaignEntryType"/> are covered here as well.
/// </summary>
public class ClientEntryTypeTests
{
    private static async Task<ISchema> BuildSchemaAsync()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddViraltGraphQL();
        await using var provider = services.BuildServiceProvider();
        var executor = await provider.GetRequestExecutorAsync();
        return executor.Schema;
    }

    [Fact]
    public async Task Schema_ShouldNotExposePrivateSubmissionFields_OnClientEntry()
    {
        var schema = await BuildSchemaAsync();

        var types = schema.Types.OfType<ObjectType>()
            .Where(t => t.RuntimeType == typeof(Viralt.Domain.Models.ClientEntry))
            .ToList();

        Assert.NotEmpty(types);
        Assert.Contains(types, t => t is ClientEntryType);
        Assert.All(types, t =>
        {
            var fields = t.Fields.Select(f => f.Name).ToList();
            Assert.DoesNotContain("fileKey", fields);
            Assert.DoesNotContain("fileContentType", fields);
            Assert.DoesNotContain("answerData", fields);
        });
    }

    [Fact]
    public async Task Schema_ShouldExposeModerationState_OnClientEntry()
    {
        var schema = await BuildSchemaAsync();
        var type = schema.Types.OfType<ObjectType>().Single(t => t is ClientEntryType);
        var fields = type.Fields.Select(f => f.Name).ToHashSet();

        foreach (var name in new[] { "clientEntryId", "entryId", "status", "rejectionReason", "reviewedAt", "completedAt", "entriesEarned" })
            Assert.Contains(name, fields);
        Assert.IsType<NonNullType>(type.Fields["status"].Type);
    }

    [Fact]
    public async Task MyEntries_ShouldReturnClientEntryType()
    {
        var schema = await BuildSchemaAsync();

        var myEntries = schema.QueryType.Fields["myEntries"];

        Assert.Equal("ClientEntry", myEntries.Type.NamedType().Name);
        Assert.IsType<ClientEntryType>(myEntries.Type.NamedType());
    }

    [Fact]
    public async Task Schema_ShouldExposeLevel3Fields_OnCampaignEntryWithoutEntryValue()
    {
        var schema = await BuildSchemaAsync();
        var type = schema.Types.OfType<ObjectType>().Single(t => t is CampaignEntryType);
        var fields = type.Fields.Select(f => f.Name).ToHashSet();

        Assert.Contains("referralLimit", fields);
        Assert.Contains("minPreviousCampaigns", fields);
        Assert.Contains("surveyData", fields);
        Assert.DoesNotContain("entryValue", fields);
        Assert.DoesNotContain("externalProvider", fields);
        Assert.DoesNotContain("externalEntryId", fields);
        Assert.IsNotType<NonNullType>(type.Fields["referralLimit"].Type);
        Assert.IsNotType<NonNullType>(type.Fields["minPreviousCampaigns"].Type);
        Assert.Equal("String", type.Fields["surveyData"].Type.NamedType().Name);
    }
}
