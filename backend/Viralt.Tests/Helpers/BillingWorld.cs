using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using Moq;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.Domain.Validators;
using Viralt.DTO.Asaas;
using Viralt.DTO.Billing;
using Viralt.DTO.Settings;
using Viralt.Infra.Interfaces.AppServices;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Tests.Helpers;

/// <summary>
/// Feature 017 (T024/T028) — billing world: in-memory repositories with the same conditional semantics as
/// the EF ones (<c>TryMarkApplied</c>, <c>TryTransitionStatus</c>, <c>TryAdvanceOverdueNotice</c>,
/// <c>TryResetExpiredPlan</c> — the EF InMemory provider does not run <c>ExecuteUpdate</c>), a mocked payment
/// provider (<see cref="Gateway"/>), the real <see cref="BillingService"/>, <see cref="PaymentApplyService"/>,
/// <see cref="PaymentWebhookService"/>, <see cref="PaymentReconciliationService"/> and
/// <see cref="SecretProtector"/>, a mocked e-mail service and captured loggers.
/// </summary>
public sealed class BillingWorld
{
    public const string VALID_CPF = "52998224725";
    public const string VALID_CNPJ = "11222333000181";
    public const string CARD_NUMBER = "4111111111111111";
    public const string CARD_CCV = "123";
    public const string CUSTOMER_ID = "cus_000005219613";
    public const string GATEWAY_SUBSCRIPTION_ID = "sub_VXJBYgP2u0eO";
    public const string GATEWAY_PAYMENT_ID = "pay_080225913252";
    public const string CARD_TOKEN = "76496073-536f-4835-80db-c45d00f33695";
    public const string API_KEY = "$aact_hmlg_000MzkwODA2MWY2OGM3MWRlMDU2NWM3MzJlNzZmNGZhZGY6OmFiYw";

    public static readonly DateTimeOffset START = new(2026, 12, 10, 15, 0, 0, TimeSpan.Zero);

    public FakeUserRepository Users { get; } = new();
    public FakeSubscriptionRepository Subscriptions { get; } = new();
    public FakeOrderRepository Orders { get; } = new();
    public FakeSavedCardRepository SavedCards { get; } = new();
    public FakePaymentEventRepository Events { get; } = new();
    public Mock<IAsaasAppService> Gateway { get; } = new(MockBehavior.Loose);
    public Mock<IEmailNotificationService> Emails { get; } = new();
    public Mock<IPaymentLockAppService> Lock { get; } = new();
    public Mock<IPlanService> PlanService { get; } = new();
    public FixedTimeProvider Clock { get; } = new(START);
    public SecretProtector Protector { get; }
    public PaymentSettings Settings { get; } = new();
    public AsaasSettings GatewaySettings { get; } = new() { ApiKey = API_KEY, WebhookToken = "whsec-test-token-1234567890" };

    public ListLogger<BillingService> BillingLog { get; } = new();
    public ListLogger<PaymentApplyService> ApplyLog { get; } = new();
    public ListLogger<PaymentWebhookService> WebhookLog { get; } = new();
    public ListLogger<PaymentReconciliationService> ReconciliationLog { get; } = new();

    /// <summary>Every e-mail call, flattened (method + argument texts), for the leak test.</summary>
    public List<string> EmailCalls { get; } = new();

    public PaymentApplyService Apply { get; }
    public BillingService Billing { get; }
    public PaymentWebhookService Webhook { get; }
    public PaymentReconciliationService Reconciliation { get; }

    public BillingWorld(bool lockFree = true)
    {
        Protector = new SecretProtector(Options.Create(new SecuritySettings
        {
            SecretEncryptionKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(SecretProtector.KEY_BYTES))
        }));

        if (lockFree)
            Lock.Setup(l => l.TryAcquireAsync(It.IsAny<long>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(() => new NoopAsyncDisposable());

        PlanService.Setup(p => p.GetEffectivePlanAsync(It.IsAny<long>()))
            .ReturnsAsync((long id) => PlanCatalog.Find(Users.Get(id)?.PlanKey) ?? PlanCatalog.Free);

        Emails.Setup(e => e.SendPaymentConfirmedAsync(It.IsAny<User>(), It.IsAny<Order>(), It.IsAny<string>(), It.IsAny<DateTime?>()))
            .Callback((User u, Order o, string p, DateTime? r) => EmailCalls.Add($"payment-confirmed|{Describe(u)}|{Describe(o)}|{p}|{r}"))
            .ReturnsAsync(true);
        Emails.Setup(e => e.SendPaymentPendingAsync(It.IsAny<User>(), It.IsAny<Order>(), It.IsAny<string>()))
            .Callback((User u, Order o, string p) => EmailCalls.Add($"payment-pending|{Describe(u)}|{Describe(o)}|{p}"))
            .ReturnsAsync(true);
        Emails.Setup(e => e.SendPaymentOverdueAsync(It.IsAny<User>(), It.IsAny<string>(), It.IsAny<decimal>(), It.IsAny<DateTime?>(), It.IsAny<bool>()))
            .Callback((User u, string p, decimal a, DateTime? g, bool r) => EmailCalls.Add($"payment-overdue|{Describe(u)}|{p}|{a}|{g}|{r}"))
            .ReturnsAsync(true);
        Emails.Setup(e => e.SendPlanDowngradedAsync(It.IsAny<User>(), It.IsAny<string>()))
            .Callback((User u, string p) => EmailCalls.Add($"plan-downgraded|{Describe(u)}|{p}"))
            .ReturnsAsync(true);
        Emails.Setup(e => e.SendSubscriptionCanceledAsync(It.IsAny<User>(), It.IsAny<string>(), It.IsAny<DateTime?>()))
            .Callback((User u, string p, DateTime? d) => EmailCalls.Add($"subscription-canceled|{Describe(u)}|{p}|{d}"))
            .ReturnsAsync(true);

        var planLimits = new Mock<IPlanLimitService>();
        var paymentOptions = Options.Create(Settings);
        var gatewayOptions = Options.Create(GatewaySettings);

        Apply = new PaymentApplyService(Gateway.Object, Orders, Subscriptions, Users, SavedCards, PlanService.Object,
            Emails.Object, null, paymentOptions, Clock, ApplyLog);
        Billing = new BillingService(Gateway.Object, Users, Subscriptions, Orders, SavedCards, PlanService.Object,
            planLimits.Object, Apply, Lock.Object, Protector, Emails.Object,
            new SubscribeInfoValidator(), new UpdateSubscriptionCardValidator(), new BillingProfileValidator(),
            gatewayOptions, paymentOptions, Clock, BillingLog);
        Webhook = new PaymentWebhookService(Events, Orders, Subscriptions, Gateway.Object, Apply, gatewayOptions, Clock, WebhookLog);
        Reconciliation = new PaymentReconciliationService(Gateway.Object, Orders, Subscriptions, Users, Apply,
            PlanService.Object, Emails.Object, gatewayOptions, paymentOptions, Clock, ReconciliationLog);
    }

    public DateTime Now => Clock.NowUnspecified;

    /// <summary>Every log line of every billing service.</summary>
    public string AllLogs => string.Join("\n", BillingLog.AllText, ApplyLog.AllText, WebhookLog.AllText, ReconciliationLog.AllText);

    // ---------------------------------------------------------------- seed

    public User AddUser(long id = 1, string planKey = PlanCatalog.FREE, DateTime? renewsAt = null, bool withProfile = true,
        string customerId = null)
    {
        var user = new User
        {
            UserId = id,
            Name = $"Organizador {id}",
            Email = $"org{id}@example.com",
            PlanKey = planKey,
            PlanRenewsAt = renewsAt,
            CpfCnpj = withProfile ? VALID_CPF : null,
            BillingName = withProfile ? $"Organizador {id}" : null,
            GatewayCustomerId = customerId,
            EmailConfirmedAt = Now,
            CreatedAt = Now,
            UpdatedAt = Now
        };
        Users.Store[id] = user;
        return user;
    }

    /// <summary>Active subscription + paid/applied order for the plan, covering until <paramref name="periodEnd"/>.</summary>
    public Subscription AddActiveSubscription(long userId, string planKey, DateTime periodEnd, string method = PaymentMethods.PIX,
        SubscriptionStatus status = SubscriptionStatus.Active, string gatewayId = GATEWAY_SUBSCRIPTION_ID, decimal? paidAmount = null)
    {
        var plan = PlanCatalog.Get(planKey);
        var subscription = Subscriptions.Add(new Subscription
        {
            UserId = userId,
            PlanKey = plan.Key,
            Value = plan.Price,
            PaymentMethod = method,
            Status = status,
            GatewaySubscriptionId = gatewayId,
            CurrentPeriodStart = periodEnd.AddDays(-30),
            CurrentPeriodEnd = periodEnd,
            NextDueDate = periodEnd,
            CardBrand = method == PaymentMethods.CREDIT_CARD ? "VISA" : null,
            CardLast4 = method == PaymentMethods.CREDIT_CARD ? "1111" : null,
            CreatedAt = periodEnd.AddDays(-30),
            UpdatedAt = periodEnd.AddDays(-30)
        });
        Orders.Add(new Order
        {
            UserId = userId,
            SubscriptionId = subscription.SubscriptionId,
            Kind = Order.KIND_SUBSCRIPTION,
            PlanKey = plan.Key,
            BillingCycle = Subscription.CYCLE_MONTHLY,
            ListAmount = plan.Price,
            Amount = paidAmount ?? plan.Price,
            PaymentMethod = method,
            PaymentStatus = OrderPaymentStatus.Paid,
            GatewayPaymentId = "pay_paid_" + subscription.SubscriptionId,
            PaidAt = periodEnd.AddDays(-30),
            AppliedAt = periodEnd.AddDays(-30),
            CreatedAt = periodEnd.AddDays(-30),
            UpdatedAt = periodEnd.AddDays(-30)
        });
        var user = Users.Get(userId);
        if (user != null)
        {
            user.PlanKey = plan.Key;
            user.PlanRenewsAt = periodEnd;
        }
        return subscription;
    }

    public Order AddPendingOrder(long userId, string planKey, string method, string gatewayPaymentId = GATEWAY_PAYMENT_ID,
        long? subscriptionId = null, string kind = Order.KIND_SUBSCRIPTION, decimal? amount = null)
    {
        var plan = PlanCatalog.Get(planKey);
        return Orders.Add(new Order
        {
            UserId = userId,
            SubscriptionId = subscriptionId,
            Kind = kind,
            PlanKey = plan.Key,
            BillingCycle = Subscription.CYCLE_MONTHLY,
            ListAmount = plan.Price,
            Amount = amount ?? plan.Price,
            PaymentMethod = method,
            PaymentStatus = OrderPaymentStatus.Pending,
            GatewayPaymentId = gatewayPaymentId,
            PixPayload = method == PaymentMethods.PIX ? "00020101021226820014br.gov.bcb.pix" : null,
            BoletoDigitableLine = method == PaymentMethods.BOLETO ? "23793381286000000000000000000000000000000000000" : null,
            CreatedAt = Now.AddMinutes(-10),
            UpdatedAt = Now.AddMinutes(-10)
        });
    }

    public Subscription AddPendingSubscription(long userId, string planKey, string method)
    {
        var plan = PlanCatalog.Get(planKey);
        return Subscriptions.Add(new Subscription
        {
            UserId = userId,
            PlanKey = plan.Key,
            Value = plan.Price,
            PaymentMethod = method,
            Status = SubscriptionStatus.Pending,
            GatewaySubscriptionId = GATEWAY_SUBSCRIPTION_ID,
            CreatedAt = Now,
            UpdatedAt = Now
        });
    }

    /// <summary>Provider charge re-read by <c>GET payments/{id}</c>.</summary>
    public void PaymentAtProvider(string paymentId, string status, decimal value, string billingType = AsaasBillingType.PIX,
        string subscription = null)
    {
        Gateway.Setup(g => g.GetPaymentAsync(paymentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AsaasPaymentInfo
            {
                Id = paymentId,
                Status = status,
                Value = value,
                BillingType = billingType,
                Subscription = subscription,
                DueDate = PlanPeriodDate(Now),
                ConfirmedDate = PlanPeriodDate(Now)
            });
    }

    public static string PlanPeriodDate(DateTime utc) => utc.ToString("yyyy-MM-dd");

    // ---------------------------------------------------------------- input builders

    public static PaymentCreditCardInfo Card() => new()
    {
        HolderName = "MARIA DA SILVA",
        Number = CARD_NUMBER,
        ExpiryMonth = "12",
        ExpiryYear = "2030",
        Ccv = CARD_CCV
    };

    public static PaymentCardHolderInfo Holder() => new()
    {
        Name = "Maria da Silva",
        Email = "maria@example.com",
        CpfCnpj = VALID_CPF,
        PostalCode = "01310-100",
        AddressNumber = "100",
        Phone = "11987654321"
    };

    public static SubscribeInfo SubscribePix(string planKey = PlanCatalog.BASIC) => new()
    {
        PlanKey = planKey,
        Payment = new PaymentInfo { Method = PaymentMethods.PIX }
    };

    public static SubscribeInfo SubscribeCard(string planKey = PlanCatalog.BASIC, bool saveCard = false) => new()
    {
        PlanKey = planKey,
        Payment = new PaymentInfo
        {
            Method = PaymentMethods.CREDIT_CARD,
            CreditCard = Card(),
            CreditCardHolder = Holder(),
            SaveCard = saveCard
        }
    };

    public static SubscribeInfo SubscribeSavedCard(string planKey = PlanCatalog.BASIC) => new()
    {
        PlanKey = planKey,
        Payment = new PaymentInfo { Method = PaymentMethods.CREDIT_CARD, UseSavedCard = true }
    };

    /// <summary>Provider accepts the subscription and lists its first charge with the given status.</summary>
    public void ProviderCreatesSubscription(string firstChargeStatus = AsaasPaymentStatus.PENDING,
        string billingType = AsaasBillingType.PIX, decimal? value = null)
    {
        Gateway.Setup(g => g.FindCustomerByCpfCnpjAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AsaasCustomerInfo)null);
        Gateway.Setup(g => g.CreateCustomerAsync(It.IsAny<AsaasCustomerRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AsaasCustomerInfo { Id = CUSTOMER_ID });
        Gateway.Setup(g => g.CreateSubscriptionAsync(It.IsAny<AsaasSubscriptionRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AsaasSubscriptionRequest r, CancellationToken _) => new AsaasSubscriptionInfo
            {
                Id = GATEWAY_SUBSCRIPTION_ID, Value = r.Value, BillingType = r.BillingType, NextDueDate = r.NextDueDate, Status = "ACTIVE"
            });
        Gateway.Setup(g => g.ListSubscriptionPaymentsAsync(GATEWAY_SUBSCRIPTION_ID, It.IsAny<CancellationToken>()))
            .ReturnsAsync((string _, CancellationToken _) => new List<AsaasPaymentInfo>
            {
                new()
                {
                    Id = GATEWAY_PAYMENT_ID, Status = firstChargeStatus, BillingType = billingType,
                    Value = value ?? LastSubscriptionValue(), Subscription = GATEWAY_SUBSCRIPTION_ID, DueDate = PlanPeriodDate(Now)
                }
            });
        Gateway.Setup(g => g.GetPixQrCodeAsync(GATEWAY_PAYMENT_ID, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AsaasPixQrCodeInfo { Payload = "00020101021226820014br.gov.bcb.pix0136abc", EncodedImage = "iVBORw0KGgo=" });
        Gateway.Setup(g => g.GetBoletoAsync(GATEWAY_PAYMENT_ID, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AsaasBoletoInfo { IdentificationField = "23793381286000000000000000000000000000000000000", BarCode = "2379" });
        Gateway.Setup(g => g.TokenizeCreditCardAsync(It.IsAny<AsaasTokenizeCardRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AsaasCreditCardResult { CreditCardToken = CARD_TOKEN, CreditCardBrand = "VISA", CreditCardNumber = "1111" });
    }

    private decimal LastSubscriptionValue() =>
        Subscriptions.Store.Values.OrderByDescending(s => s.SubscriptionId).FirstOrDefault()?.Value ?? 0m;

    // ---------------------------------------------------------------- leak helpers

    private static string Describe(User u) => u == null ? "" : $"{u.UserId}|{u.Name}|{u.Email}";

    private static string Describe(Order o) =>
        o == null ? "" : $"{o.OrderId}|{o.PlanKey}|{o.Amount}|{o.PaymentMethod}|{o.CardBrand}|{o.CardLast4}|{o.PixPayload}|{o.BoletoDigitableLine}";

    private sealed class NoopAsyncDisposable : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}

// ==================================================================== fake repositories

public sealed class FakeUserRepository : IUserRepository<User>
{
    public Dictionary<long, User> Store { get; } = new();
    public List<(long UserId, string PlanKey, DateTime? RenewsAt)> PlanChanges { get; } = new();

    public User Get(long id) => Store.TryGetValue(id, out var u) ? u : null;

    public Task<User> GetByIdAsync(long userId) => Task.FromResult(Get(userId));
    public Task<User> GetByEmailAsync(string email) => Task.FromResult(Store.Values.FirstOrDefault(u => u.Email == email));
    public Task<bool> ExistsEmailAsync(string email, long? exceptUserId = null) =>
        Task.FromResult(Store.Values.Any(u => u.Email == email && u.UserId != exceptUserId));
    public Task<User> InsertAsync(User model) { Store[model.UserId] = model; return Task.FromResult(model); }
    public Task<User> UpdateAsync(User model) { Store[model.UserId] = model; return Task.FromResult(model); }
    public Task<List<User>> ListByIdsAsync(IReadOnlyCollection<long> userIds) =>
        Task.FromResult(Store.Values.Where(u => userIds.Contains(u.UserId)).ToList());

    public Task<List<long>> ListExpiredPaidPlanUserIdsAsync(DateTime cutoff, int take) =>
        Task.FromResult(Store.Values
            .Where(u => u.PlanKey != PlanCatalog.FREE && (u.PlanRenewsAt == null || u.PlanRenewsAt.Value < cutoff))
            .OrderBy(u => u.UserId)
            .Select(u => u.UserId).Take(take).ToList());

    public Task<bool> TryResetExpiredPlanAsync(long userId, string expectedPlanKey, DateTime cutoff)
    {
        var user = Get(userId);
        if (user == null || user.PlanKey != expectedPlanKey || (user.PlanRenewsAt.HasValue && user.PlanRenewsAt.Value >= cutoff))
            return Task.FromResult(false);
        user.PlanKey = PlanCatalog.FREE;
        user.PlanRenewsAt = null;
        PlanChanges.Add((userId, PlanCatalog.FREE, null));
        return Task.FromResult(true);
    }

    public Task SetPlanAsync(long userId, string planKey, DateTime? planRenewsAt)
    {
        var user = Get(userId);
        if (user != null)
        {
            user.PlanKey = planKey;
            user.PlanRenewsAt = planRenewsAt;
        }
        PlanChanges.Add((userId, planKey, planRenewsAt));
        return Task.CompletedTask;
    }
}

public sealed class FakeSubscriptionRepository : ISubscriptionRepository<Subscription>
{
    private long _next = 100;
    public Dictionary<long, Subscription> Store { get; } = new();

    public Subscription Add(Subscription s)
    {
        if (s.SubscriptionId == 0)
            s.SubscriptionId = ++_next;
        Store[s.SubscriptionId] = s;
        return s;
    }

    private static bool InForce(Subscription s) => s.Status is SubscriptionStatus.Active or SubscriptionStatus.Overdue;

    public Task<Subscription> GetByIdAsync(long subscriptionId) =>
        Task.FromResult(Store.TryGetValue(subscriptionId, out var s) ? s : null);
    public Task<Subscription> GetInForceByUserAsync(long userId) =>
        Task.FromResult(Store.Values.Where(s => s.UserId == userId && InForce(s)).OrderByDescending(s => s.SubscriptionId).FirstOrDefault());
    public Task<Subscription> GetLatestByUserAsync(long userId) =>
        Task.FromResult(Store.Values.Where(s => s.UserId == userId).OrderByDescending(s => s.SubscriptionId).FirstOrDefault());
    public Task<Subscription> GetByGatewayIdAsync(string gatewaySubscriptionId) =>
        Task.FromResult(string.IsNullOrWhiteSpace(gatewaySubscriptionId) ? null
            : Store.Values.Where(s => s.GatewaySubscriptionId == gatewaySubscriptionId).OrderByDescending(s => s.SubscriptionId).FirstOrDefault());
    public Task<List<Subscription>> ListPeriodEndedAsync(DateTime now) =>
        Task.FromResult(Store.Values.Where(s => InForce(s) && s.CurrentPeriodEnd != null && s.CurrentPeriodEnd <= now)
            .OrderBy(s => s.CurrentPeriodEnd).ToList());
    public Task<Subscription> GetPendingByUserAsync(long userId) =>
        Task.FromResult(Store.Values.Where(s => s.UserId == userId && s.Status == SubscriptionStatus.Pending)
            .OrderByDescending(s => s.SubscriptionId).FirstOrDefault());
    public Task<List<Subscription>> ListInForceAsync(int take) =>
        Task.FromResult(Store.Values.Where(s => InForce(s) && s.GatewaySubscriptionId != null).OrderBy(s => s.SubscriptionId).Take(take).ToList());

    public Task<bool> TryAdvanceOverdueNoticeAsync(long subscriptionId, short expected, DateTime now)
    {
        if (!Store.TryGetValue(subscriptionId, out var s) || s.OverdueNotices != expected)
            return Task.FromResult(false);
        s.OverdueNotices = (short)(expected + 1);
        s.UpdatedAt = now;
        return Task.FromResult(true);
    }

    public Task ReloadAsync(Subscription model) => Task.CompletedTask;
    public Task<Subscription> InsertAsync(Subscription model) => Task.FromResult(Add(model));
    public Task<Subscription> UpdateAsync(Subscription model) { Store[model.SubscriptionId] = model; return Task.FromResult(model); }
}

public sealed class FakeOrderRepository : IOrderRepository<Order>
{
    private long _next = 500;
    public Dictionary<long, Order> Store { get; } = new();
    public int MarkAppliedCalls { get; private set; }

    /// <summary>Simulates another replica winning the conditional UPDATE on <c>applied_at</c>.</summary>
    public bool FailNextMarkApplied { get; set; }

    public Order Add(Order o)
    {
        if (o.OrderId == 0)
            o.OrderId = ++_next;
        Store[o.OrderId] = o;
        return o;
    }

    public Task<Order> GetByIdAsync(long orderId) => Task.FromResult(Store.TryGetValue(orderId, out var o) ? o : null);
    public Task<Order> GetByGatewayPaymentIdAsync(string gatewayPaymentId) =>
        Task.FromResult(string.IsNullOrWhiteSpace(gatewayPaymentId) ? null : Store.Values.FirstOrDefault(o => o.GatewayPaymentId == gatewayPaymentId));
    public Task<List<Order>> ListByUserAsync(long userId, int skip, int take) =>
        Task.FromResult(Store.Values.Where(o => o.UserId == userId).OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.OrderId)
            .Skip(skip).Take(take).ToList());
    public Task<Order> GetPendingByUserAsync(long userId, string kind) =>
        Task.FromResult(Store.Values.Where(o => o.UserId == userId && o.Kind == kind && o.PaymentStatus == OrderPaymentStatus.Pending)
            .OrderByDescending(o => o.OrderId).FirstOrDefault());
    public Task<List<Order>> ListPendingAsync(DateTime createdBefore, int take) =>
        Task.FromResult(Store.Values.Where(o => o.PaymentStatus == OrderPaymentStatus.Pending && o.CreatedAt <= createdBefore)
            .OrderBy(o => o.OrderId).Take(take).ToList());
    public Task<List<Order>> ListDueToApplyAsync(DateTime now, int take) =>
        Task.FromResult(Store.Values.Where(o => o.PaymentStatus == OrderPaymentStatus.Paid && o.AppliedAt == null
                                                && o.ApplyAt != null && o.ApplyAt <= now)
            .OrderBy(o => o.ApplyAt).Take(take).ToList());
    public Task<Order> InsertAsync(Order model) => Task.FromResult(Add(model));
    public Task<Order> UpdateAsync(Order model) { Store[model.OrderId] = model; return Task.FromResult(model); }

    public Task<bool> TryMarkAppliedAsync(long orderId, DateTime now)
    {
        MarkAppliedCalls++;
        if (FailNextMarkApplied)
        {
            FailNextMarkApplied = false;
            return Task.FromResult(false);
        }
        if (!Store.TryGetValue(orderId, out var o) || o.AppliedAt != null)
            return Task.FromResult(false);
        o.AppliedAt = now;
        o.UpdatedAt = now;
        return Task.FromResult(true);
    }

    public Task<bool> TryTransitionStatusAsync(long orderId, short expected, short next, DateTime now)
    {
        if (!Store.TryGetValue(orderId, out var o) || o.PaymentStatus != (OrderPaymentStatus)expected)
            return Task.FromResult(false);
        o.PaymentStatus = (OrderPaymentStatus)next;
        o.UpdatedAt = now;
        return Task.FromResult(true);
    }

    public Task<List<Order>> ListPendingBySubscriptionAsync(long subscriptionId) =>
        Task.FromResult(Store.Values.Where(o => o.SubscriptionId == subscriptionId && o.PaymentStatus == OrderPaymentStatus.Pending)
            .OrderBy(o => o.OrderId).ToList());

    public Task ClearAppliedAsync(long orderId, DateTime now)
    {
        if (Store.TryGetValue(orderId, out var o))
        {
            o.AppliedAt = null;
            o.UpdatedAt = now;
        }
        return Task.CompletedTask;
    }

    public Task ReloadAsync(Order model) => Task.CompletedTask;
}

public sealed class FakeSavedCardRepository : ISavedCardRepository<UserSavedCard>
{
    private long _next;
    public Dictionary<long, UserSavedCard> Store { get; } = new();

    public Task<UserSavedCard> GetByUserAsync(long userId) => Task.FromResult(Store.TryGetValue(userId, out var c) ? c : null);

    public Task<UserSavedCard> UpsertAsync(UserSavedCard model)
    {
        if (Store.TryGetValue(model.UserId, out var current))
        {
            current.GatewayCustomerId = model.GatewayCustomerId;
            current.TokenEncrypted = model.TokenEncrypted;
            current.Brand = model.Brand;
            current.Last4 = model.Last4;
            current.UpdatedAt = model.UpdatedAt;
            return Task.FromResult(current);
        }
        model.SavedCardId = ++_next;
        Store[model.UserId] = model;
        return Task.FromResult(model);
    }

    public Task<bool> DeleteByUserAsync(long userId) => Task.FromResult(Store.Remove(userId));
}

public sealed class FakePaymentEventRepository : IPaymentEventRepository<PaymentEvent>
{
    private long _next;
    public List<PaymentEvent> Store { get; } = new();

    public Task<bool> TryInsertAsync(PaymentEvent model)
    {
        if (Store.Any(e => e.GatewayEventId == model.GatewayEventId))
            return Task.FromResult(false);
        model.PaymentEventId = ++_next;
        Store.Add(model);
        return Task.FromResult(true);
    }

    public Task MarkProcessedAsync(long paymentEventId, string result, DateTime now)
    {
        var e = Store.FirstOrDefault(x => x.PaymentEventId == paymentEventId);
        if (e != null)
        {
            e.Result = result;
            e.ProcessedAt = now;
        }
        return Task.CompletedTask;
    }
}
