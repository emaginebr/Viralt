# Modelos de e-mail do Viralt

Modelos finais da feature 010 (design aprovado em `docs/design/email/`, que é a fonte: para mudar um
texto, mude lá e copie as pastas `pt/`, `en/` e `es/` de novo para cá). Todo e-mail do Viralt sai
daqui: nenhum texto de e-mail fica no código de negócio.

## 1. Arquivos

```
EmailTemplates/
├── README.md                        ← este arquivo (não é embutido)
├── pt/  _layout.html  _layout.txt   + os 8 modelos (.html + .txt)
├── en/  _layout.html  _layout.txt   + os 4 modelos do participante
└── es/  _layout.html  _layout.txt   + os 4 modelos do participante
```

- `.html` e `.txt` são recursos embutidos do `Viralt.Infra` (`EmailTemplates/{idioma}/{arquivo}`, via
  `LogicalName` no `Viralt.Infra.csproj`), lidos uma vez pelo `EmailTemplateService` (singleton).
  Depois de editar, basta recompilar.
- Idioma sem o modelo → `pt` (os modelos do organizador só existem em `pt`).
- Idioma do participante: `clients.language` → `campaigns.language` → `pt`.

| Id | Destinatário | Idiomas | Campos | Quando sai |
|---|---|---|---|---|
| `account-welcome` | organizador | pt | `name`, `confirmLink` | cadastro da conta |
| `account-confirm-email` | organizador | pt | `name`, `confirmLink` | reenvio pelo painel; troca do e-mail da conta |
| `password-reset` | organizador | pt | `name`, `resetLink` | "Esqueci minha senha" (link de 1 h, uso único) |
| `password-changed` | organizador | pt | `name`, `changedAt`, `forgotLink` | troca de senha e redefinição (sem link de acesso direto) |
| `participant-confirm-email` | participante | pt, en, es | `name`, `campaignTitle`, `confirmLink`, `brandName` (bloco opcional, feature 014) | "Enviar link de confirmação"; inscrição em campanha que exige verificação sem boas-vindas |
| `participant-welcome` | participante | pt, en, es | `name`, `campaignTitle`, `subject`, `body`, `bodyText`, `referralLink`, `confirmLink` (bloco opcional), `brandName` (bloco opcional) | inscrição com "E-mail de boas-vindas" ligado |
| `friend-invite` | amigo convidado | pt, en, es | `inviterName`, `campaignTitle`, `campaignLink`, `brandName` (bloco opcional) | tarefa "Convidar amigos por e-mail" |
| `winner-notification` | ganhador | pt, en, es | `name`, `campaignTitle`, `prizeTitle`, `brandName` (bloco opcional) | aviso ao ganhador pelo painel |
| `access-token-expiring` | organizador | pt, en, es (enviado em pt) | `name`, `tokenName`, `tokenPrefix`, `expiresAt`, `days`, `manageUrl` | 7 dias antes de um token de acesso pessoal expirar (feature 013, `AccessTokenExpiryNoticeService`) |
| `team-invite` | pessoa convidada para o time | pt | `ownerName`, `inviteLink`, `expiresAt` | convite por e-mail para o time (feature 016, `TeamInviteService`; link `{Frontend:BaseUrl}/invite/{token}`, 7 dias) |
| `payment-confirmed` | organizador | pt | `name`, `planName`, `amount`, `paymentMethod`, `paidAt`, `renewsAt` (bloco opcional), `planUrl` | pagamento confirmado: 1ª cobrança, upgrade ou renovação (feature 017, `PaymentApplyService`) |
| `payment-pending` | organizador | pt | `name`, `planName`, `amount`, `paymentMethod`, `dueDate` (bloco opcional), `payUrl` | cobrança de renovação por PIX/boleto gerada (feature 017; o link abre a página do plano no Viralt) |
| `payment-overdue` | organizador | pt | `name`, `planName`, `amount`, `graceUntil` (bloco opcional), `reminder` (bloco: 2º aviso), `payUrl` | renovação vencida sem pagamento + lembrete após `Payments:OverdueSecondNoticeDays` (feature 017) |
| `plan-downgraded` | organizador | pt | `name`, `previousPlanName`, `planUrl` | conta voltou ao Gratuito no fim da cobertura paga (feature 017, `PaymentReconciliationService`) |
| `subscription-canceled` | organizador | pt | `name`, `planName`, `endsAt` (bloco opcional), `planUrl` | assinatura cancelada pelo dono (feature 017, `DELETE api/Billing/subscription`) |

Os ids estão em `EmailTemplateIds` (`Viralt.Infra.Interfaces/AppServices/IEmailTemplateService.cs`) e os
campos são montados pelo `EmailNotificationService` (`Viralt.Domain/Services`).

## 2. Anatomia

- **`{id}.html`**: só o miolo. Começa com `<title>` (assunto), `<meta name="preheader" content="…">`
  (texto ao lado do assunto na caixa de entrada) e `<meta name="reason" content="…">` (motivo do envio,
  no rodapé). O resto é o corpo, com tabelas e CSS inline.
- **`{id}.txt`**: o mesmo miolo em texto simples (sem assunto e sem rodapé), com os links sozinhos na linha.
- **`_layout.html` / `_layout.txt`**: documento completo e rodapé; recebem o miolo em `{{{content}}}`.

## 3. Motor (`EmailTemplateService`)

1. **Blocos primeiro**, só sobre o texto do modelo:
   - `{{#campo}}…{{/campo}}` aparece se o campo veio preenchido;
   - `{{^campo}}…{{/campo}}` aparece se o campo não veio ou veio vazio;
   - campo de bloco ausente não é erro, e os campos dentro de um bloco removido não são exigidos.
2. **Campos numa passada só** (um valor inserido nunca é reprocessado, então um nome com `{{` fica literal):
   - `{{campo}}` no `.html` → escape de HTML (`& < > " '`; acentos ficam como estão), inclusive em
     atributos e no `<title>`; no `.txt` → valor puro;
   - `{{{campo}}}` → valor cru, só para `content` (layout) e `body` (boas-vindas, já escapado pelo serviço);
   - `{{campo|nl2br}}` → escape + quebras de linha em `<br>` (disponível, não usado pelos modelos);
   - campo usado e ausente → `EmailTemplateException` (nunca sai `{{campo}}` no e-mail).
3. **Extração**: do HTML renderizado do miolo saem `<title>`, `<meta name="preheader">` e
   `<meta name="reason">`, decodificados (`HtmlDecode`) → `subject`, `preheader`, `reason` (texto puro).
4. **Layout** do mesmo idioma, com os campos reservados preenchidos pelo motor (nunca pelo chamador):
   `content`, `subject`, `preheader`, `reason` e `siteUrl` (= `Frontend__BaseUrl` sem a barra final; a
   logo é `{{siteUrl}}/assets/brand/viralt-logo-light@2x.png`). No texto, três ou mais quebras de linha
   seguidas viram duas.

## 4. O que o chamador manda (`EmailNotificationService`)

| Modelo | Regra |
|---|---|
| todos | `name` / `inviterName` podem vir vazios: o modelo troca a saudação |
| `account-*` | `confirmLink` = `{Frontend__BaseUrl}/account/confirm-email?code=…` (24 h, uso único, só o mais recente vale) |
| `password-reset` | `resetLink` = `{Frontend__BaseUrl}/account/reset-password?token=…` (1 h, uso único) |
| `password-changed` | `forgotLink` = `{Frontend__BaseUrl}/account/recovery-password`; `changedAt` = `dd/MM/yyyy às HH:mm (horário de Brasília)` (UTC → `America/Sao_Paulo`) |
| `participant-confirm-email` | `confirmLink` = `{Frontend__BaseUrl}/c/{slug}/confirm-email?code=…` (24 h, uso único) |
| `participant-welcome` | `subject` sempre enviado (vazio → assunto padrão do idioma); `body` = texto do organizador escapado com `<br>`; `bodyText` = o mesmo texto puro; `referralLink` = `/c/{slug}?ref={referral_token}`; `confirmLink` só quando a campanha exige verificação (vazio = sem bloco) |
| `friend-invite` | sem texto livre do participante; `campaignLink` = link de indicação de quem convidou |
| `winner-notification` | sem link; `prizeTitle` pode vir vazio |
| `access-token-expiring` | `manageUrl` = `{Frontend__BaseUrl}/account/access-tokens`; `expiresAt` no formato de `changedAt`; `days` = dias até expirar; nunca o valor do token |
| `payment-*`, `plan-downgraded`, `subscription-canceled` | `planUrl`/`payUrl` = `{Frontend__BaseUrl}/account/plan` (nunca uma página do provedor de pagamento); `amount` "R$ 99,90"; datas `dd/MM/yyyy` (Brasília), `paidAt` no formato de `changedAt`; `paymentMethod` = "PIX", "boleto" ou "cartão de crédito"; nunca o nome do provedor, ids de cobrança, número do cartão ou CPF/CNPJ |

## 5. Dados de exemplo

Usados pela pré-visualização e pelo teste "não sobra `{{`"; ficam em `EmailTemplateSamples`
(`Viralt.Infra/AppServices/EmailTemplateSamples.cs`). `siteUrl` = `https://viralt.site`.
O título com `&` testa o escape: no assunto sai `Kit Verão & Praia`; no HTML, `Kit Verão &amp; Praia`.

| Modelo | Dados (pt) |
|---|---|
| `account-welcome`, `account-confirm-email` | `name` "Marina Costa"; `confirmLink` `https://viralt.site/account/confirm-email?code=Hk3pV9sQ1xL7bT2mW5zR8cN4dF6gJ0aYuE1iO3qP9tS` |
| `password-reset` | `name` "Marina Costa"; `resetLink` `https://viralt.site/account/reset-password?token=Zr8tB2nM6vC1xL4kJ7hG0fD3sA9pQ5wE2rT8yU1iO6` |
| `password-changed` | `name` "Marina Costa"; `changedAt` "07/12/2026 às 14:32 (horário de Brasília)"; `forgotLink` `https://viralt.site/account/recovery-password` |
| `participant-confirm-email` | `name` "Ana Souza"; `campaignTitle` "Kit Verão & Praia"; `brandName` "Loja Sol & Mar" (variante `alt`: vazio); `confirmLink` `https://viralt.site/c/kit-verao/confirm-email?code=q9X2mB7rTz4Kc1VwH8nL0pYd3sEa6fGj5uRi2oQ7xZk` |
| `participant-welcome` | `name` "Ana Souza"; `campaignTitle` "Kit Verão & Praia"; `brandName` "Loja Sol & Mar" (variante `alt`: vazio); `subject` "" (padrão); `bodyText` "Oi! Que bom ter você com a gente.⏎O sorteio será no dia 20/12, ao vivo no nosso Instagram.⏎Boa sorte & até lá!"; `body` = o mesmo escapado com `<br>`; `referralLink` `https://viralt.site/c/kit-verao?ref=K7P2QX`; `confirmLink` o mesmo do modelo anterior (variante `alt`: vazio) |
| `friend-invite` | `inviterName` "Ana Souza" (variante `alt`: vazio); `campaignTitle` "Kit Verão & Praia"; `brandName` "Loja Sol & Mar" (variante `alt`: vazio); `campaignLink` `https://viralt.site/c/kit-verao?ref=K7P2QX` |
| `winner-notification` | `name` "Ana Souza"; `campaignTitle` "Kit Verão & Praia"; `brandName` "Loja Sol & Mar" (variante `alt`: vazio); `prizeTitle` "Kit Verão completo (cadeira, guarda-sol e bolsa térmica)" |
| `payment-confirmed`, `payment-pending`, `payment-overdue`, `plan-downgraded`, `subscription-canceled` | `name` "Marina Costa" (variante `alt`: vazio); `planName`/`previousPlanName` "Business"; `amount` "R$ 99,90" (confirmado `alt`: "R$ 74,92", upgrade com crédito); datas "06/01/2027" (variante `alt`: vazio, sem bloco); `reminder` só na variante `alt`; `planUrl`/`payUrl` `https://viralt.site/account/plan` |

en/es usam os mesmos valores, com `bodyText` en "Hi! Great to have you with us.⏎The draw is on Dec 20,
live on our Instagram.⏎Good luck & see you there!" e es "¡Hola! Qué bueno tenerte con nosotros.⏎El
sorteo será el 20/12, en vivo en nuestro Instagram.⏎¡Buena suerte & hasta pronto!".

Assuntos esperados (pt): "Boas-vindas ao Viralt! Confirme seu e-mail" · "Confirme seu e-mail no Viralt" ·
"Redefina sua senha do Viralt" · "Sua senha do Viralt foi alterada" · "Confirme seu e-mail na campanha
Kit Verão & Praia" · "Inscrição feita na campanha Kit Verão & Praia" · "Ana Souza convidou você para
Kit Verão & Praia" · "Você ganhou na campanha Kit Verão & Praia!".

## 6. Pré-visualização (só em Development)

```
GET /api/dev/email-preview                                 → lista de modelos e idiomas
GET /api/dev/email-preview/{templateId}?lang=pt&format=html
GET /api/dev/email-preview/{templateId}?lang=en&format=text   (assunto na primeira linha)
GET /api/dev/email-preview/participant-welcome?variant=alt     (sem o bloco de confirmação)
```

Fora de Development a rota responde 404. `siteUrl` vem de `Frontend__BaseUrl` (vazio → o site de exemplo).

## 7. Como editar

1. Edite o modelo em `docs/design/email/{idioma}/` (HTML com tabelas e CSS inline; mantenha o link em
   texto abaixo de cada botão, um `h1` por e-mail e a versão `.txt` equivalente).
2. Copie as pastas `pt/`, `en/` e `es/` para esta pasta, recompile e confira na pré-visualização.
3. Campo novo: inclua-o no `EmailNotificationService`, nos dados de exemplo (`EmailTemplateSamples`) e
   nas tabelas acima.
