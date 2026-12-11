using System;

namespace Viralt.API.Auth;

/// <summary>
/// Feature 016 (research R6): authenticated action that an account with an unconfirmed e-mail may still
/// call (profile, password, confirmation). Every other authenticated action is refused by
/// <see cref="RequireConfirmedEmailFilter"/> with 403 <c>EMAIL_NOT_CONFIRMED</c>.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public sealed class AllowUnconfirmedEmailAttribute : Attribute
{
}
