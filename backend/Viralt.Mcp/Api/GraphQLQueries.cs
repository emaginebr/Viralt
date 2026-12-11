using System.Text;

namespace Viralt.Mcp.Api;

/// <summary>
/// Fixed GraphQL documents of the tools (research R6): the assistant never sends GraphQL. Field
/// selections follow the admin queries used by the panel (<c>frontend/src/Services/*</c>). The single
/// schema hides <c>userId</c>, <c>password</c>, <c>geoCountries</c>, <c>welcomeEmailSubject</c> and
/// <c>welcomeEmailBody</c> on <c>Campaign</c>, <c>couponCode</c> on <c>Prize</c>, <c>entryValue</c> on
/// <c>CampaignEntry</c> and <c>email</c>/<c>phone</c>/<c>ipAddress</c>/<c>userAgent</c>/<c>birthday</c>/<c>token</c>
/// on <c>Client</c>. Feature 014: <c>Campaign.brand</c> is the public brand (name, logo, website, profiles;
/// <c>contactEmail</c> only when shown) and <c>CampaignEntry.targetUrl</c> comes resolved from the brand
/// when <c>useBrandProfile</c> is true. Feature 015: the campaign logo is always the brand logo
/// (<c>logoImageUrl</c>); the legacy <c>logoImage</c> column is not read. <c>campaignById</c>/<c>campaignBySlug</c>/<c>clientById</c> return lists (first item
/// or none). Offset lists (<c>campaigns</c>, <c>clientsByCampaign</c>) accept at most 50 items per call.
/// </summary>
public static class GraphQLQueries
{
    public const string CAMPAIGN_FIELDS = """
        campaignId
        title
        description
        startTime
        endTime
        status
        nameRequired
        emailRequired
        phoneRequired
        minAge
        bgImage
        topImage
        youtubeUrl
        customCss
        minEntry
        slug
        timezone
        maxEntriesPerUser
        winnerCount
        isPublished
        themePrimaryColor
        themeSecondaryColor
        themeBgColor
        themeFont
        termsUrl
        redirectUrl
        welcomeEmailEnabled
        blockVpn
        requireEmailVerification
        entryType
        totalEntries
        totalParticipants
        viewCount
        gaTrackingId
        fbPixelId
        tiktokPixelId
        gtmId
        brandId
        brand {
          brandId
          name
          logoImageUrl
          websiteUrl
          contactEmail
          profiles {
            network
            url
            label
          }
        }
        language
        logoImageUrl
        topImageUrl
        bgImageUrl
        bgImageMode
        bgOverlay
        owner {
          userId
          name
        }
        access {
          role
          canWrite
          canViewPersonalData
        }
        createdByUserId
        """;

    /// <summary>Summary of a campaign in <c>campaigns_list</c>.</summary>
    public const string CAMPAIGN_SUMMARY_FIELDS = """
        campaignId
        title
        slug
        status
        isPublished
        entryType
        startTime
        endTime
        timezone
        winnerCount
        totalParticipants
        totalEntries
        viewCount
        language
        brandId
        brand {
          brandId
          name
        }
        owner {
          userId
          name
        }
        access {
          role
          canWrite
        }
        """;

    public const string CAMPAIGN_ENTRY_FIELDS = """
        entryId
        campaignId
        entryType
        title
        entries
        daily
        mandatory
        unlockAfterPoints
        sortOrder
        targetUrl
        useBrandProfile
        icon
        entryLabel
        instructions
        requireVerification
        eventStartAt
        eventEndAt
        referralLimit
        minPreviousCampaigns
        surveyData
        minMentions
        """;

    public const string CAMPAIGN_FIELD_FIELDS = """
        fieldId
        campaignId
        fieldType
        title
        required
        """;

    public const string PRIZE_FIELDS = """
        prizeId
        campaignId
        title
        description
        image
        imageUrl
        quantity
        prizeType
        sortOrder
        minEntriesRequired
        """;

    public const string CLIENT_FIELDS = """
        clientId
        campaignId
        createdAt
        name
        status
        referralToken
        referredByClientId
        countryCode
        totalEntries
        emailVerified
        isWinner
        isDisqualified
        """;

    public const string WINNER_FIELDS = """
        winnerId
        campaignId
        clientId
        prizeId
        selectedAt
        selectionMethod
        notified
        claimed
        claimData
        """;

    private const string CAMPAIGN_DETAIL = $$"""
        {{CAMPAIGN_FIELDS}}
        campaignEntries {
        {{CAMPAIGN_ENTRY_FIELDS}}
        }
        campaignFields {
        {{CAMPAIGN_FIELD_FIELDS}}
        }
        prizes {
        {{PRIZE_FIELDS}}
        }
        """;

    /// <summary><c>campaign_get</c> by id: campaign + entries, registration fields and prizes.</summary>
    public const string CAMPAIGN_BY_ID = $$"""
        query McpCampaignById($id: Long!) {
          campaignById(id: $id) {
        {{CAMPAIGN_DETAIL}}
          }
        }
        """;

    /// <summary><c>campaign_get</c> by slug.</summary>
    public const string CAMPAIGN_BY_SLUG = $$"""
        query McpCampaignBySlug($slug: String!) {
          campaignBySlug(slug: $slug) {
        {{CAMPAIGN_DETAIL}}
          }
        }
        """;

    /// <summary>Registration fields of a campaign (patch of <c>field_update</c>).</summary>
    public const string CAMPAIGN_FIELDS_BY_CAMPAIGN = $$"""
        query McpCampaignFields($id: Long!) {
          campaignById(id: $id) {
            campaignId
            campaignFields {
        {{CAMPAIGN_FIELD_FIELDS}}
            }
          }
        }
        """;

    /// <summary><c>prizes_list</c>; <c>campaignById</c> tells "not owned" from "no prizes".</summary>
    public const string PRIZES_BY_CAMPAIGN = $$"""
        query McpPrizes($campaignId: Long!) {
          campaignById(id: $campaignId) { campaignId }
          prizesByCampaign(campaignId: $campaignId) {
        {{PRIZE_FIELDS}}
          }
        }
        """;

    /// <summary><c>winners_list</c>, most recent first.</summary>
    public const string WINNERS_BY_CAMPAIGN = $$"""
        query McpWinners($campaignId: Long!) {
          campaignById(id: $campaignId) { campaignId }
          winnersByCampaign(campaignId: $campaignId) {
        {{WINNER_FIELDS}}
          }
        }
        """;

    /// <summary><c>participant_get</c>.</summary>
    public const string CLIENT_BY_ID = $$"""
        query McpClientById($id: Long!) {
          clientById(id: $id) {
        {{CLIENT_FIELDS}}
          }
        }
        """;

    /// <summary><c>campaign_get_analytics</c> (the analytics of a campaign of another owner are zeros: checked through <c>campaignById</c>).</summary>
    public const string CAMPAIGN_ANALYTICS = """
        query McpCampaignAnalytics($campaignId: Long!) {
          campaignById(id: $campaignId) { campaignId title }
          campaignAnalytics(campaignId: $campaignId) {
            totalParticipants
            totalEntries
            totalViews
            conversionRate
            referralCount
          }
        }
        """;

    /// <summary><c>dashboard_get_analytics</c>.</summary>
    public const string DASHBOARD_ANALYTICS = """
        query McpDashboardAnalytics {
          dashboardAnalytics {
            activeCampaigns
            totalParticipantsAll
            totalEntriesAll
          }
        }
        """;

    /// <summary>
    /// <c>campaigns_list</c>: newest first, optional filters by text (<c>title</c> or <c>slug</c>
    /// contains <c>$search</c>, case-sensitive) and <c>status</c>. Only the declared variables are used.
    /// </summary>
    public static string CampaignsList(bool search, bool status, bool brand = false)
    {
        var declarations = new StringBuilder("$skip: Int, $take: Int");
        var filters = new List<string>();
        if (search)
        {
            declarations.Append(", $search: String!");
            filters.Add("{ or: [ { title: { contains: $search } }, { slug: { contains: $search } } ] }");
        }
        if (status)
        {
            declarations.Append(", $status: Int!");
            filters.Add("{ status: { eq: $status } }");
        }
        if (brand)
        {
            // Feature 015: campaigns of one brand (brandId is filterable in the admin campaigns query).
            declarations.Append(", $brandId: Long!");
            filters.Add("{ brandId: { eq: $brandId } }");
        }

        var where = filters.Count == 0 ? string.Empty : $", where: {{ and: [ {string.Join(", ", filters)} ] }}";
        return $$"""
            query McpCampaigns({{declarations}}) {
              campaigns(skip: $skip, take: $take{{where}}) {
                items {
            {{CAMPAIGN_SUMMARY_FIELDS}}
                }
                totalCount
              }
            }
            """;
    }

    /// <summary>Participant ordering of <c>participants_list</c>.</summary>
    public enum ClientOrder
    {
        /// <summary>Resolver default: newest registration first.</summary>
        Recent,
        /// <summary>Most points (<c>totalEntries</c>) first; ties by oldest registration.</summary>
        Points
    }

    /// <summary>
    /// <c>participants_list</c> / <c>participants_leaderboard</c>: <c>clientsByCampaign</c> with optional
    /// filters (name contains <c>$search</c>, case-sensitive; <c>isWinner</c>; <c>isDisqualified</c>;
    /// <c>emailVerified</c>) and ordering. Also selects <c>campaignById</c> to tell "not owned" from "empty".
    /// </summary>
    public static string ClientsByCampaign(bool search, bool isWinner, bool isDisqualified, bool emailVerified, ClientOrder order)
    {
        var declarations = new StringBuilder("$campaignId: Long!, $skip: Int, $take: Int");
        var filters = new List<string>();
        if (search)
        {
            declarations.Append(", $search: String!");
            filters.Add("{ name: { contains: $search } }");
        }
        if (isWinner)
        {
            declarations.Append(", $isWinner: Boolean!");
            filters.Add("{ isWinner: { eq: $isWinner } }");
        }
        if (isDisqualified)
        {
            declarations.Append(", $isDisqualified: Boolean!");
            filters.Add("{ isDisqualified: { eq: $isDisqualified } }");
        }
        if (emailVerified)
        {
            declarations.Append(", $emailVerified: Boolean!");
            filters.Add("{ emailVerified: { eq: $emailVerified } }");
        }

        var where = filters.Count == 0 ? string.Empty : $", where: {{ and: [ {string.Join(", ", filters)} ] }}";
        var orderBy = order == ClientOrder.Points ? ", order: [ { totalEntries: DESC }, { createdAt: ASC } ]" : string.Empty;
        return $$"""
            query McpClients({{declarations}}) {
              campaignById(id: $campaignId) { campaignId }
              clientsByCampaign(campaignId: $campaignId, skip: $skip, take: $take{{where}}{{orderBy}}) {
                items {
            {{CLIENT_FIELDS}}
                }
                totalCount
              }
            }
            """;
    }
}
