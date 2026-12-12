# Times, convites, permissões por marca e e-mail confirmado (feature 016, T001)

Especificação de design da feature `specs/016-teams` (US1–US4, FR-001..FR-016), seguindo
`contracts/ui.md`, `contracts/api-team.md` e `contracts/access-matrix.md`. Destino: `react-developer`
(Tailwind 4 + tokens do `theme.css` + `frontend/src/Components/ui/`). **Não é código React.**

- **Sem token novo.** Só o `theme.css` vigente (`tokens.md`): neutros (`background`, `surface`,
  `surface-2`, `muted`, `muted-foreground`, `border`, `input`), papéis (`primary`, `secondary`,
  `accent`, `link`) e estados (`success`, `warning`, `danger`, `info` + `*-subtle`). Nenhum hex no
  `.tsx`, nenhuma paleta padrão do Tailwind.
- **Componentes usados** (existentes): `PageContainer`/`PageHeader`, `Card*`, `Button`, `Badge`,
  `Alert`, `Input`, `Field`, `Select`, `Checkbox`, `Table`, `Modal`, `useConfirm`, `DropdownMenu`,
  `Avatar`, `Skeleton`, `Spinner`, `BrandLogoFrame`, toasts `sonner`, ícones FontAwesome (solid).
- **Componentes novos** (pequenos, em `Components/`): `TeamOwnerBadge` (§6.1), `ReadOnlyNotice`
  (§6.3), `CopyOnceField` (§2.4; extrair o padrão de `access-tokens.md` §6.2/§8 se ainda não for
  reutilizável), `BrandPermissionMatrix` (§2.5).
- Padrões de base: `components.md` §0 (foco `outline-ring`, alvo ≥ 44 px, `motion-safe:`), §18
  (sidebar), `access-tokens.md` §6.2 (valor mostrado uma única vez), §8 (copiar), §9 (revogar),
  `brands.md` §1 (porta-retrato do logo), `campaign-detail.md` §7 (barra de filtros).
- **Status: aguardando revisão.**

---

## 1. Direção visual

**"Crachá de equipe"**: o time é uma lista de pessoas com crachás de acesso. Mesma linguagem do
painel (cartões `surface`, títulos Fredoka, texto Figtree, densidade de tabela). Dois sotaques só:

1. **Selo de dono** (`TeamOwnerBadge`): tudo que não é do usuário leva "Time de {dono}" em
   `Badge variant="info"` com `faUserGroup`. Informação sempre em texto, nunca só por cor/ícone.
2. **Acesso como texto, não como estado escondido**: "Pode editar" / "Só leitura" sempre escritos;
   ações sem permissão **somem** (não ficam desabilitadas) e um aviso único explica o porquê.

Prioridades (`ui-ux-pro-max`): acessibilidade (matriz de checkboxes navegável e rotulada por
membro × marca) → toque (≥ 44 px, inclusive nas células da matriz) → clareza de regra (limites,
erros de convite e leitura explicados em frase) → layout → cor → movimento (nenhuma animação nova).

---

## 2. Página `/team` (dono do time)

Rota nova dentro de `RequireAuth`. Título do documento: `Time | {site}`. Sempre visível para
qualquer usuário confirmado (todo usuário é dono do próprio time, FR-001).

### 2.1 Estrutura

`PageContainer` (`default`) + `py-6 lg:py-8`, coluna única `flex flex-col gap-8`.

```
┌ PageHeader ─────────────────────────────────────────────────────────────────────────────┐
│ Seu time                     [▮▮▮▯▯ 3/20 membros] [✉ Convidar por e-mail] [🔗 Gerar link]│
│ Membros veem todas as suas marcas. Você escolhe em quais marcas cada um pode editar.     │
└──────────────────────────────────────────────────────────────────────────────────────────┘
(Alert warning de limite, só com count ≥ maxMembers)
┌ Card "Membros" (n) ───────────────────────────────────────────────────────────────────────┐
│ tabela §2.5 (com matriz marca × "Pode editar")                                            │
└──────────────────────────────────────────────────────────────────────────────────────────┘
┌ Card "Convites" (n) ──────────────────────────────────────────────────────────────────────┐
│ tabela §2.6                                                                               │
└──────────────────────────────────────────────────────────────────────────────────────────┘
┌ Card "Times de que você participa" ───────────────────────────────────────────────────────┐
│ lista §2.7 (oculta se 0)                                                                  │
└──────────────────────────────────────────────────────────────────────────────────────────┘
```

Fonte: `GET api/Team` (membros, convites, marcas, `count`, `maxMembers`) + `GET api/Team/memberships`
em paralelo; falha de uma não derruba a outra seção.

### 2.2 Cabeçalho e contador `{n}/{max}`

- `<p id="team-usage" class="flex items-center gap-2 text-sm text-muted-foreground">` com
  "**3**/20 membros" (`tabular-nums`, número `font-semibold text-foreground`). Barra decorativa
  `aria-hidden` igual a `brands.md` §4.2 (`bg-secondary`; no limite `bg-warning`). `max` vem de
  `maxMembers`; nunca fixar 20.
- Ações: `Button variant="primary"` `faEnvelope` "Convidar por e-mail" e `Button variant="outline"`
  `faLink` "Gerar link de convite". Abaixo de `sm`, quebram linha e viram `fullWidth`.
- **No limite** (`count >= maxMembers`): os dois botões ficam focáveis com `aria-disabled="true"`
  (+ `opacity-50 cursor-not-allowed`, `onClick` sem efeito, `aria-describedby="team-limit-note"`),
  e `Alert variant="warning"` `id="team-limit-note"`: **"Seu time chegou ao limite de 20
  membros."** "Remova um membro ou revogue convites para convidar outra pessoa."

### 2.3 Modal "Convidar por e-mail"

`Modal size="sm"`, título **Convidar por e-mail**, descrição "A pessoa recebe um link válido por 7
dias. Só esse e-mail pode aceitar."

- `Field` + `Input type="email" autoComplete="off" inputMode="email"` **E-mail** (foco inicial,
  validação de formato no envio, não a cada tecla).
- Rodapé: "Cancelar" (`outline`) + "Enviar convite" (`primary`, `loading` "Enviando…").
- Sucesso: fecha, `toast.success("Convite enviado para {email}.")`, recarrega a tabela de convites
  e foca a linha nova. Se já havia pendente para o e-mail, toast "Convite reenviado para {email}. O
  anterior foi cancelado." (o modal não precisa avisar antes; a regra está na descrição).
- Erros por `code` (texto em `FieldError` do campo, foco volta ao campo; erros de time em `Alert
  danger` no topo do modal):

| `code` | Onde | Texto |
|---|---|---|
| `INVALID_EMAIL` | campo | Informe um e-mail válido. |
| `CANNOT_INVITE_SELF` | campo | Este é o seu e-mail. Convide outra pessoa. |
| `ALREADY_MEMBER` | campo | Esta pessoa já faz parte do seu time. |
| `TEAM_FULL` | alerta | Seu time está cheio. Remova um membro para convidar outra pessoa. |
| `TEAM_INVITE_LIMIT` / 429 | alerta | Você enviou muitos convites agora. Tente de novo em alguns minutos. |

### 2.4 Modal "Gerar link de convite" (2 passos)

**Passo 1 — dados.** `Modal size="sm"`, título **Gerar link de convite**, descrição "Qualquer
pessoa com o link e conta confirmada pode entrar no seu time enquanto ele valer."

- **Validade**: `Select` nativo "Validade" com 1, 3, 7 (padrão), 14 e 30 dias (`{n} dias` /
  `1 dia`). Abaixo, `FieldHint` "Expira em {data dd/MM/yyyy HH:mm}" recalculado.
  (Se o produto quiser qualquer valor 1–30: `Input type="number" min=1 max=30` com sufixo "dias";
  o Select é preferido por evitar erro de digitação.)
- **Limite de usos**: `Checkbox` "Limitar o número de usos"; marcado → revela `Input type="number"
  min=1 max=100` "Número máximo de usos" (padrão 1, `aria-describedby` com "Entre 1 e 100"). Desmarcado
  = `maxUses: null`, hint "Sem limite de usos (até encher o time)".
- Rodapé: "Cancelar" + `primary` "Gerar link" (`loading` "Gerando…"). Erro `TEAM_FULL`: `Alert
  danger` no modal.

**Passo 2 — "Copie o link".** Mesmo modal troca o conteúdo; `preventClose` (Esc/clique fora não
fecham; só X e "Concluir"), como `access-tokens.md` §6.2.

- Título **Copie o link de convite**; descrição "Vale até {data}{, para até N pessoas}."
- `Alert variant="warning"` título **Este link só será mostrado agora**, texto "Copie e envie para
  quem você quer no time. Se perder, revogue este convite e gere outro."
- `CopyOnceField`: `Input readOnly` "Link de convite" `font-mono text-sm`, seleciona tudo no foco,
  foco inicial; `rightSlot` `Button primary size="sm"` `faCopy` "Copiar" (`aria-label` "Copiar link
  de convite"; troca para `faCheck` "Copiado" por 2 s; `min-w-[6.5rem]`; região viva "Link copiado.";
  falha → seleciona e `toast.error` padrão de `access-tokens.md` §8).
- Rodapé: `primary` "Concluir". Ao fechar, a `url` é descartada do estado e a tabela de convites
  recarrega (a linha nova mostra só o prefixo).

### 2.5 Tabela "Membros" e matriz de permissões

`Card` com `CardHeader` "Membros" + contador e `CardDescription` "Todos veem todas as suas marcas e
campanhas. Marque onde cada pessoa pode editar." Excluir marca, convites e permissões são sempre só
seus.

**≥ md (768 px): `Table`**

| Coluna | Conteúdo |
|---|---|
| Membro (`th scope="row"`) | `Avatar size="sm"` (iniciais) + nome `font-medium` + e-mail `text-sm text-muted-foreground break-all` na segunda linha |
| Desde | data `dd/MM/yyyy` (`<time dateTime>`) |
| Pode editar | resumo: "Nenhuma marca" / "2 de 5 marcas" / "Todas as marcas" + `Button variant="outline" size="sm"` `faPen` "Permissões" (`aria-expanded`, `aria-controls="perm-{userId}"`, `aria-label` "Editar permissões de {nome}") |
| Ações | `Button variant="ghost" size="icon"` `faUserMinus` `aria-label` "Remover {nome} do time" |

"Permissões" abre uma **linha de detalhe** logo abaixo do membro (`<tr>` com `td colSpan`), não um
modal: o dono vê o contexto. Uma aberta por vez.

**`BrandPermissionMatrix`** (dentro da linha de detalhe; idem no cartão do celular):

```
┌ fieldset — legend: "Marcas em que Ana Souza pode editar" ─────────────────────────────┐
│ [✓] Selecionar todas                                                                  │
│ ┌──────────────────────┐ ┌──────────────────────┐ ┌──────────────────────┐            │
│ │ [☐] [logo] Pontua    │ │ [☑] [logo] Loja X    │ │ [☐] [P] Padaria Sol  │            │
│ │      Pode editar     │ │      Pode editar     │ │      Pode editar     │            │
│ └──────────────────────┘ └──────────────────────┘ └──────────────────────┘            │
│ Sem marcar, a pessoa só vê a marca.          [Cancelar] [Salvar permissões]           │
└───────────────────────────────────────────────────────────────────────────────────────┘
```

- `<fieldset>` com `legend` (visível, `text-sm font-semibold`). Grade
  `grid gap-2 sm:grid-cols-2 lg:grid-cols-3`. Cada marca é um `Checkbox variant="card"` (alvo ≥ 44 px,
  cartão inteiro clicável): `BrandLogoFrame size="sm"` (`alt=""`) + nome da marca + texto "Pode
  editar". Nome acessível: "{marca}: pode editar".
- **Por que não colunas por marca na tabela**: com 10 marcas a tabela estoura no celular e vira
  rolagem horizontal; a grade dentro do membro dá a mesma matriz (membro × marca) com rótulos
  completos. O resumo "2 de 5 marcas" na linha mantém a leitura em um olhar.
- "Selecionar todas": `Checkbox` tri-estado (`aria-checked="mixed"` parcial).
- Salvar **por membro**: `Button primary` "Salvar permissões" só habilitado com alteração (aqui
  `disabled` nativo é aceitável: o hint "Nenhuma alteração" fica ao lado em `sr-only`); `loading`
  "Salvando…". Envia `PUT .../permissions { writeBrandIds }`. Sucesso: `toast.success("Permissões de
  {nome} salvas.")`, linha fecha, foco volta ao botão "Permissões". Sair com alteração pendente
  (Cancelar/abrir outro membro): `useConfirm` "Descartar as alterações de permissões de {nome}?"
  ("Descartar" / "Continuar editando").
- Sem marcas: no lugar da grade, `text-sm text-muted-foreground` "Você ainda não tem marcas. Membros
  passam a ver e editar marcas assim que você criar uma." + link "Criar marca" → `/brands/new`.
- Erros: `MEMBER_NOT_FOUND` → toast "Esta pessoa não faz mais parte do time. A lista foi
  atualizada." + recarrega; `BRAND_NOT_FOUND` → toast "Uma das marcas não existe mais. A lista foi
  atualizada." + recarrega.

**< md: cartões** (`<ul role="list">`, um `Card` por membro): Avatar + nome (`h3`) + e-mail + "Desde
{data}" + resumo; rodapé com "Permissões" (expande a matriz no próprio cartão) e "Remover"
(`outline`, `faUserMinus`, texto visível).

**Remover membro** — `useConfirm` `tone="danger"`: título "Remover {nome} do time?", texto "{nome}
perde na hora o acesso a todas as suas marcas e campanhas. As campanhas que essa pessoa criou
continuam suas.", "Cancelar" / "Remover do time". Sucesso: toast "{nome} saiu do time.", contador
cai 1, foco no próximo membro (ou no `h2` "Membros", `tabIndex={-1}`).

**Vazio** (0 membros): ícone `faUserGroup` `text-muted-foreground` grande (`aria-hidden`), título
"Seu time ainda está vazio", texto "Convide pessoas para verem suas marcas e, se você quiser,
editarem campanhas.", botões iguais aos do cabeçalho.

**Carregando**: 3 linhas `Skeleton h-14`, `aria-busy`. **Falha**: `Alert danger` "Não foi possível
carregar seu time." + "Tentar de novo" (`faRotateRight`); botões de convite ocultos.

### 2.6 Tabela "Convites"

`Card` "Convites" + `CardDescription` "Convites por e-mail valem 7 dias e só para o e-mail
convidado." Mostra pendentes primeiro, depois os demais (mais recentes antes); aceitos/expirados/
revogados com mais de 30 dias podem ser omitidos pelo front (não obrigatório).

| Coluna | Conteúdo |
|---|---|
| Convite (`th scope="row"`) | e-mail: `faEnvelope` + e-mail; link: `faLink` + `font-mono` "{tokenPrefix}…" + "Link de convite" `text-xs text-muted-foreground` |
| Situação | `Badge`: Pendente `info` · Aceito `success` · Expirado `neutral` · Revogado `danger` (texto sempre) |
| Expira em | `dd/MM/yyyy HH:mm`; expirado: "Expirou em {data}" `text-muted-foreground` |
| Usos | e-mail: "—" (`aria-label` "Não se aplica"); link: "{useCount}/{maxUses}" ou "{useCount} (sem limite)" |
| Ações | só em Pendente: `Button variant="ghost" size="sm"` `faBan` "Revogar" (`aria-label` "Revogar convite para {email}" / "Revogar link {prefixo}") |

- Revogar: `useConfirm` danger — "Revogar este convite?" / "O link deixa de funcionar na hora. Quem
  já entrou continua no time." / "Revogar convite". Sucesso: toast "Convite revogado.", situação vira
  Revogado. 404 `INVITE_NOT_FOUND`: toast "Este convite não foi encontrado. A lista foi
  atualizada." + recarrega.
- Vazio: `text-sm text-muted-foreground` "Nenhum convite enviado."
- < md: mesmos dados em cartões (`dl` com `dt`/`dd`).

### 2.7 "Times de que você participa"

Oculta se `teams.length === 0`. `Card` com `<ul role="list" class="divide-y divide-border">`, uma
linha por time:

```
[Avatar] Time de Carla Mendes                                    [Sair do time]
         Desde 02/11/2026 · Pode editar em 2 marcas
```

- Nome `font-medium`; meta `text-sm text-muted-foreground`: "Pode editar em {n} marcas" / "em 1
  marca" / "Só leitura" (n = `writeBrandIds.length`).
- Link secundário `text-link underline` "Ver marcas" → `/brands?team={ownerUserId}` (se a lista de
  marcas ganhar o filtro; senão `/brands`).
- `Button variant="outline" size="sm"` `faRightFromBracket` "Sair do time" (`aria-label` "Sair do
  time de {dono}"). `useConfirm` danger: "Sair do time de {dono}?" / "Você perde na hora o acesso às
  marcas e campanhas deste time. Para voltar, precisa de um novo convite." / "Sair do time".
  Sucesso: toast "Você saiu do time de {dono}." e a linha some.

---

## 3. Página pública `/invite/:token`

Fora de `RequireAuth`, layout público centrado: `PageContainer variant="narrow"` (ou
`max-w-md mx-auto`), `py-12`, um único `Card` `p-6 sm:p-8 text-center` com `Avatar size="lg"` do
dono no topo. Título do documento: `Convite para o time | {site}`. `GET api/TeamInvite/{token}`.

```
        (Avatar CM)
   Carla Mendes convidou você
     para o time dela no Viralt
 Você poderá ver as marcas e campanhas do time.
 O dono decide onde você pode editar.

   [ Aceitar convite ]            ← varia por estado (tabela abaixo)
```

- `h1` `font-display text-2xl`: **"{dono} convidou você para o time"**. Subtexto fixo acima.
- Convite por e-mail (`kind` e-mail): linha `text-sm text-muted-foreground` "Convite para
  {emailHint}" (`a***@exemplo.com`).

### 3.1 Estado do convite

| Estado | Apresentação |
|---|---|
| Carregando | `Skeleton` do avatar + 2 linhas; `aria-busy` |
| `pending` | conteúdo por sessão (§3.2) |
| `expired` | ícone `faClock` + `h1` **Convite expirado** + "Peça a {dono} um novo convite." + link "Ir para o Viralt" |
| `revoked` | ícone `faBan` + **Convite cancelado** + mesmo texto |
| `accepted` | ícone `faCircleCheck text-success` + **Este convite já foi usado** + (com sessão) "Ir para as marcas" |
| 404 `INVITE_INVALID` | **Convite inválido ou expirado** + "Confira o link ou peça um novo convite." |

Ícones de estado `aria-hidden`, `size-10`, em `text-muted-foreground` (exceto sucesso); o estado
está no título.

### 3.2 Estado da sessão (convite `pending`)

| Sessão | Conteúdo |
|---|---|
| Sem sessão | `Button primary fullWidth` "Entrar para aceitar" → `/account/login?returnUrl=/invite/{token}`; `Button outline fullWidth` "Criar conta" → `/account/new-account?returnUrl=/invite/{token}` (+ `&email=` quando o front tiver o e-mail completo; com só `emailHint` não preencher). Texto `text-xs` "Depois de entrar, você volta para esta página." |
| Com sessão, e-mail não confirmado | `Alert warning` **Confirme seu e-mail para aceitar** "Enviamos um link para {email da sessão}. Depois de confirmar, volte aqui." + `Button outline` "Reenviar e-mail" (mesmo comportamento §4) + `Button ghost` "Já confirmei" (recarrega perfil) |
| Com sessão confirmada | "Você está entrando como **{nome}** ({email})." + `Button primary fullWidth` "Aceitar convite" (`loading` "Entrando no time…") + link `text-link` "Não é você? Sair" |

- **Atenção ao front**: `UserPage` (cadastro) hoje não trata `returnUrl`/`email`; precisa repassar
  `returnUrl` ao login/confirmação. Após confirmar o e-mail vindo de convite, o link de confirmação
  deve devolver a `/invite/{token}` (ou o convite é aceito pelo servidor; ver spec, edge case).
  Implementado: o token fica em `localStorage` `viralt:pendingInvite` (30 dias) e o login/confirmação
  voltam ao convite; em outro aparelho, o painel mostra o aviso de convites pendentes
  (`GET api/TeamInvite/pending` + `POST api/TeamInvite/accept-pending/{inviteId}`).
- Sucesso do aceite: `toast.success("Você agora faz parte do time de {dono}.")` e navegar para
  `/brands`.
- Erros do aceite: `Alert danger` dentro do cartão (foco no alerta, `role="alert"`), botão some
  quando o erro é definitivo:

| `code` | Título | Texto | Ação |
|---|---|---|---|
| `INVITE_EMAIL_MISMATCH` | Este convite é para outro e-mail | Ele foi enviado para {emailHint}. Entre com essa conta ou peça um convite para {seu e-mail}. | "Sair e entrar com outra conta" |
| `ALREADY_MEMBER` | Você já faz parte deste time | — | "Ir para as marcas" |
| `CANNOT_JOIN_OWN_TEAM` | Este é o seu próprio time | Você já é dono dele. | "Ir para o time" (`/team`) |
| `TEAM_FULL` | O time está cheio | Peça a {dono} para liberar uma vaga. | — |
| `INVITE_INVALID` | Convite inválido ou expirado | Confira o link ou peça um novo convite. | — |
| `EMAIL_NOT_CONFIRMED` | (vira o estado "não confirmado" da tabela acima) | | |

---

## 4. Página `/account/confirm-email` (bloqueio de conta não confirmada)

**Atenção de rota**: `/account/confirm-email` já existe (`ConfirmAccountEmailPage`, aterrissagem do
link com `?token=`). Manter **a mesma rota com dois modos**: com `token` → fluxo atual de
confirmação; sem `token` e sessão não confirmada → **tela de bloqueio** abaixo. Sem sessão e sem
token → login.

`RequireAuth` redireciona para cá (com `returnUrl`) toda rota do painel quando
`profile.emailConfirmed === false`, exceto `/account/edit-account` (corrigir e-mail). Qualquer 403
`EMAIL_NOT_CONFIRMED` vindo da API faz o mesmo.

Layout: igual à página pública de convite (cartão único central, `max-w-md`). O cabeçalho do painel
mostra só logo + menu da conta (sem `PANEL_NAV`), para não oferecer destinos bloqueados.

```
            (ícone faEnvelopeOpenText, size-12, text-secondary)
        Confirme seu e-mail para continuar
 Enviamos um link para ana@exemplo.com. Abra o e-mail e toque em
 "Confirmar e-mail". Confira também o spam.

 [ Reenviar e-mail ]                (primary, fullWidth)
 [ Já confirmei ]                   (outline, fullWidth)
 Corrigir e-mail  ·  Sair           (links)
```

- `h1` **Confirme seu e-mail para continuar**; e-mail em `font-semibold break-all`.
- **Reenviar e-mail** (`resend-confirmation`): sucesso → `Alert success` inline "Enviamos um novo
  link para {email}." + o botão fica `disabled` com contagem "Reenviar em 0:59" (`aria-live="polite"`
  só no início/fim, não a cada segundo). 429 → "Você pediu vários e-mails seguidos. Tente de novo em
  alguns minutos." Reaproveitar a lógica do `EmailConfirmationBanner`.
- **Já confirmei**: `loadProfile()`; confirmado → navega para `returnUrl` (ou `/admin/dashboard`) com
  toast "E-mail confirmado."; ainda não → `Alert info` "Ainda não recebemos a confirmação. Abra o
  link do e-mail e tente de novo." Também recarregar o perfil ao voltar o foco à aba
  (`visibilitychange`), sem polling.
- **Corrigir e-mail** → `/account/edit-account` (texto de apoio lá: "Ao trocar o e-mail, enviamos um
  novo link de confirmação").
- **Sair** → logout → `/account/login`.
- Texto `text-xs text-muted-foreground` no rodapé: "Suas campanhas publicadas continuam no ar para os
  participantes." (FR-016).

---

## 5. Menu lateral: item "Time"

`Components/Header.tsx`, `PANEL_NAV`, grupo `account` (antes de "Tokens de acesso"):

| Ordem | Item | Rota | Ícone | `match` |
|---|---|---|---|---|
| **1** | **Time** (`layout.nav.team`) | **`/team`** | **`faUserGroup`** | **`startsWith('/team')`** |
| 2 | Tokens de acesso | `/account/access-tokens` | `faKey` | atual |

Sem classe nova (item ativo §18.1). Rota `/team` dentro de `RequireAuth`.

---

## 6. Permissões no painel

### 6.1 Selo "Time de {dono}" (`TeamOwnerBadge`)

- Aparece **só** quando `owner.userId !== user.userId` (itens próprios não levam selo).
- `Badge variant="info" icon={faUserGroup}` "Time de {primeiro nome}"; `title` e nome acessível com
  o nome completo ("Marca do time de Carla Mendes"). `max-w-[12rem] truncate`.
- Com `access.canWrite`: segundo selo opcional `Badge variant="success"` "Pode editar"; sem:
  `Badge variant="neutral"` `faEye` "Só leitura". Assim o acesso é lido em um olhar (SC-005).
- **Lista de marcas** (`BrandCard`): selos abaixo do nome. Menu "Mais ações": sem "Excluir marca"
  (só dono) e sem "Nova campanha com esta marca" se `!canWrite`; botão "Editar" vira "Ver"
  (`faEye`) se `!canWrite`. O indicador "X de 10 marcas" e o botão "Nova marca" seguem só as marcas
  próprias (`count`/`max`). Ordem: próprias primeiro, depois agrupadas por dono (`h2` "Time de
  {dono}" separando grupos quando houver mais de um dono).
- **Lista de campanhas**: selo na célula do nome (abaixo, `text-xs`), nas linhas de outros donos.

### 6.2 Filtro "Time" em `/campaigns`

- Na barra de filtros de `campaign-detail.md` §7, novo `Select` **"Time"** antes de "Marca"
  (grid `sm:grid-cols-[1fr_12rem_14rem_14rem_auto]`; em `md` quebra em 2 linhas sem problema).
- Opções: "Todos os times" (`""`), "Meu time" (`me`), "Time de {dono}" por membership (ordem
  alfabética). Visível só com ≥ 1 membership; oculto caso contrário (grid volta ao atual).
- URL `?team=` (`me` | `{ownerUserId}`); GraphQL `where: { userId: { eq } }`. Escolher um time
  restringe as opções do filtro "Marca" às marcas desse time (marca selecionada de outro time é
  zerada). Entra no "Limpar filtros".
- Vazio filtrado: "Nenhuma campanha neste time."

### 6.3 Aviso de leitura e ocultação de ações (`access.canWrite = false`)

`ReadOnlyNotice`: `Alert variant="info"` compacto (sem botão de fechar), logo abaixo do
`PageHeader`, `icon` `faEye`: **"Você tem acesso de leitura nesta marca"** — "Peça a {dono} permissão
de edição para alterar esta campanha." Usar em: detalhe da campanha, participantes, ganhadores,
formulário da marca de outro dono.

Ocultar (não desabilitar) com `!canWrite`:

| Tela | Some |
|---|---|
| Detalhe `/campaigns/:id` | Editar, Publicar/Despublicar, Duplicar, Excluir, "Adicionar tarefas", link Moderação, Sortear |
| Lista de campanhas | itens do menu de linha: Editar, Duplicar, Excluir, Publicar (fica "Ver") |
| Formulário da marca | campos `readOnly` em modo visualização (ou página de leitura), sem "Salvar"; "Excluir marca" some sempre que não for dono, mesmo com `canWrite` |
| Ganhadores | Sortear, Notificar, Notificar todos |
| Rotas diretas (`/edit`, `/submissions`) | redirecionar para `/campaigns/:id` com `toast.info("Você tem acesso de leitura nesta marca.")` |

Ficam: prévia, desempenho, tarefas e prêmios em leitura, código de incorporação, link público.
Resposta 403 `ACCESS_WRITE_REQUIRED` (permissão retirada no meio da edição): `toast.error("Você não
tem mais permissão para editar esta marca.")` + recarregar o `access`; `ACCESS_OWNER_REQUIRED`:
"Só o dono do time pode fazer isso."

### 6.4 Participantes sem dados pessoais (`!canViewPersonalData`)

- Tabela sem as colunas E-mail e Telefone (removidas, não mascaradas), sem "Exportar" (CSV/JSON),
  sem "Respostas", "Newsletter", envios/arquivos, desqualificar e excluir. Ficam: nome, pontos,
  situação, data de cadastro, posição.
- Aviso `ReadOnlyNotice` com texto específico: **"Dados pessoais ocultos"** — "Com acesso de leitura
  você vê nome, pontos e situação. E-mail, telefone, respostas e exportações exigem permissão de
  edição nesta marca."

### 6.5 Construtor: seletor de marca agrupado por dono

- `Select` nativo com `<optgroup>`: "Suas marcas" primeiro; depois um `<optgroup label="Time de
  {dono}">` por dono, só com marcas `canWrite`. Marcas só de leitura não aparecem.
- Abaixo do select, com marca de outro dono selecionada: `FieldHint` "A campanha será do time de
  {dono} e conta no limite dele."
- Sem marcas próprias e sem gravação em nenhuma: estado atual de "crie uma marca" + texto "Ou peça a
  um dono de time permissão de edição numa marca."
- Upload de imagem envia `brandId` da marca escolhida (sem mudança visual).

---

## 7. Acessibilidade (WCAG 2.2 AA)

- Contraste: só tokens já validados em `tokens.md` §5 (Badges `*-subtle` + texto do estado ≥ 4,5:1;
  bordas de `Checkbox` em `input` ≥ 3:1).
- Matriz: `fieldset`/`legend` por membro, rótulo completo em cada checkbox, tri-estado com
  `aria-checked="mixed"`; botão "Permissões" com `aria-expanded`/`aria-controls`.
- Situação, acesso e dono sempre em texto (nunca só cor/ícone). Ícones decorativos `aria-hidden`.
- Alvos ≥ 44 × 44 px (botões `size="icon"` e `Checkbox variant="card"`).
- Modais: foco inicial no primeiro campo, retorno ao gatilho (`useReturnFocus`); passo do link com
  `preventClose`. Uma região viva por contexto para "copiado".
- Erros de API em `role="alert"` com foco; erros de campo via `aria-describedby`.
- Após remover/revogar/sair, foco movido de forma explícita (§2.5–§2.7).
- Sem animação nova; os modais/accordions já respeitam `motion-safe:`.

---

## 8. Chaves de i18n sugeridas (pt)

```
layout.nav.team                          Time
team.title                               Seu time
team.subtitle                            Membros veem todas as suas marcas. Você escolhe em quais marcas cada um pode editar.
team.usage                               <b>{{count}}</b>/{{max}} membros
team.limit.title                         Seu time chegou ao limite de {{max}} membros.
team.limit.text                          Remova um membro ou revogue convites para convidar outra pessoa.
team.loadFailed                          Não foi possível carregar seu time.
team.retry                               Tentar de novo
team.inviteEmail.open                    Convidar por e-mail
team.inviteEmail.title                   Convidar por e-mail
team.inviteEmail.description             A pessoa recebe um link válido por 7 dias. Só esse e-mail pode aceitar.
team.inviteEmail.email                   E-mail
team.inviteEmail.submit                  Enviar convite
team.inviteEmail.sending                 Enviando…
team.inviteEmail.sent                    Convite enviado para {{email}}.
team.inviteEmail.resent                  Convite reenviado para {{email}}. O anterior foi cancelado.
team.inviteLink.open                     Gerar link de convite
team.inviteLink.title                    Gerar link de convite
team.inviteLink.description              Qualquer pessoa com o link e conta confirmada pode entrar no seu time enquanto ele valer.
team.inviteLink.expires                  Validade
team.inviteLink.days                     {{count}} dias
team.inviteLink.days_one                 1 dia
team.inviteLink.expiresAt                Expira em {{date}}
team.inviteLink.limitUses                Limitar o número de usos
team.inviteLink.maxUses                  Número máximo de usos
team.inviteLink.maxUsesHint              Entre 1 e 100
team.inviteLink.unlimited                Sem limite de usos (até encher o time)
team.inviteLink.submit                   Gerar link
team.inviteLink.generating               Gerando…
team.inviteLink.resultTitle              Copie o link de convite
team.inviteLink.resultDescription        Vale até {{date}}.
team.inviteLink.resultDescriptionUses    Vale até {{date}}, para até {{count}} pessoas.
team.inviteLink.onceTitle                Este link só será mostrado agora
team.inviteLink.onceText                 Copie e envie para quem você quer no time. Se perder, revogue este convite e gere outro.
team.inviteLink.field                    Link de convite
team.inviteLink.copy                     Copiar
team.inviteLink.copyLabel                Copiar link de convite
team.inviteLink.copied                   Copiado
team.inviteLink.copiedLive               Link copiado.
team.inviteLink.done                     Concluir
team.members.title                       Membros
team.members.description                 Todos veem todas as suas marcas e campanhas. Marque onde cada pessoa pode editar.
team.members.colMember                   Membro
team.members.colSince                    Desde
team.members.colWrite                    Pode editar
team.members.colActions                  Ações
team.members.writeNone                   Nenhuma marca
team.members.writeSome                   {{count}} de {{total}} marcas
team.members.writeAll                    Todas as marcas
team.members.permissions                 Permissões
team.members.permissionsLabel            Editar permissões de {{name}}
team.members.matrixLegend                Marcas em que {{name}} pode editar
team.members.canEdit                     Pode editar
team.members.canEditLabel                {{brand}}: pode editar
team.members.selectAll                   Selecionar todas
team.members.readHint                    Sem marcar, a pessoa só vê a marca.
team.members.save                        Salvar permissões
team.members.saving                      Salvando…
team.members.saved                       Permissões de {{name}} salvas.
team.members.noChanges                   Nenhuma alteração
team.members.discardTitle                Descartar as alterações de permissões de {{name}}?
team.members.discard                     Descartar
team.members.keepEditing                 Continuar editando
team.members.noBrands                    Você ainda não tem marcas. Membros passam a ver e editar marcas assim que você criar uma.
team.members.createBrand                 Criar marca
team.members.remove                      Remover
team.members.removeLabel                 Remover {{name}} do time
team.members.removeTitle                 Remover {{name}} do time?
team.members.removeText                  {{name}} perde na hora o acesso a todas as suas marcas e campanhas. As campanhas que essa pessoa criou continuam suas.
team.members.removeConfirm               Remover do time
team.members.removed                     {{name}} saiu do time.
team.members.emptyTitle                  Seu time ainda está vazio
team.members.emptyText                   Convide pessoas para verem suas marcas e, se você quiser, editarem campanhas.
team.invites.title                       Convites
team.invites.description                 Convites por e-mail valem 7 dias e só para o e-mail convidado.
team.invites.colInvite                   Convite
team.invites.colStatus                   Situação
team.invites.colExpires                  Expira em
team.invites.colUses                     Usos
team.invites.linkKind                    Link de convite
team.invites.status.pending              Pendente
team.invites.status.accepted             Aceito
team.invites.status.expired              Expirado
team.invites.status.revoked              Revogado
team.invites.expiredOn                   Expirou em {{date}}
team.invites.uses                        {{used}}/{{max}}
team.invites.usesUnlimited               {{used}} (sem limite)
team.invites.notApplicable               Não se aplica
team.invites.revoke                      Revogar
team.invites.revokeEmailLabel            Revogar convite para {{email}}
team.invites.revokeLinkLabel             Revogar link {{prefix}}
team.invites.revokeTitle                 Revogar este convite?
team.invites.revokeText                  O link deixa de funcionar na hora. Quem já entrou continua no time.
team.invites.revokeConfirm               Revogar convite
team.invites.revoked                     Convite revogado.
team.invites.empty                       Nenhum convite enviado.
team.memberships.title                   Times de que você participa
team.memberships.teamOf                  Time de {{name}}
team.memberships.since                   Desde {{date}}
team.memberships.writeCount              Pode editar em {{count}} marcas
team.memberships.writeCount_one          Pode editar em 1 marca
team.memberships.readOnly                Só leitura
team.memberships.viewBrands              Ver marcas
team.memberships.leave                   Sair do time
team.memberships.leaveLabel              Sair do time de {{name}}
team.memberships.leaveTitle              Sair do time de {{name}}?
team.memberships.leaveText               Você perde na hora o acesso às marcas e campanhas deste time. Para voltar, precisa de um novo convite.
team.memberships.left                    Você saiu do time de {{name}}.
team.errors.INVALID_EMAIL                Informe um e-mail válido.
team.errors.CANNOT_INVITE_SELF           Este é o seu e-mail. Convide outra pessoa.
team.errors.ALREADY_MEMBER               Esta pessoa já faz parte do seu time.
team.errors.TEAM_FULL                    Seu time está cheio. Remova um membro para convidar outra pessoa.
team.errors.TEAM_INVITE_LIMIT            Você enviou muitos convites agora. Tente de novo em alguns minutos.
team.errors.INVITE_NOT_FOUND             Este convite não foi encontrado. A lista foi atualizada.
team.errors.MEMBER_NOT_FOUND             Esta pessoa não faz mais parte do time. A lista foi atualizada.
team.errors.BRAND_NOT_FOUND              Uma das marcas não existe mais. A lista foi atualizada.
invite.pageTitle                         Convite para o time
invite.title                             {{owner}} convidou você para o time
invite.subtitle                          Você poderá ver as marcas e campanhas do time. O dono decide onde você pode editar.
invite.forEmail                          Convite para {{email}}
invite.login                             Entrar para aceitar
invite.register                          Criar conta
invite.returnHint                        Depois de entrar, você volta para esta página.
invite.signedInAs                        Você está entrando como <b>{{name}}</b> ({{email}}).
invite.accept                            Aceitar convite
invite.accepting                         Entrando no time…
invite.notYou                            Não é você? Sair
invite.accepted                          Você agora faz parte do time de {{owner}}.
invite.unconfirmed.title                 Confirme seu e-mail para aceitar
invite.unconfirmed.text                  Enviamos um link para {{email}}. Depois de confirmar, volte aqui.
invite.state.expired.title               Convite expirado
invite.state.revoked.title               Convite cancelado
invite.state.askNew                      Peça a {{owner}} um novo convite.
invite.state.accepted.title              Este convite já foi usado
invite.state.invalid.title               Convite inválido ou expirado
invite.state.invalid.text                Confira o link ou peça um novo convite.
invite.goHome                            Ir para o Viralt
invite.goBrands                          Ir para as marcas
invite.goTeam                            Ir para o time
invite.errors.INVITE_EMAIL_MISMATCH.title  Este convite é para outro e-mail
invite.errors.INVITE_EMAIL_MISMATCH.text   Ele foi enviado para {{emailHint}}. Entre com essa conta ou peça um convite para {{email}}.
invite.errors.INVITE_EMAIL_MISMATCH.action Sair e entrar com outra conta
invite.errors.ALREADY_MEMBER.title       Você já faz parte deste time
invite.errors.CANNOT_JOIN_OWN_TEAM.title Este é o seu próprio time
invite.errors.CANNOT_JOIN_OWN_TEAM.text  Você já é dono dele.
invite.errors.TEAM_FULL.title            O time está cheio
invite.errors.TEAM_FULL.text             Peça a {{owner}} para liberar uma vaga.
confirmGate.title                        Confirme seu e-mail para continuar
confirmGate.text                         Enviamos um link para <b>{{email}}</b>. Abra o e-mail e toque em "Confirmar e-mail". Confira também o spam.
confirmGate.resend                       Reenviar e-mail
confirmGate.resendIn                     Reenviar em {{time}}
confirmGate.resent                       Enviamos um novo link para {{email}}.
confirmGate.tooMany                      Você pediu vários e-mails seguidos. Tente de novo em alguns minutos.
confirmGate.alreadyConfirmed             Já confirmei
confirmGate.notYet                       Ainda não recebemos a confirmação. Abra o link do e-mail e tente de novo.
confirmGate.confirmed                    E-mail confirmado.
confirmGate.fixEmail                     Corrigir e-mail
confirmGate.logout                       Sair
confirmGate.campaignsLive                Suas campanhas publicadas continuam no ar para os participantes.
access.teamOf                            Time de {{name}}
access.teamOfLabel                       Marca do time de {{name}}
access.canWrite                          Pode editar
access.readOnly                          Só leitura
access.readOnlyTitle                     Você tem acesso de leitura nesta marca
access.readOnlyText                      Peça a {{owner}} permissão de edição para alterar esta campanha.
access.personalHiddenTitle               Dados pessoais ocultos
access.personalHiddenText                Com acesso de leitura você vê nome, pontos e situação. E-mail, telefone, respostas e exportações exigem permissão de edição nesta marca.
access.errors.ACCESS_WRITE_REQUIRED      Você não tem mais permissão para editar esta marca.
access.errors.ACCESS_OWNER_REQUIRED      Só o dono do time pode fazer isso.
brands.view                              Ver
brands.ownGroup                          Suas marcas
campaignSearch.teamLabel                 Time
campaignSearch.teamAll                   Todos os times
campaignSearch.teamMine                  Meu time
campaignSearch.emptyTeam                 Nenhuma campanha neste time.
campaignBuilder.basic.ownBrands          Suas marcas
campaignBuilder.basic.teamBrandHint      A campanha será do time de {{owner}} e conta no limite dele.
campaignBuilder.basic.askPermission      Ou peça a um dono de time permissão de edição numa marca.
```

Plurais com sufixos i18next (`_one`/`_other`); datas/números via `Intl`. `<b>` via `Trans`. en/es:
traduzir as mesmas chaves.
