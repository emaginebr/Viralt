# E-mails transacionais

> Quais e-mails o Viralt envia, quando e para quem; remetente e reply-to da marca nos e-mails aos participantes; pasta de modelos e como editá-los; links de confirmação e redefinição; confirmação de e-mail do organizador (obrigatória para usar o sistema) e do participante; convites por e-mail; convite para o time; aviso de expiração de token de acesso; e-mails de plano e pagamento; linha da marca Viralt no rodapé conforme o plano; limites de envio; falhas do provedor e configuração.

**Created:** 2026-12-07
**Last Updated:** 2026-12-13

---

## Sumário

1. [Visão geral](#visão-geral)
2. [Os 15 e-mails](#os-15-e-mails)
3. [Remetente e marca](#remetente-e-marca)
4. [Pasta de modelos](#pasta-de-modelos)
5. [Links e validade](#links-e-validade)
6. [Confirmação da conta do organizador](#confirmação-da-conta-do-organizador)
7. [Confirmação do participante](#confirmação-do-participante)
8. [Campanha que exige confirmação de e-mail](#campanha-que-exige-confirmação-de-e-mail)
9. [Convites por e-mail](#convites-por-e-mail)
10. [Aviso de expiração de token de acesso](#aviso-de-expiração-de-token-de-acesso)
11. [Convite para o time](#convite-para-o-time)
12. [Plano e pagamento](#plano-e-pagamento)
13. [Limites de envio](#limites-de-envio)
14. [Falhas do provedor](#falhas-do-provedor)
15. [Configuração](#configuração)
16. [Referência para desenvolvimento](#referência-para-desenvolvimento)

---

## Visão geral

Desde a feature 010, **todo e-mail do Viralt sai de um modelo** versionado no projeto (`backend/Viralt.Infra/EmailTemplates/`). Nenhum texto de e-mail fica no código de negócio.

- **Provedor**: MailerSend, chamado direto pela API (`IMailerSendAppService`), sem serviço intermediário. Remetente e credenciais vêm da configuração `MailerSend__*`.
- **Montagem**: `EmailNotificationService` (domínio) monta os campos e os links, `EmailTemplateService` (infra) renderiza o modelo no idioma certo e o `MailerSendAppService` envia. Cada e-mail vai com versão HTML, versão em texto simples e a tag com o id do modelo (para rastrear no painel da MailerSend).
- **Idioma**:
  - organizador: sempre **pt-BR**;
  - participante: idioma em que ele usava a página ao se inscrever (`clients.language`, enviado pelo frontend no `register`), depois o idioma da campanha (`campaigns.language`), depois `pt`.
- **Falha de envio nunca derruba a ação principal** (cadastro, inscrição, troca de senha, redefinição): a falha vai para o log e o usuário pode pedir o reenvio. Veja [Falhas do provedor](#falhas-do-provedor).

```mermaid
flowchart LR
    acao["Ação do usuário<br/>(cadastro, inscrição, convite...)"] --> svc["Serviço de domínio<br/>(AuthService, EmailConfirmationService,<br/>EmailInviteService, WinnerService)"]
    svc --> notif["EmailNotificationService<br/>campos + links"]
    notif --> tpl["EmailTemplateService<br/>modelo + layout do idioma"]
    tpl --> mail["MailerSendAppService"]
    mail --> ms["MailerSend (API v1)"]
```

---

## Os 15 e-mails

| Id do modelo | Quem recebe | Quando sai | Idiomas | Campos |
|---|---|---|---|---|
| `account-welcome` | Organizador | Cadastro da conta (`POST api/auth/register`). Um único e-mail, com o link de confirmação | pt | `name`, `confirmLink` |
| `account-confirm-email` | Organizador | Reenvio pelo aviso do painel (`resend-confirmation`) e troca do e-mail da conta (`PUT api/auth/me`), no endereço novo | pt | `name`, `confirmLink` |
| `password-reset` | Organizador | "Esqueci minha senha" (`forgot-password`), só se o e-mail existir | pt | `name`, `resetLink` |
| `password-changed` | Organizador | Depois de qualquer troca de senha: tela de troca (`change-password`) ou redefinição (`reset-password`) | pt | `name`, `changedAt`, `forgotLink` |
| `participant-confirm-email` | Participante | Botão "Enviar link de confirmação" (`send-confirmation`); inscrição numa campanha que exige confirmação **sem** boas-vindas ligadas | pt, en, es | `name`, `campaignTitle`, `confirmLink`, `brandName` (bloco opcional) |
| `participant-welcome` | Participante | Inscrição com "E-mail de boas-vindas" ligado. Se a campanha exige confirmação, o link vai neste mesmo e-mail (um e-mail só) | pt, en, es | `name`, `campaignTitle`, `subject`, `body`, `bodyText`, `referralLink`, `confirmLink` (bloco opcional), `brandName` (bloco opcional) |
| `friend-invite` | Amigo convidado | Tarefa "Convidar amigos por e-mail" (`invite-friends`), um e-mail por amigo aceito | pt, en, es (idioma de quem convidou) | `inviterName`, `campaignTitle`, `campaignLink`, `brandName` (bloco opcional) |
| `winner-notification` | Ganhador | Aviso ao ganhador pelo painel | pt, en, es | `name`, `campaignTitle`, `prizeTitle`, `brandName` (bloco opcional) |
| `access-token-expiring` | Organizador | Token de acesso pessoal (MCP, feature 013) a 7 dias ou menos de expirar, uma vez por token. Veja [Aviso de expiração de token de acesso](#aviso-de-expiração-de-token-de-acesso) | pt (en e es existem na pasta, mas o organizador recebe pt) | `name`, `tokenName`, `tokenPrefix`, `expiresAt`, `days`, `manageUrl` |
| `team-invite` | Pessoa convidada para o time | Convite por e-mail do dono do time (`POST api/Team/invite-email`, feature 016). Veja [Convite para o time](#convite-para-o-time) | pt | `ownerName`, `inviteLink`, `expiresAt` |
| `payment-confirmed` | Organizador | Pagamento aplicado: primeira cobrança, upgrade ou renovação (feature 017). Veja [Plano e pagamento](#plano-e-pagamento) | pt | `name`, `planName`, `amount`, `paymentMethod`, `paidAt`, `renewsAt` (bloco opcional), `planUrl` |
| `payment-pending` | Organizador | Cobrança de renovação por PIX ou boleto gerada | pt | `name`, `planName`, `amount`, `paymentMethod`, `dueDate` (bloco opcional), `payUrl` |
| `payment-overdue` | Organizador | Renovação vencida sem pagamento; lembrete (`reminder`) depois de `Payments:OverdueSecondNoticeDays` | pt | `name`, `planName`, `amount`, `graceUntil` (bloco opcional), `reminder` (bloco), `payUrl` |
| `plan-downgraded` | Organizador | A conta voltou ao Gratuito no fim da cobertura paga (inadimplência ou cancelamento) | pt | `name`, `previousPlanName`, `planUrl` |
| `subscription-canceled` | Organizador | O dono cancelou a assinatura | pt | `name`, `planName`, `endsAt` (bloco opcional), `planUrl` |

Detalhes que valem para todos:

- `name` e `inviterName` podem vir vazios: o modelo troca a saudação por uma neutra.
- **`password-changed` não leva link de acesso direto**: o `forgotLink` aponta para a página de recuperação (`/account/recovery-password`), onde o organizador pede um link novo se não foi ele quem trocou. `changedAt` sai como `dd/MM/yyyy às HH:mm (horário de Brasília)`.
- **`participant-welcome`**: o assunto e o texto são os do organizador (passo Configurações). Assunto vazio usa o assunto padrão do idioma. O texto é tratado como **texto puro**: o HTML é escapado e as quebras de linha viram `<br>` (um `<b>oi</b>` aparece como `&lt;b&gt;oi&lt;/b&gt;`). O e-mail leva o link de indicação do participante (`/c/{slug}?ref={referral_token}`).
- **`friend-invite`** não tem texto livre do participante (para reduzir o uso como spam): "Ana convidou você para…", com o link de indicação de quem convidou. Numa campanha com marca, o remetente é a marca (veja [Remetente e marca](#remetente-e-marca)).
- **`winner-notification`** não tem link; `prizeTitle` pode vir vazio.

Assuntos em pt (com os dados de exemplo): "Boas-vindas ao Viralt! Confirme seu e-mail" · "Confirme seu e-mail no Viralt" · "Redefina sua senha do Viralt" · "Sua senha do Viralt foi alterada" · "Confirme seu e-mail na campanha Kit Verão & Praia" · "Inscrição feita na campanha Kit Verão & Praia" · "Ana Souza convidou você para Kit Verão & Praia" · "Você ganhou na campanha Kit Verão & Praia!" · "Seu token de acesso do Viralt expira em {{days}} dias" · "{{ownerName}} convidou você para o time no Viralt" · "Pagamento confirmado: plano {{planName}} ativo" · "Sua renovação do plano {{planName}} está disponível para pagamento" · "{{#reminder}}Lembrete: {{/reminder}}o pagamento do plano {{planName}} está em atraso" · "Sua conta voltou para o plano Gratuito" · "Assinatura do plano {{planName}} cancelada".

---

## Remetente e marca

Desde a feature 014, toda campanha pertence a uma **marca** (veja [`MARCAS.pt-BR.md`](MARCAS.pt-BR.md)). Os 4 e-mails de participante (`participant-confirm-email`, `participant-welcome`, `friend-invite` e `winner-notification`) de uma campanha com marca saem em nome dela:

| Item | Campanha com marca | Campanha legada sem marca |
|---|---|---|
| Nome do remetente | **`{marca} via Viralt`** (ex.: "Loja Sol & Mar via Viralt") | `MailerSend__FromName` (padrão `Viralt`) |
| Endereço do remetente | `MailerSend__FromEmail` (`noreply@viralt.site`, domínio verificado), sempre | O mesmo |
| Reply-to | O **e-mail de contato da marca** (`brands.contact_email`), com o nome da marca. Sem e-mail de contato, sem reply-to | Sem reply-to |
| Campo `brandName` | Nome da marca | Vazio |

- O endereço nunca muda: só o **nome** exibido vira o da marca, para não perder a verificação do domínio remetente na MailerSend. `MailerInfo` ganhou `ReplyTo`; o `MailerSendAppService` completa o endereço do remetente quando o chamador manda só o nome e descarta um reply-to sem e-mail.
- Os modelos usam `brandName` em blocos opcionais (`{{#brandName}}…{{/brandName}}`), com texto neutro no `{{^brandName}}`:
  - confirmação, boas-vindas, convite e ganhador: "…na campanha Kit Verão & Praia**, de Loja Sol & Mar**";
  - boas-vindas: o título do texto do organizador vira "Mensagem de {marca}" (sem marca: "Mensagem de quem organiza a campanha");
  - ganhador: "A equipe de {marca} vai falar com você…" (sem marca: "Quem organiza a campanha…").
- Os assuntos não mudam.
- E-mails do **organizador** (`account-*`, `password-*`, `access-token-expiring`, `payment-*`, `plan-downgraded`, `subscription-canceled`) e o `team-invite` não mudam: continuam saindo como Viralt.

### Linha "Viralt" no rodapé conforme o plano (feature 017)

O `_layout` (pt/en/es, html e txt) envolve a linha de divulgação do Viralt no rodapé ("Viralt: campanhas virais com sorteios, concursos e tarefas. Acessar o Viralt") num bloco `{{#showViraltBadge}}…{{/showViraltBadge}}`:

| E-mail | Linha "Viralt" no rodapé |
|---|---|
| Do organizador (conta, senha, token, time, plano e pagamento) | Sempre |
| Do participante (`participant-*`, `friend-invite`, `winner-notification`) | Só quando o **dono da campanha** está no plano Gratuito (`IPlanLimitService.HasViraltBadge`); nos planos pagos o rodapé sai sem a linha |

É o mesmo selo "Feito com Viralt" que aparece na página pública e no widget das campanhas do Gratuito. Veja [`PLANOS.pt-BR.md`](PLANOS.pt-BR.md#limites).
- A pré-visualização mostra a marca de exemplo "Loja Sol & Mar"; `variant=alt` deixa `brandName` vazio (texto neutro).

---

## Pasta de modelos

```
backend/Viralt.Infra/EmailTemplates/
├── README.md                        ← lista dos modelos, campos e dados de exemplo (não é embutido)
├── pt/  _layout.html  _layout.txt   + os 15 modelos (.html + .txt)
├── en/  _layout.html  _layout.txt   + os 4 modelos do participante + access-token-expiring
└── es/  _layout.html  _layout.txt   + os 4 modelos do participante + access-token-expiring
```

- Os `.html` e `.txt` são **recursos embutidos** do `Viralt.Infra` (via `LogicalName` no `Viralt.Infra.csproj`), lidos uma vez pelo `EmailTemplateService` (singleton). Não dependem do sistema de arquivos do container. Depois de editar, basta recompilar.
- Idioma sem o modelo cai para `pt` (os modelos do organizador só existem em `pt`).
- A **fonte do design** é `docs/design/email/{pt,en,es}/` (aprovada no gate de design da feature 010). A pasta do backend é uma cópia.

### Anatomia de um modelo

- **`{id}.html`**: só o miolo. Começa com `<title>` (o assunto), `<meta name="preheader" content="…">` (texto ao lado do assunto na caixa de entrada) e `<meta name="reason" content="…">` (motivo do envio, no rodapé). O resto é o corpo: HTML de tabela, CSS inline, 600 px, um `h1`, botão com o link repetido em texto logo abaixo.
- **`{id}.txt`**: o mesmo miolo em texto simples, com os links sozinhos na linha.
- **`_layout.html` / `_layout.txt`**: documento completo (logo, cores do Viralt, rodapé traduzido), que recebe o miolo em `{{{content}}}`.

### Sintaxe do motor

| Sintaxe | Efeito |
|---|---|
| `{{campo}}` | No `.html`: valor com escape de HTML (`& < > " '`), inclusive em atributos e no `<title>`. No `.txt` e no assunto: valor puro |
| `{{{campo}}}` | Valor cru, sem escape. Só para `content` (no layout) e `body` (boas-vindas, que o serviço já entrega escapado) |
| `{{campo\|nl2br}}` | Escape + quebras de linha em `<br>` (disponível; os modelos atuais não usam) |
| `{{#campo}}…{{/campo}}` | Bloco que aparece só se o campo veio preenchido (ex.: bloco de confirmação nas boas-vindas) |
| `{{^campo}}…{{/campo}}` | Bloco invertido: aparece se o campo não veio ou veio vazio (ex.: saudação neutra sem nome) |

Como o motor processa:

1. **Blocos primeiro**, sobre o texto do modelo. Campo de bloco ausente não é erro, e os campos de dentro de um bloco removido não são exigidos.
2. **Campos numa passada só**: um valor inserido nunca é reprocessado, então um nome com `{{` fica literal.
3. **Campo usado e ausente → `EmailTemplateException`**: o e-mail nunca sai com `{{campo}}` visível. Bloco sem fechamento ou `.html` sem `<title>` também são erro.
4. **Extração**: do miolo renderizado saem `<title>`, `preheader` e `reason`, decodificados como texto puro (no assunto, `Kit Verão & Praia`; no HTML, `Kit Verão &amp; Praia`).
5. **Layout** do mesmo idioma, com os campos reservados preenchidos pelo motor (nunca pelo chamador): `content`, `subject`, `preheader`, `reason` e **`siteUrl`** (`Frontend__BaseUrl` sem a barra final; a logo vem de `{{siteUrl}}/assets/brand/viralt-logo-light@2x.png`). No texto, três ou mais quebras de linha seguidas viram duas.

### Como editar um e-mail

1. Edite o modelo em `docs/design/email/{idioma}/`. Mantenha o HTML de tabela com CSS inline, o link em texto abaixo de cada botão, um `h1` por e-mail e a versão `.txt` equivalente.
2. Copie as pastas `pt/`, `en/` e `es/` para `backend/Viralt.Infra/EmailTemplates/` e recompile.
3. Confira na pré-visualização (abaixo).
4. **Campo novo**: inclua-o no `EmailNotificationService`, nos dados de exemplo (`Viralt.Infra/AppServices/EmailTemplateSamples.cs`) e nas tabelas do `README.md` da pasta.
5. Rode `dotnet test Viralt.Tests`.

### Pré-visualização (só em Development)

```
GET /api/dev/email-preview                                     → lista de modelos e idiomas
GET /api/dev/email-preview/{templateId}?lang=pt&format=html
GET /api/dev/email-preview/{templateId}?lang=en&format=text    (assunto na primeira linha)
GET /api/dev/email-preview/participant-welcome?variant=alt     (partes opcionais vazias)
```

- Renderiza o modelo com os dados de exemplo de `EmailTemplateSamples` (os mesmos do `README.md` da pasta). `variant=alt` deixa vazias as partes opcionais: boas-vindas sem o bloco de confirmação, convite sem o nome de quem convidou e os e-mails de participante sem `brandName`.
- **Fora de `Development`, a rota responde `404`** (`DevEmailPreviewController`).
- `siteUrl` vem de `Frontend__BaseUrl`; vazio, usa o site de exemplo.

### Testes que garantem que nada sobra

`backend/Viralt.Tests/Infra/AppServices/EmailTemplateServiceTests.cs` cobre o motor e os modelos:

- os 10 modelos (os 8 da feature 010 + `access-token-expiring` + `team-invite`) existem e cada um renderiza, em todos os idiomas, com os dados de exemplo, **sem sobrar `{{`**, com versão em texto e assunto;
- os assuntos pt são os documentados;
- escape de `&`, `<`, aspas e do nome do participante só no HTML; assunto decodificado;
- blocos `#` e `^`, `{{{campo}}}`, `nl2br`, valores com `{{` que ficam literais;
- campo ausente, bloco sem fechamento, `.html` sem `<title>` e modelo desconhecido lançam erro;
- `password-changed` sem link de acesso direto; idioma desconhecido cai para `pt`; modelos do organizador sempre em `pt`;
- campos reservados enviados pelo chamador são ignorados.

---

## Links e validade

| Link | Endereço | Validade | Uso |
|---|---|---|---|
| Confirmação da conta | `{Frontend__BaseUrl}/account/confirm-email?code=…` | **24 horas** | Único; pedir um novo invalida os anteriores |
| Confirmação do participante | `{Frontend__BaseUrl}/c/{slug}/confirm-email?code=…` | **24 horas** | Único; pedir um novo invalida os anteriores |
| Redefinição de senha | `{Frontend__BaseUrl}/account/reset-password?token=…` | **1 hora** | Único (regra que já existia) |
| Aviso de senha alterada | `{Frontend__BaseUrl}/account/recovery-password` | — | Página pública de recuperação, sem código |
| Indicação (boas-vindas e convite) | `{Frontend__BaseUrl}/c/{slug}?ref={referral_token}` | — | Código **público** de indicação, nunca o token secreto |

Como os códigos de confirmação são guardados (tabela `email_confirmation_tokens`, a mesma para organizador e participante):

- o código do link tem 32 bytes aleatórios (Base64Url); **o banco guarda só o hash SHA-256** (`token_hash`), nunca o código;
- `purpose` 1 = conta (`user_id`), 2 = participante (`client_id`);
- `email` guarda o endereço normalizado no momento do pedido: **o link confirma só o e-mail para o qual foi enviado**. Se o e-mail mudar depois, o link antigo responde `INVALID_CONFIRMATION_LINK`;
- `used_at` marca o uso; pedir um novo link marca os anteriores do mesmo dono como usados.

```mermaid
stateDiagram-v2
    [*] --> Pendente: link pedido (24 h)
    Pendente --> Usado: aberto dentro da validade
    Pendente --> Vencido: passou de 24 h
    Pendente --> Substituido: novo link pedido
    Usado --> [*]
    Vencido --> [*]
    Substituido --> [*]
```

Respostas da confirmação:

| Situação | `api/auth/confirm-email` (conta) | `api/Public/confirm-email` (participante) |
|---|---|---|
| Sucesso | `200 { sucesso: true }` | `200 { sucesso: true, campaignSlug, entriesEarned, totalEntries }` |
| Link adulterado, desconhecido ou de outro e-mail | `400` `INVALID_CONFIRMATION_LINK` | `200 { sucesso: false, code: INVALID_CONFIRMATION_LINK }` |
| Link vencido | `400` `CONFIRMATION_LINK_EXPIRED` | `200 { sucesso: false, code: CONFIRMATION_LINK_EXPIRED, campaignSlug }` |
| Link já usado | `400` `CONFIRMATION_LINK_USED` | `200 { sucesso: false, code: CONFIRMATION_LINK_USED, campaignSlug }` |

O `confirm-email` público **responde sempre `200`**, com `sucesso: false` nos erros. Quando o código existe, a resposta traz o `campaignSlug`, para a página oferecer "pedir novo link" e "Voltar para a campanha". Os dois `confirm-email` são anônimos (o link funciona em outro dispositivo, sem estar logado) e usam a policy `auth` (10/min por IP), para conter tentativas de adivinhar código.

---

## Confirmação da conta do organizador

- Coluna `users.email_confirmed_at` (nula = não confirmado). `login`, `register` e `GET api/auth/me` devolvem `emailConfirmed`.
- **Contas antigas são confirmadas**: a migration `AddTransactionalEmails` preencheu `email_confirmed_at = created_at` em todas as contas que já existiam. A conta demo do seed (`demo@viralt.local`) também é criada confirmada.
- **Cadastro**: a conta nasce não confirmada e recebe **um único** e-mail `account-welcome` com o link.
- **Tela de bloqueio**: enquanto não confirma, o organizador só vê `/account/confirm-email` (veja abaixo).

### E-mail confirmado obrigatório

Desde a feature 016, **sem e-mail confirmado o organizador não usa o sistema**. Antes, só criar e duplicar campanhas e criar marcas eram bloqueados; agora o bloqueio vale para toda a API do painel, o GraphQL admin e o MCP, para contas novas e existentes.

| Ação | Sem e-mail confirmado |
|---|---|
| `GET` / `PUT api/auth/me` (ler o perfil, corrigir o e-mail) | Liberada |
| `POST api/auth/change-password` | Liberada |
| `POST api/auth/confirm-email`, `POST api/auth/resend-confirmation` | Liberadas |
| Rotas anônimas (login, cadastro, recuperação de senha, páginas públicas, prévia do convite de time) | Liberadas |
| Qualquer outra rota autenticada (marcas, campanhas, tarefas, prêmios, participantes, time, tokens…), GraphQL admin e todas as ferramentas MCP | **Bloqueada** |

- **Resposta**: `403` com `{ sucesso: false, mensagem, code: "EMAIL_NOT_CONFIRMED" }`.
- **Implementação**: filtro global `RequireConfirmedEmailFilter` em toda ação `[Authorize]`; as exceções levam `[AllowUnconfirmedEmail]`. No GraphQL admin, a verificação fica no `IAccessService`.
- **Leitura do banco**: a API confere `users.email_confirmed_at` no banco, não no token, com cache em memória de **30 s por usuário** invalidado ao confirmar e ao trocar o e-mail. Por isso, a conta é liberada **logo depois de abrir o link**, sem novo login. Vale igual para o JWT do login e para o token pessoal (`vrt_pat_…`) do MCP.
- **Troca de e-mail** zera a confirmação (veja abaixo): a conta volta a ficar bloqueada até confirmar o endereço novo.
- **Campanhas publicadas** de contas não confirmadas continuam no ar para os participantes.
- **No painel**: `RequireAuth` manda toda rota do painel para `/account/confirm-email` (exceto `/account/edit-account`), e qualquer `403` `EMAIL_NOT_CONFIRMED` faz o mesmo. A tela mostra o e-mail da conta e os botões **Reenviar e-mail**, **Já confirmei** (recarrega o perfil; também ao voltar o foco à aba), **Corrigir e-mail** e **Sair**.

```mermaid
flowchart TD
    A[Organizador entra no painel] --> B{E-mail confirmado?}
    B -- Sim --> C[Painel liberado]
    B -- Não --> D["/account/confirm-email (bloqueio)"]
    D --> E[Reenviar e-mail]
    D --> F[Corrigir e-mail]
    E --> G[Organizador abre o link]
    G --> H["Cache de 30 s invalidado"]
    H --> I[Já confirmei ou foco na aba]
    I --> C
    C --> J[Pedido à API]
    J --> K{users.email_confirmed_at preenchido?}
    K -- Sim --> L[Ação executada]
    K -- Não --> M["403 EMAIL_NOT_CONFIRMED → tela de bloqueio"]
```

### Reenvio e troca de e-mail

- **Reenvio** (`POST api/auth/resend-confirmation`, autenticado): 1 por minuto e 5 por hora por conta, mais a policy `email` por IP. Respostas:

| Situação | Resposta |
|---|---|
| Enviado | `200 { sucesso: true }` |
| Já confirmado | `400` `EMAIL_ALREADY_CONFIRMED` |
| Limite da conta | `429` `CONFIRMATION_RATE_LIMITED` + `retryAfterSeconds` |
| Falha do provedor | `502` `SEND_FAILED` |

- **O envio automático consome a vaga do limite**: o e-mail do cadastro e o da troca de e-mail contam como um pedido. Por isso, um reenvio logo depois do cadastro responde `429` com `retryAfterSeconds: 60`.
- **Troca de e-mail** (`PUT api/auth/me` com endereço diferente): a conta volta a não confirmada (e o painel fica bloqueado até confirmar), o endereço novo recebe `account-confirm-email` e a tela "Editar conta" avisa "Enviamos um link para o novo e-mail". Um link enviado ao endereço antigo deixa de valer.
- **Página `/account/confirm-email`** (`Pages/ConfirmAccountEmailPage`) tem dois modos: com `?code=`, chama a API uma vez e mostra carregando, sucesso ou vencido/usado/inválido (logado, atualiza o estado no `AuthContext`; sem sessão, oferece "Entrar"); sem código e com sessão não confirmada, é a tela de bloqueio descrita acima.

---

## Confirmação do participante

A confirmação do participante vale **para a campanha toda**: uma vez confirmado (`clients.email_verified = true` e `email_verified_at`), ele fica confirmado naquela campanha, com ou sem a tarefa "Confirmar e-mail". O estado nunca volta para falso.

- **Pedir o link**: `POST api/Public/send-confirmation` com `{ token }` (token secreto). Sempre `200`; recusas com `sucesso: false` e `code`:

| `code` | Quando |
|---|---|
| `client_not_found` | Token inválido |
| `EMAIL_REQUIRED` | Participante sem e-mail (campanha que não pede e-mail) |
| `EMAIL_ALREADY_CONFIRMED` | Já confirmado |
| `CONFIRMATION_RATE_LIMITED` | Mais de 1 pedido por minuto deste participante (com `retryAfterSeconds`) |
| `SEND_FAILED` | O provedor recusou ou está fora do ar |

- **Abrir o link**: a página `/c/:slug/confirm-email?code=` (`Pages/ConfirmParticipantEmailPage`) chama `POST api/Public/confirm-email` e mostra o resultado (com os pontos ganhos) e o botão "Voltar para a campanha". Na mesma operação, o servidor:
  1. marca o e-mail como confirmado, **mesmo com a campanha encerrada** (aí os pontos não entram);
  2. credita a tarefa **Confirmar e-mail (50)**, se a campanha tiver, pelas regras normais de cumprimento (campanha aberta, obrigatórias primeiro, desbloqueio, uma vez só);
  3. se a campanha exige confirmação, processa a **indicação adiada** desse participante (veja abaixo).
- **Tarefa adicionada depois**: se o participante já confirmou e a tarefa 50 aparece depois, o `complete-entry` credita direto (o cartão mostra "Confirmar" e conclui na hora).
- **Cartão "Confirmar e-mail"** (`Components/EntryMethodCard/ConfirmEmailCard.tsx`): estados `available` (Enviar link de confirmação), `sent` (enviamos um link para …; reenviar após 60 s, com a contagem anunciada só em 60, 30 e 10 s), `done` e `noEmail` (a tarefa não pode ser cumprida, com o motivo). O estado de confirmação vem do GraphQL público `myParticipant(token) { emailVerified }`.

Regras da tarefa 50 e da 51 no catálogo, no validador e no cumprimento: veja [`METODOS_DE_PONTUAR.pt-BR.md`](METODOS_DE_PONTUAR.pt-BR.md#ações-de-e-mail).

```mermaid
sequenceDiagram
    participant P as Participante
    participant W as Página da campanha
    participant API as PublicController
    participant C as EmailConfirmationService
    participant M as MailerSend
    P->>W: Toca em "Enviar link de confirmação"
    W->>API: POST send-confirmation (token)
    API->>C: Limite de 1/min do participante
    C->>C: Invalida links anteriores e grava o hash do novo (24 h)
    C->>M: participant-confirm-email no idioma do participante
    API-->>W: sucesso (ou CONFIRMATION_RATE_LIMITED / SEND_FAILED)
    P->>W: Abre /c/slug/confirm-email?code=...
    W->>API: POST confirm-email (code)
    API->>C: Confere hash, validade, uso e e-mail do link
    alt Link válido
        C->>C: email_verified = true e email_verified_at
        C->>C: Credita a tarefa 50 pelas regras de cumprimento
        C->>C: Campanha exige confirmação? CreditReferral da indicação adiada
        API-->>W: 200 sucesso, campaignSlug, entriesEarned, totalEntries
    else Vencido, usado ou inválido
        API-->>W: 200 sucesso false + code (+ campaignSlug)
    end
```

---

## Campanha que exige confirmação de e-mail

A opção **"Exigir confirmação de e-mail"** fica no passo **Login** do construtor (grupo Verificação, campo `requireEmailVerification`). Com ela ligada:

- **"E-mail obrigatório" fica ligado e travado** no construtor (sem e-mail, o participante não teria como cumprir nada). O construtor grava `emailRequired: true` sempre que a verificação está ligada.
- **Na inscrição**, o participante recebe o link sem pedir: dentro de `participant-welcome`, se as boas-vindas estiverem ligadas (um e-mail só), ou em `participant-confirm-email`. Esse envio automático conta como o pedido do minuto (um `send-confirmation` logo depois responde `CONFIRMATION_RATE_LIMITED`).
- **Até confirmar**, a página mostra o aviso fixo "Confirme seu e-mail para começar a ganhar pontos" com "Reenviar link", e os cartões ficam no estado `waitingEmail` (botão desabilitado com o motivo).
- **No servidor (regra 4b)**: logo depois de "campanha aberta", `complete-entry`, `submit-entry` e `invite-friends` recusam qualquer tarefa com `EMAIL_NOT_CONFIRMED` enquanto o participante não confirmar. A exceção é a tarefa 50, que segue a regra dela.
- **Indicação adiada**: quando um amigo se inscreve pelo link de indicação (ou pelo link do convite), a indicação é **registrada**, mas os pontos de "Indicar amigos" para quem indicou só entram quando o **amigo confirma** o e-mail. No momento da confirmação, valem as regras de sempre (campanha aberta, tarefa 3 liberada para quem indicou, limite). Além disso, **quem indicou também precisa estar confirmado**: se não estiver, a indicação fica registrada sem pontos e não pontua depois (sem crédito retroativo).

---

## Convites por e-mail

A tarefa **Convidar amigos por e-mail (51)** deixa o participante digitar até 5 e-mails de amigos; o Viralt envia a cada um o convite `friend-invite` com o nome do participante, o título da campanha e o link de indicação dele.

- **Pontos no envio**: cada convite **enviado com sucesso** credita os pontos da tarefa na hora (uma linha em `client_entries` por convite). Um endereço que não existe conta como enviado: o Viralt não espera confirmação de entrega.
- **Limites**: até **5 e-mails por envio** (fora de 1 a 5 → `400`); até **20 convites por participante por campanha**, ou menos se o organizador definir "Convites que pontuam" (`referralLimit`, 1 a 20; vazio = 20); **um convite por e-mail de destino por campanha** (índice único `(campaign_id, email)`).
- **Status por e-mail**, avaliados nesta ordem:

| `status` | Quando |
|---|---|
| `INVALID_EMAIL` | Formato inválido ou acima de 180 caracteres |
| `SELF` | O próprio e-mail do participante |
| `DUPLICATE` | Repetido na mesma lista (comparação sem caixa e sem espaços nas pontas) |
| `ALREADY_INVITED` | Já convidado nesta campanha, por qualquer participante |
| `ALREADY_REGISTERED` | Já inscrito na campanha |
| `LIMIT_REACHED` | Limite de convites do participante atingido |
| `sent` | Convite gravado, pontos creditados e e-mail enviado |
| `SEND_FAILED` | O envio falhou: o convite e os pontos daquele e-mail são desfeitos |

- **Resposta** (`200`): `{ sucesso: true, results: [{ email, status }], entriesEarned, totalEntries }`. Se nenhum e-mail foi enviado: `sucesso: false`, `code: NO_INVITE_SENT`, com os `results`. Antes dos e-mails, valem as regras de cumprimento (campanha aberta, confirmação exigida, obrigatórias, desbloqueio); recusa de regra volta com o `code` dela.
- **O e-mail do convidado nunca aparece inteiro** fora da resposta do próprio envio: a lista "Convites enviados" do cartão vem do GraphQL `myInvites(token) { maskedEmail createdAt registered }`, com o endereço mascarado (`f1***@x.com`, `an***@gmail.com`). Também não vai para o log.
- **Amigo que se inscreve**: se o e-mail inscrito tem convite na campanha, o convite é marcado como inscrito (`registered_client_id`; o cartão mostra "inscreveu-se"). Se ele usou o link do convite, vale também como indicação para a tarefa "Indicar amigos", quando a campanha tiver essa tarefa. Quem se inscreve **sem** usar o link não conta como indicação (o vínculo é pelo link).
- **Cartão** (`Components/EntryMethodCard/InviteFriendsForm.tsx`): até 5 campos de e-mail (adicionar e remover), resultado por e-mail com ícone e texto, lista mascarada, pontos ganhos e contador "N de M convites" (estado `inviteCapped` no limite).

```mermaid
sequenceDiagram
    participant P as Participante
    participant API as PublicController
    participant I as EmailInviteService
    participant DB as PostgreSQL
    participant M as MailerSend
    P->>API: POST invite-friends (token, entryId, emails 1 a 5)
    API->>I: Regras de cumprimento da tarefa 51 (inclui 4b)
    loop Cada e-mail, na ordem
        I->>I: Formato, próprio, repetido, já convidado, já inscrito, limite
        alt Aceito
            I->>DB: Grava email_invites + client_entries + total (um SaveChanges)
            I->>M: friend-invite com o link ?ref= de quem convidou
            alt Envio ok
                I-->>I: status sent
            else Falha do provedor
                I->>DB: Desfaz convite e pontos
                I-->>I: status SEND_FAILED
            end
        else Recusado
            I-->>I: status do motivo
        end
    end
    API-->>P: results por e-mail, entriesEarned, totalEntries (ou NO_INVITE_SENT)
```

---

## Aviso de expiração de token de acesso

Desde a feature 013, o organizador pode criar **tokens de acesso pessoais** (`vrt_pat_…`) para usar o servidor MCP com assistentes de IA (veja [`MCP.pt-BR.md`](MCP.pt-BR.md)). O modelo `access-token-expiring` avisa que um desses tokens está perto de expirar.

- **Quando sai**: o `AccessTokenExpiryNoticeService` (serviço em background hospedado na API) roda na subida e depois **a cada 1 hora**. Ele pega os tokens **ativos** (não revogados, não expirados) que expiram em **7 dias ou menos** e ainda não receberam o aviso.
- **Uma vez por token**: antes de enviar, o serviço marca o token com `UPDATE … WHERE expiry_notice_sent_at IS NULL`. Assim o aviso sai uma vez só, mesmo com mais de uma réplica. Falha de envio vai para o log (só o `pat_id`) e **não é repetida**.
- **Sem aviso**: token criado já com 7 dias ou menos de validade, token revogado ou expirado, e conta inativa ou sem e-mail.
- **Idioma**: **pt**, como todo e-mail do organizador. Os arquivos `en/` e `es/` existem na pasta de modelos, mas não são usados por enquanto.
- **Assunto**: "Seu token de acesso do Viralt expira em {{days}} dias".
- **Nunca leva o valor do token**, só o nome e o prefixo. O botão leva à tela de tokens, onde o organizador cria outro e revoga o antigo.

| Campo | Conteúdo |
|---|---|
| `name` | Nome do organizador (vazio → saudação neutra) |
| `tokenName` | Nome dado ao token (ex.: "Claude no notebook") |
| `tokenPrefix` | Início do token, 12 caracteres (`vrt_pat_Ab3x`); o modelo mostra seguido de "…" |
| `expiresAt` | Data e hora da expiração no formato do organizador: `dd/MM/yyyy às HH:mm (horário de Brasília)` |
| `days` | Dias que faltam, arredondados para cima (mínimo 1) |
| `manageUrl` | `{Frontend__BaseUrl}/account/access-tokens` |

O modelo aparece na pré-visualização de Development (`GET /api/dev/email-preview/access-token-expiring?lang=pt`), com os dados de exemplo de `EmailTemplateSamples`.

---

## Convite para o time

Desde a feature 016, o dono de um time pode convidar pessoas por e-mail (veja [`TIMES.pt-BR.md`](TIMES.pt-BR.md#convites)). O modelo `team-invite` leva o link do convite.

- **Quando sai**: `POST api/Team/invite-email` (painel em `/team` ou ferramenta MCP `team_invite_email`), montado por `TeamInviteService` e enviado por `EmailNotificationService.SendTeamInviteAsync`.
- **Idioma**: só **pt**, como os demais e-mails ao organizador. Remetente padrão do Viralt (sem marca).
- **Assunto**: "{{ownerName}} convidou você para o time no Viralt".
- **Link**: `{Frontend__BaseUrl}/invite/{token}`, com token `vrt_inv_…` de uso único, válido por **7 dias** (`Teams__EmailInviteDays`) e aceito só pela conta com aquele e-mail. O banco guarda só o SHA-256 do token.
- **Reenvio**: convidar de novo o mesmo e-mail revoga o convite pendente e envia um novo link.
- **Limites**: policy `email` (10/min por IP) + **30 convites por e-mail por dia por dono** (`Teams__MaxEmailInvitesPerDay`, `400` `TEAM_INVITE_LIMIT`).
- **Falha de envio**: o convite fica criado e a resposta avisa ("Convite criado, mas o e-mail não pôde ser enviado agora. Tente reenviar em alguns minutos."). O log não leva o link nem o token.

| Campo | Conteúdo |
|---|---|
| `ownerName` | Nome do dono do time (vazio → e-mail do dono) |
| `inviteLink` | `{Frontend__BaseUrl}/invite/{token}` |
| `expiresAt` | Validade no formato do organizador: `dd/MM/yyyy às HH:mm (horário de Brasília)` |

Pré-visualização em Development: `GET /api/dev/email-preview/team-invite?lang=pt`.

---

## Plano e pagamento

Desde a feature 017, a conta tem um plano pago por assinatura mensal (veja [`PLANOS.pt-BR.md`](PLANOS.pt-BR.md)). Cinco modelos avisam o **organizador** sobre a assinatura. Todos existem só em `pt`, saem como Viralt e sempre com a linha "Viralt" no rodapé.

| Modelo | Quem dispara | Quando |
|---|---|---|
| `payment-confirmed` | `PaymentApplyService` | Pagamento aplicado (primeira cobrança, upgrade ou renovação), uma vez por pedido |
| `payment-pending` | `PaymentApplyService` | Cobrança de renovação por PIX ou boleto gerada (renovação no cartão não gera este e-mail) |
| `payment-overdue` | `PaymentApplyService` e `PaymentReconciliationService` | Renovação vencida sem pagamento; `reminder` = lembrete enviado `Payments__OverdueSecondNoticeDays` (3) dias depois, uma vez só |
| `plan-downgraded` | `PaymentReconciliationService` | Fim da cobertura paga (tolerância esgotada ou assinatura cancelada no fim do período): a conta voltou ao Gratuito; um e-mail por volta |
| `subscription-canceled` | `BillingService` | O dono cancelou a assinatura (`DELETE api/Billing/subscription`) |

Campos:

| Campo | Valor |
|---|---|
| `planUrl` / `payUrl` | `{Frontend__BaseUrl}/account/plan` (nunca uma página do provedor de pagamento) |
| `amount` | Valor em reais, por exemplo "R$ 99,90" |
| `paymentMethod` | "PIX", "boleto" ou "cartão de crédito" |
| `paidAt` | `dd/MM/yyyy às HH:mm (horário de Brasília)` |
| `renewsAt`, `dueDate`, `graceUntil`, `endsAt` | `dd/MM/yyyy` (Brasília); blocos opcionais, somem quando vazios |
| `planName`, `previousPlanName` | Nome do plano ("Basic", "Business"…) |

- Os e-mails **nunca** citam o nome do provedor, ids de cobrança, número do cartão ou CPF/CNPJ. O provedor tem as notificações próprias desligadas: só o Viralt avisa o organizador.
- Falha de envio é registrada no log e nunca desfaz o pagamento, a troca de plano nem o cancelamento. A conciliação marca no banco o lembrete e a volta ao Gratuito antes de enviar, então réplicas e reinícios não repetem e-mails.
- Pré-visualização em Development: `GET /api/dev/email-preview/{payment-confirmed|payment-pending|payment-overdue|plan-downgraded|subscription-canceled}?lang=pt` (`variant=alt` mostra o upgrade com crédito, o lembrete e os blocos vazios).

---

## Limites de envio


| Limite | Onde | Valor | Acima do limite |
|---|---|---|---|
| Policy **`email`** (por IP) | `send-confirmation`, `invite-friends`, `auth/resend-confirmation`, `auth/forgot-password` e `Team/invite-email` | **10 por minuto por IP**, janela fixa, **um contador único** para as rotas | `429` sem corpo `sucesso` |
| Dono do time | `Team/invite-email` | **30 por dia** (`Teams__MaxEmailInvitesPerDay`) | `400` `TEAM_INVITE_LIMIT` |
| Policy **`auth`** (por IP) | `auth/register`, `login`, `forgot-password`, `reset-password` e os dois `confirm-email` | 10 por minuto por IP | `429` |
| Participante | `send-confirmation` | **1 por minuto** (chave `email-confirm:client:{clientId}`) | `200` com `CONFIRMATION_RATE_LIMITED` + `retryAfterSeconds` |
| Organizador | `resend-confirmation` | **1 por minuto e 5 por hora** (chave `email-confirm:user:{userId}`) | `429` com `CONFIRMATION_RATE_LIMITED` + `retryAfterSeconds` |
| Convites | `invite-friends` | 5 por envio, 20 por participante por campanha (ou `referralLimit`), 1 por e-mail de destino por campanha | `400` (mais de 5) ou status por e-mail |

- A policy `email` é um **limitador global** do ASP.NET que só conta as rotas marcadas com o atributo **`[EmailRateLimit]`** (`backend/Viralt.Application/EmailRateLimitAttribute.cs`). Assim ela se soma à policy própria da rota: o `forgot-password` tem **`auth` e `email`** ao mesmo tempo.
- Os limites por participante e por organizador ficam no `EmailSendLimiter` (janelas deslizantes no `IMemoryCache` singleton). Não são persistidos: reiniciar a API zera os contadores (o cluster roda 1 réplica).
- **Envio automático consome a vaga**: o link enviado no cadastro, na troca de e-mail da conta e na inscrição em campanha que exige confirmação conta como um pedido no limite de reenvio.

---

## Falhas do provedor

O `MailerSendAppService` nunca devolve "falso" em silêncio: toda falha vira `MailerSendException` (token ausente, `401`/`403`, `422`, `429` por minuto ou cota diária, `5xx`, timeout, destinatário suprimido). Falta de `Frontend__BaseUrl`, campo ausente no modelo (`EmailTemplateException`) e destinatário sem e-mail também são falhas de envio.

O que acontece em cada fluxo:

| Fluxo | Efeito da falha |
|---|---|
| Cadastro da conta, troca de e-mail da conta | A conta é gravada normalmente; a resposta não muda. O organizador usa o reenvio do painel |
| Reenvio da confirmação da conta | `502` `SEND_FAILED` |
| Esqueci a senha | Resposta igual para e-mail existente e inexistente (nada muda para o usuário) |
| Troca e redefinição de senha | A senha é trocada; o aviso `password-changed` simplesmente não chega |
| Inscrição do participante (boas-vindas e confirmação) | A inscrição é concluída; o participante pode pedir o link pelo cartão ou pelo aviso |
| `send-confirmation` | `200` com `sucesso: false`, `code: SEND_FAILED` |
| `invite-friends` | Aquele e-mail volta `SEND_FAILED`, com o convite e os pontos desfeitos; os demais seguem |
| Aviso ao ganhador | O ganhador fica como não notificado e entra na lista de falhas do "notificar todos" |
| Aviso de expiração de token de acesso | O token já fica marcado como avisado; a falha vai para o log e o aviso não é reenviado |
| Convite para o time | O convite fica criado; a resposta avisa que o e-mail não saiu e o dono pode reenviar |

**O que vai para o log**: `LogError` com o **id do modelo**, o tipo de destinatário (usuário ou participante) e o **id** dele, mais a exceção (cujas mensagens só descrevem a falha, por exemplo "MailerSend: limite de requisições por minuto atingido").

**O que nunca vai para o log**: o código ou o token do link, o link de confirmação ou de redefinição, a senha, o corpo do e-mail e o e-mail do amigo convidado (o convite é identificado pelo id de quem convidou ou pelo id do convite). O token da MailerSend também nunca aparece.

---

## Configuração

| Chave da API | Variável do `.env` (docker-compose) | Uso |
|---|---|---|
| `MailerSend__ApiToken` | `MAILERSEND_API_TOKEN` | Token da MailerSend (**secret**). Sem ele, o envio falha no primeiro uso, não na subida |
| `MailerSend__FromEmail` | `MAILERSEND_FROM_EMAIL` | Remetente (padrão `noreply@viralt.site`; o domínio `viralt.site` precisa estar verificado na MailerSend) |
| `MailerSend__FromName` | `MAILERSEND_FROM_NAME` | Nome do remetente (padrão `Viralt`). Nos e-mails de participante de campanhas com marca, o nome vira `{marca} via Viralt` (veja [Remetente e marca](#remetente-e-marca)) |
| `MailerSend__ApiUrl` | — | URL da API (padrão `https://api.mailersend.com/v1/`). Nos testes locais, aponta para um receptor falso |
| `MailerSend__TimeoutSeconds` | — | Timeout das chamadas (padrão 30 s) |
| `Frontend__BaseUrl` | `FRONTEND_BASE_URL` | Base de **todos os links dos e-mails** (confirmação, redefinição, recuperação, indicação, convite) e do `siteUrl` da logo. Sem ela, o envio falha e é registrado; a ação principal segue |

⚠️ Nunca versione o token da MailerSend. Em produção, ele vem dos secrets do environment `production` do GitHub (veja [`deploy/k8s/README.md`](../deploy/k8s/README.md)).

Para testar sem enviar e-mail real, aponte `MailerSend__ApiUrl` para um receptor HTTP local que responda `202` em `POST /v1/email` (foi assim que a feature 010 foi validada, em `specs/010-transactional-emails/validation.md`).

---

## Referência para desenvolvimento

### Endpoints

| Método | Rota | Auth | Rate limit | Descrição |
|---|---|---|---|---|
| POST | `/api/auth/register` | Não | `auth` | Cria a conta (`emailConfirmed: false`) e envia `account-welcome` |
| PUT | `/api/auth/me` | Sim | — | E-mail diferente → `emailConfirmed: false` e `account-confirm-email` |
| POST | `/api/auth/confirm-email` | Não | `auth` | `{ code }` → `200` / `400` com `code` |
| POST | `/api/auth/resend-confirmation` | Sim | `email` | Novo link da conta (`200`, `400`, `429`, `502`) |
| * | Toda rota autenticada fora das exceções | Sim | — | Conta sem e-mail confirmado → `403` `EMAIL_NOT_CONFIRMED` (feature 016) |
| POST | `/api/Team/invite-email` | Sim | `email` | `team-invite` (30/dia por dono) |
| POST | `/api/auth/forgot-password` | Não | `auth` + `email` | `password-reset` |
| POST | `/api/auth/change-password`, `/api/auth/reset-password` | Sim / Não | — / `auth` | Depois do sucesso, `password-changed` |
| POST | `/api/Public/register` | Não | — | Aceita `language` (`pt`, `en`, `es`); boas-vindas e/ou confirmação; marca o convite como inscrito |
| POST | `/api/Public/send-confirmation` | Não (token) | `email` | `{ token }` → `200` com `sucesso` e `code` |
| POST | `/api/Public/confirm-email` | Não | `auth` | `{ code }` → sempre `200` |
| POST | `/api/Public/invite-friends` | Não (token) | `email` | `{ token, entryId, emails[] }` |
| GET | `/api/dev/email-preview[/{templateId}]` | Não | — | Só em Development (`404` fora) |

### GraphQL público

```graphql
myParticipant(token: String!): { emailVerified: Boolean! }
myInvites(token: String!): [{ maskedEmail: String!, createdAt: DateTime!, registered: Boolean! }]
```

### Dados

Migration **`AddTransactionalEmails`**:

- tabelas novas `email_confirmation_tokens` e `email_invites` (veja o ER em [`METODOS_DE_PONTUAR.pt-BR.md`](METODOS_DE_PONTUAR.pt-BR.md#dados));
- `users.email_confirmed_at` (preenchida com `created_at` nas contas existentes);
- `clients.email_verified_at` e `clients.language`.

### Arquivos principais

| Camada | Arquivo |
|---|---|
| Modelos e `README.md` dos modelos | `backend/Viralt.Infra/EmailTemplates/` (fonte do design: `docs/design/email/`) |
| Motor de modelos e dados de exemplo | `backend/Viralt.Infra/AppServices/EmailTemplateService.cs`, `EmailTemplateSamples.cs` |
| Ids dos modelos (`EmailTemplateIds`) e contrato | `backend/Viralt.Infra.Interfaces/AppServices/IEmailTemplateService.cs` |
| Cliente da MailerSend | `backend/Viralt.Infra/AppServices/MailerSendAppService.cs` |
| Campos, links, remetente da marca (`BRAND_SENDER_FORMAT`, reply-to) e tratamento de falha | `backend/Viralt.Domain/Services/EmailNotificationService.cs` |
| `ReplyTo` e remetente só com nome | `backend/Viralt.DTO/MailerSend/MailerInfo.cs`, `backend/Viralt.Infra/AppServices/MailerSendAppService.cs` |
| Tokens, confirmação do participante e e-mails da inscrição | `backend/Viralt.Domain/Services/EmailConfirmationService.cs` |
| Convites por e-mail | `backend/Viralt.Domain/Services/EmailInviteService.cs`, `Viralt.Domain/Utils/EmailMasker.cs` |
| Limites por participante e organizador | `backend/Viralt.Domain/Services/EmailSendLimiter.cs` |
| Confirmação da conta, reenvio e avisos de senha | `backend/Viralt.Domain/Services/AuthService.cs` |
| Aviso de expiração de token de acesso | `backend/Viralt.API/Services/AccessTokenExpiryNoticeService.cs` |
| Convite para o time | `backend/Viralt.Domain/Services/TeamInviteService.cs` |
| E-mails de plano e pagamento (feature 017) | `backend/Viralt.Domain/Services/PaymentApplyService.cs`, `PaymentReconciliationService.cs`, `BillingService.cs`; linha "Viralt" do rodapé: `showViraltBadge` no `EmailNotificationService.cs` e nos `_layout` |
| Bloqueio de conta não confirmada | `backend/Viralt.API/Auth/RequireConfirmedEmailFilter.cs`, `AllowUnconfirmedEmailAttribute.cs`, `backend/Viralt.Domain/Services/AccessService.cs` |
| Regra 4b, tipos 50 e 51 e indicação adiada | `backend/Viralt.Domain/Services/EntryCompletionService.cs` |
| Policy `email` e atributo | `backend/Viralt.Application/Startup.cs`, `EmailRateLimitAttribute.cs` |
| Endpoints | `backend/Viralt.API/Controllers/AuthController.cs`, `PublicController.cs`, `DevEmailPreviewController.cs` |
| GraphQL público | `backend/Viralt.GraphQL/Public/PublicQuery.cs` |
| Páginas de confirmação | `frontend/src/Pages/ConfirmAccountEmailPage`, `frontend/src/Pages/ConfirmParticipantEmailPage` |
| Aviso do painel | `frontend/src/Components/EmailConfirmationBanner` |
| Cartões | `frontend/src/Components/EntryMethodCard/ConfirmEmailCard.tsx`, `InviteFriendsForm.tsx` |
| Testes | `backend/Viralt.Tests/Infra/AppServices/EmailTemplateServiceTests.cs`, `Domain/Services/Email*Tests.cs` (inclui `EmailBrandSenderTests.cs`), `AuthServiceEmailTests.cs`, `EmailVerificationRequiredTests.cs`, `API/Controllers/*EmailTests.cs`, `DevEmailPreviewControllerTests.cs` |
| Especificação | `specs/010-transactional-emails/`; remetente da marca em `specs/014-brands/` (research R9); convite de time e bloqueio em `specs/016-teams/` |
