namespace Viralt.DTO.Team;

/// <summary>Machine-readable codes of the team and invite rules (feature 016, contracts/api-team.md).</summary>
public static class TeamCodes
{
    /// <summary>400: invalid e-mail address in an e-mail invite.</summary>
    public const string INVALID_EMAIL = "INVALID_EMAIL";

    /// <summary>400: the owner invited the own e-mail.</summary>
    public const string CANNOT_INVITE_SELF = "CANNOT_INVITE_SELF";

    /// <summary>409: the person is already a member of the team.</summary>
    public const string ALREADY_MEMBER = "ALREADY_MEMBER";

    /// <summary>400: the team already has <c>Teams:MaxMembers</c> members.</summary>
    public const string TEAM_FULL = "TEAM_FULL";

    /// <summary>400: the owner already sent <c>Teams:MaxEmailInvitesPerDay</c> e-mail invites today.</summary>
    public const string TEAM_INVITE_LIMIT = "TEAM_INVITE_LIMIT";

    /// <summary>400: invite link options out of range (validity 1–<c>LinkInviteMaxDays</c> days, uses 1–100).</summary>
    public const string INVALID_INVITE_LINK = "INVALID_INVITE_LINK";

    /// <summary>404: invite missing or of another owner.</summary>
    public const string INVITE_NOT_FOUND = "INVITE_NOT_FOUND";

    /// <summary>404: the user is not a member of that team.</summary>
    public const string MEMBER_NOT_FOUND = "MEMBER_NOT_FOUND";

    /// <summary>404 (preview) / 400 (accept): invite missing, expired, revoked, already used or exhausted.</summary>
    public const string INVITE_INVALID = "INVITE_INVALID";

    /// <summary>400: e-mail invite opened by an account with another e-mail.</summary>
    public const string INVITE_EMAIL_MISMATCH = "INVITE_EMAIL_MISMATCH";

    /// <summary>400: the owner tried to accept an invite of the own team.</summary>
    public const string CANNOT_JOIN_OWN_TEAM = "CANNOT_JOIN_OWN_TEAM";
}
