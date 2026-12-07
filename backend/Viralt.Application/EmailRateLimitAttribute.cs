using System;

namespace Viralt.Application;

/// <summary>
/// Puts the endpoint under the <see cref="Startup.EMAIL_RATE_LIMIT_POLICY"/> limit (feature 010,
/// research R10: 10 requests/min per IP, one counter shared by every marked route). It is applied by
/// the global limiter, so it adds to the endpoint's own <c>[EnableRateLimiting]</c> policy (ASP.NET
/// accepts only one of those per endpoint; <c>forgot-password</c> needs <c>auth</c> + <c>email</c>).
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public sealed class EmailRateLimitAttribute : Attribute
{
}
