namespace Viralt.DTO.Access;

/// <summary>Machine-readable codes of the access rules (feature 016, contracts/access-matrix.md).</summary>
public static class AccessCodes
{
    /// <summary>403: the user reads the brand/campaign but has no write permission (write or personal data).</summary>
    public const string ACCESS_WRITE_REQUIRED = "ACCESS_WRITE_REQUIRED";

    /// <summary>403: action reserved to the brand/team owner, attempted by a team member.</summary>
    public const string ACCESS_OWNER_REQUIRED = "ACCESS_OWNER_REQUIRED";

    /// <summary>403: account e-mail not confirmed (whole panel API, admin GraphQL and MCP).</summary>
    public const string EMAIL_NOT_CONFIRMED = "EMAIL_NOT_CONFIRMED";
}

/// <summary>Values of <see cref="AccessInfo.Role"/>.</summary>
public static class AccessRoles
{
    public const string OWNER = "owner";
    public const string WRITER = "writer";
    public const string READER = "reader";
}

/// <summary>Role of a user on a brand (and on the campaigns of the brand).</summary>
public enum BrandRole
{
    /// <summary>Not the owner nor a member of the owner's team (→ 404).</summary>
    None = 0,
    /// <summary>Team member without write permission on the brand.</summary>
    Reader = 1,
    /// <summary>Team member with write permission on the brand.</summary>
    Writer = 2,
    /// <summary>Owner of the brand.</summary>
    Owner = 3
}

/// <summary>Level required by an action (contracts/access-matrix.md: R, W, P, O).</summary>
public enum AccessLevel
{
    Read = 1,
    Write = 2,
    PersonalData = 3,
    Owner = 4
}
