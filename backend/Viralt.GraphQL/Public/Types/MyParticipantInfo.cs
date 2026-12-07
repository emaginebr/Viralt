namespace Viralt.GraphQL.Public.Types;

/// <summary><c>myParticipant(token)</c> (feature 010): state of the participant of the secret token.</summary>
public class MyParticipantInfo
{
    public bool EmailVerified { get; set; }
}

/// <summary>
/// <c>myInvites(token)</c> (feature 010): invites sent by the participant. The friend's e-mail is
/// always partially hidden (<c>an***@gmail.com</c>), never complete.
/// </summary>
public class MyInviteInfo
{
    public string MaskedEmail { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public bool Registered { get; set; }
}
