namespace Viralt.DTO.Settings
{
    /// <summary>Team limits (section <c>Teams</c>, env vars <c>Teams__*</c>, feature 016). Values ≤ 0 fall back to the defaults.</summary>
    public class TeamSettings
    {
        public const string SECTION = "Teams";

        public const int DEFAULT_MAX_MEMBERS = 20;
        public const int DEFAULT_EMAIL_INVITE_DAYS = 7;
        public const int DEFAULT_MAX_EMAIL_INVITES_PER_DAY = 30;
        public const int DEFAULT_LINK_INVITE_MAX_DAYS = 30;

        /// <summary>Maximum members per team (default 20).</summary>
        public int MaxMembers { get; set; } = DEFAULT_MAX_MEMBERS;

        /// <summary>Validity of an e-mail invite in days (default 7).</summary>
        public int EmailInviteDays { get; set; } = DEFAULT_EMAIL_INVITE_DAYS;

        /// <summary>E-mail invites an owner may send per day (UTC), default 30.</summary>
        public int MaxEmailInvitesPerDay { get; set; } = DEFAULT_MAX_EMAIL_INVITES_PER_DAY;

        /// <summary>Maximum validity of an invite link in days (default 30).</summary>
        public int LinkInviteMaxDays { get; set; } = DEFAULT_LINK_INVITE_MAX_DAYS;

        public int EffectiveMaxMembers => MaxMembers > 0 ? MaxMembers : DEFAULT_MAX_MEMBERS;
        public int EffectiveEmailInviteDays => EmailInviteDays > 0 ? EmailInviteDays : DEFAULT_EMAIL_INVITE_DAYS;
        public int EffectiveMaxEmailInvitesPerDay => MaxEmailInvitesPerDay > 0 ? MaxEmailInvitesPerDay : DEFAULT_MAX_EMAIL_INVITES_PER_DAY;
        public int EffectiveLinkInviteMaxDays => LinkInviteMaxDays > 0 ? LinkInviteMaxDays : DEFAULT_LINK_INVITE_MAX_DAYS;
    }
}
