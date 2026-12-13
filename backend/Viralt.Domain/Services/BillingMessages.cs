namespace Viralt.Domain.Services;

/// <summary>
/// Fixed messages of the plans and payments (feature 017, skill <c>pagamento-asaas</c>
/// references/api-e-erros.md "Mensagens fixas"). The message of the payment provider is never shown to
/// the user, and no message names the provider.
/// </summary>
public static class BillingMessages
{
    // Fixed messages of the skill.
    public const string CARD_REFUSED = "Pagamento recusado pelo emissor do cartão.";
    public const string SAVED_CARD_REFUSED = "O cartão salvo foi recusado. Use outro cartão.";
    public const string CARD_INVALID = "Não foi possível processar o cartão. Confira os dados.";
    public const string CHARGE_INVALID = "Não foi possível gerar a cobrança. Confira o CPF ou CNPJ e os dados do pagador.";
    public const string PAYMENT_UNAVAILABLE = "Pagamento indisponível no momento.";
    public const string UNEXPECTED = "Não foi possível concluir o pagamento agora. Tente de novo em instantes.";
    /// <summary>Format with the minimum (e.g. "5,00").</summary>
    public const string BELOW_MINIMUM = "Valor abaixo do mínimo de R$ {0} para pagamento.";
    public const string CANCEL_NOT_PENDING = "Só é possível cancelar um pagamento pendente.";
    public const string CANCEL_RENEWAL = "A cobrança de renovação é cancelada pela assinatura.";
    public const string CHARGE_BEING_GENERATED = "A cobrança está sendo gerada. Esta tela atualiza sozinha.";

    // Saved card.
    public const string NO_SAVED_CARD = "Não há cartão salvo. Use outro cartão.";
    public const string SAVED_CARD_OTHER_PAYER = "O cartão salvo é de outro cadastro de pagador. Use outro cartão.";
    public const string CARD_SAVED = "Cartão salvo para as próximas compras.";
    public const string CARD_NOT_SAVED = "Não foi possível salvar o cartão. A compra foi concluída normalmente.";
    public const string CARD_REMOVED = "Cartão removido.";

    // Checkout outcome.
    public const string PAID = "Pagamento confirmado. Seu plano já está valendo.";
    public const string PENDING_PIX = "Pague o PIX para ativar o plano. Esta tela atualiza sozinha.";
    public const string PENDING_BOLETO = "Pague o boleto para ativar o plano. A confirmação pode levar até 3 dias úteis.";
    public const string PENDING_CARD = "Pagamento em análise. Esta tela atualiza sozinha.";
    public const string REVIEW = "Recebemos um valor diferente do cobrado. Nossa equipe vai conferir o pagamento.";
    public const string EXPIRED = "O prazo para pagamento terminou. Gere uma nova cobrança.";
    public const string CANCELED = "Pagamento cancelado.";
    public const string REFUNDED = "Pagamento estornado.";

    // Plans and subscription.
    public const string INVALID_PLAN = "Plano inválido.";
    public const string FREE_PLAN_NOT_PAYABLE = "O plano Gratuito não tem cobrança. Para sair de um plano pago, cancele a assinatura.";
    public const string SAME_PLAN = "Você já está neste plano.";
    public const string PAYMENT_PENDING = "Já existe um pagamento pendente para este plano. Conclua ou cancele esse pagamento.";
    public const string SUBSCRIPTION_PENDING = "Já existe uma assinatura aguardando pagamento. Conclua ou cancele esse pagamento antes de escolher outro plano.";
    public const string IN_PROGRESS = "Já estamos processando um pagamento desta conta. Aguarde alguns segundos.";
    public const string UPGRADE_REQUIRES_PAYMENT = "Para mudar para um plano mais caro é preciso pagar a diferença.";
    public const string OVERDUE_UPGRADE = "Regularize o pagamento em atraso antes de mudar de plano.";
    public const string NO_SUBSCRIPTION = "Não há assinatura ativa.";
    public const string DOWNGRADE_USE_PLAN = "Para trocar para um plano mais barato, agende a troca na página do plano.";
    public const string DOWNGRADE_SCHEDULED = "Troca de plano agendada para o fim do período pago.";
    public const string CHANGE_UNDONE = "Troca agendada desfeita. Seu plano continua o mesmo.";
    public const string CANCEL_UNDONE = "Assinatura mantida.";
    public const string NOTHING_TO_UNDO = "Nada a alterar: você já está neste plano.";
    public const string SUBSCRIPTION_CANCELED = "Assinatura cancelada. O plano vale até o fim do período pago.";
    public const string PENDING_SUBSCRIPTION_CANCELED = "Assinatura pendente cancelada.";
    public const string ALREADY_CANCELED = "A assinatura já está cancelada.";
    public const string KEEP_CARD_SUBSCRIPTION = "Para manter a assinatura no cartão, assine de novo informando o cartão.";
    public const string CARD_SUBSCRIPTION_ONLY = "A troca de cartão vale só para assinaturas pagas com cartão de crédito.";
    public const string SUBSCRIPTION_CARD_UPDATED = "Cartão da assinatura atualizado.";

    // Billing profile.
    public const string PROFILE_REQUIRED = "Informe o nome e o CPF ou CNPJ do pagador em \"Plano e pagamentos\" antes de pagar.";
    public const string PROFILE_SAVED = "Dados de cobrança salvos.";
    public const string PROFILE_SAVED_CARD_REMOVED = "Dados de cobrança salvos. O cartão salvo foi removido porque o CPF ou CNPJ mudou.";

    // Orders.
    public const string ORDER_NOT_FOUND = "Pagamento não encontrado.";
    public const string NOT_BOLETO = "Este pagamento não é por boleto.";
    public const string INVALID_DATA = "Dados inválidos. Confira os campos e tente de novo.";
}
