namespace Viralt.DTO.Settings
{
    /// <summary>Business rules of the payments (section <c>Payments</c>, feature 017, skill <c>pagamento-asaas</c>).</summary>
    public class PaymentSettings
    {
        public const string SECTION = "Payments";

        public const int DEFAULT_PIX_EXPIRATION_HOURS = 24;
        public const int DEFAULT_BOLETO_DUE_DAYS = 3;
        public const int DEFAULT_PLAN_PERIOD_DAYS = 30;
        public const int DEFAULT_GRACE_DAYS = 7;
        public const int DEFAULT_RENEWAL_NOTICE_DAYS = 5;
        public const int DEFAULT_OVERDUE_SECOND_NOTICE_DAYS = 3;
        public const decimal DEFAULT_MINIMUM_CHARGE_BRL = 5.00m;

        /// <summary>Validity of a one-time PIX charge (hours).</summary>
        public int PixExpirationHours { get; set; } = DEFAULT_PIX_EXPIRATION_HOURS;

        /// <summary>Days until the boleto due date.</summary>
        public int BoletoDueDays { get; set; } = DEFAULT_BOLETO_DUE_DAYS;

        /// <summary>Length of a monthly period (days), used by the proration of upgrades.</summary>
        public int PlanPeriodDays { get; set; } = DEFAULT_PLAN_PERIOD_DAYS;

        /// <summary>Tolerance after <c>plan_renews_at</c> before the account falls back to the free plan.</summary>
        public int GraceDays { get; set; } = DEFAULT_GRACE_DAYS;

        /// <summary>
        /// Window (days) before its due date in which a pending renewal counts as a pending payment (feature 019).
        /// A renewal due later than "now + RenewalNoticeDays" is only the next charge (<c>upcoming</c>): no alert.
        /// </summary>
        public int RenewalNoticeDays { get; set; } = DEFAULT_RENEWAL_NOTICE_DAYS;

        /// <summary>Days after the first overdue notice to send the second one.</summary>
        public int OverdueSecondNoticeDays { get; set; } = DEFAULT_OVERDUE_SECOND_NOTICE_DAYS;

        /// <summary>Minimum charge accepted by the provider (BRL).</summary>
        public decimal MinimumChargeBrl { get; set; } = DEFAULT_MINIMUM_CHARGE_BRL;

        public int EffectiveGraceDays => GraceDays >= 0 ? GraceDays : DEFAULT_GRACE_DAYS;
        public int EffectiveRenewalNoticeDays => RenewalNoticeDays >= 0 ? RenewalNoticeDays : DEFAULT_RENEWAL_NOTICE_DAYS;
        public int EffectivePlanPeriodDays => PlanPeriodDays > 0 ? PlanPeriodDays : DEFAULT_PLAN_PERIOD_DAYS;
        public decimal EffectiveMinimumChargeBrl => MinimumChargeBrl > 0 ? MinimumChargeBrl : DEFAULT_MINIMUM_CHARGE_BRL;
    }
}
