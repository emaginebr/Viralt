using Viralt.DTO.Billing;

namespace Viralt.Domain.Exceptions;

/// <summary>
/// 403 <c>PLAN_LIMIT_REACHED</c> (feature 017, contracts/api-billing.md): the action is above the plan of
/// the owner of the account. Carries the limit kind (<see cref="PlanLimitKinds"/>), the usage, the
/// maximum of the plan and the cheapest plan that unlocks it.
/// </summary>
public class PlanLimitException : ForbiddenException
{
    public string Limit { get; }
    public int? Current { get; }
    public int? Max { get; }
    public string RequiredPlan { get; }

    public PlanLimitException(string message, string limit, int? current, int? max, string requiredPlan)
        : base(message, BillingCodes.PLAN_LIMIT_REACHED)
    {
        Limit = limit;
        Current = current;
        Max = max;
        RequiredPlan = requiredPlan;
    }
}
