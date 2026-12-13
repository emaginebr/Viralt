using HotChocolate.Types.Pagination;
using Microsoft.Extensions.DependencyInjection;
using Viralt.GraphQL.Public.Types;
using Viralt.GraphQL.Types;

namespace Viralt.GraphQL;

public static class GraphQLServiceExtensions
{
    /// <summary>Maximum field cost of an operation (HotChocolate default: 1000).</summary>
    public const double MaxFieldCost = 5000;

    /// <summary>Maximum type cost of an operation (HotChocolate default: 1000).</summary>
    public const double MaxTypeCost = 5000;

    public static IServiceCollection AddViraltGraphQL(this IServiceCollection services)
    {
        services
            .AddGraphQLServer()
            .AddDiagnosticEventListener<GraphQLErrorLogger>()
            // Required by [Authorize] on AdminQuery (uses the ASP.NET Core JWT Bearer identity).
            .AddAuthorization()
            .AddQueryType()
            .AddTypeExtension<Admin.AdminQuery>()
            .AddTypeExtension<Public.PublicQuery>()
            .AddType<CampaignEntryType>()
            .AddType<ClientEntryType>()
            .AddType<CampaignFieldType>()
            .AddType<PrizeType>()
            .AddType<WinnerType>()
            .AddType<SubmissionType>()
            .AddType<CampaignPublicType>()
            .AddType<ClientPublicType>()
            // Computed image URLs (feature 007), shared by the Admin and Public queries.
            .AddTypeExtension<CampaignImageExtension>()
            .AddTypeExtension<PrizeImageExtension>()
            // Feature 014: public brand of the campaign and targets resolved from the brand profiles.
            .AddTypeExtension<CampaignBrandExtension>()
            .AddDataLoader<BrandByIdDataLoader>()
            // Feature 016 (research R9): owner/access/createdByUserId, only for users that read the campaign.
            .AddTypeExtension<CampaignAccessExtension>()
            .AddDataLoader<CampaignAccessDataLoader>()
            .AddDataLoader<BrandByCampaignDataLoader>()
            // Feature 017: "Feito com Viralt" badge from the plan of the campaign owner (public and admin).
            .AddTypeExtension<CampaignBadgeExtension>()
            .AddDataLoader<ViraltBadgeByCampaignDataLoader>()
            .ModifyPagingOptions(opt =>
            {
                opt.MaxPageSize = 50;
                opt.DefaultPageSize = 10;
                opt.IncludeTotalCount = true;
            })
            // Cost analysis (HC0047): the defaults (1000/1000) are exceeded by the real panel list
            // (campaigns take 50 with brand + profiles ≈ 1071). The panel and public queries stay
            // well below these limits (see Viralt.Tests/GraphQL/GraphQLCostTests).
            .ModifyCostOptions(o =>
            {
                o.MaxFieldCost = MaxFieldCost;
                o.MaxTypeCost = MaxTypeCost;
                o.EnforceCostLimits = true;
            })
            .AddFiltering()
            .AddSorting()
            .AddProjections()
            .ModifyRequestOptions(opt => opt.IncludeExceptionDetails = true);

        return services;
    }
}
