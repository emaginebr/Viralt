# Tela "Tokens de acesso" (feature 013, T001)

Especificação de design da página do painel `/account/access-tokens` (servidor MCP + tokens de acesso
pessoais). Entrega do `ux-designer` para `specs/013-mcp-server` (US1, US2, FR-001..FR-013), seguindo
`specs/013-mcp-server/contracts/frontend-ui.md` e `contracts/api-access-tokens.md`.

- Mockup: [`mockups/access-tokens.html`](./mockups/access-tokens.html) (quadros A–H, interativo).
- **Sem token novo**: usa só o `theme.css` atual (tema claro do painel; chrome escuro via
  `data-tone="dark"` já existente no `Header`). Nenhuma cor fora dos tokens, nenhuma paleta padrão do
  Tailwind.
- Só componentes de `frontend/src/Components/ui/`: `PageContainer`/`PageHeader`, `Card*`, `Button`,
  `Badge`, `Table`, `Modal`, `useConfirm` (`ConfirmProvider`), `Alert`, `Input`, `RadioGroup`/`Radio`,
  `Tabs`, `Skeleton`, `Spinner`. Toasts por `sonner` (`toast.success`/`toast.error`). Ícones
  FontAwesome (free-solid).
- **Status: aguardando revisão** (T001 precisa terminar antes de T023/T027).

## 1. Direção visual

**"Painel Viralt claro: utilitário com sotaque de terminal".** A tela é uma página de conta, então
segue o padrão do painel (fundo `background` lavanda, cartões `surface`, títulos Fredoka, texto
Figtree). O único sotaque próprio é o **mono** (JetBrains Mono, `font-mono`) para tudo o que é
"máquina": prefixos, o valor do token, o endereço do servidor e os blocos de configuração. Os blocos
de código ficam em `bg-surface-2` com borda `border` (não uma ilha escura), para manter o contraste
validado do tema claro e o anel de foco `ring` padrão.

Prioridades (`ui-ux-pro-max`): acessibilidade (situação com texto, `aria-live` nos Copiar, foco
gerido no modal) → toque (todos os alvos ≥ 44 × 44 px: `Button sm` já tem `min-h-11`) → clareza de
segurança (o aviso "não será mostrado de novo" é o elemento mais forte do passo 2) → layout.

## 2. Rota, navegação e estrutura

- Rota `/account/access-tokens` dentro de `RequireAuth`.
- Menu da conta do `Header` (`userMenuItems`): novo item **"Tokens de acesso"** com ícone `faKey`,
  logo depois de "Trocar senha" (antes do separador). Mesmo item no drawer do celular e no `Footer`
  (lista de links da conta).
- Título do documento: `Tokens de acesso | {VITE_WEBSITE_NAME}`.
- Container: `PageContainer variant="wide"` + `py-6 lg:py-8` (o `wide` não tem padding vertical).
  Conteúdo em uma coluna, `flex flex-col gap-8`.

```
┌ PageHeader ───────────────────────────────────────────────────────────────┐
│ Conta (breadcrumb)                                                         │
│ Tokens de acesso                                [2 de 10 ativos] [+ Criar]│
│ Conecte assistentes de IA à sua conta do Viralt pelo MCP.                  │
└────────────────────────────────────────────────────────────────────────────┘
┌ Card "Seus tokens" ────────────────────────────────────────────────────────┐
│ (Alert de limite, se 10 ativos)                                            │
│ Tabela ≥ md  |  cartões < md                                               │
└────────────────────────────────────────────────────────────────────────────┘
┌ Card "Como usar" (sempre visível) ─────────────────────────────────────────┐
│ O que é o MCP · o que dá para fazer                                        │
│ Endereço do servidor [ https://…/mcp ][Copiar]                             │
│ Tabs: Claude Code | Claude Desktop | Cursor e VS Code | Outro cliente      │
│ Exemplos de pedidos            │ Cuidados de segurança                     │
└────────────────────────────────────────────────────────────────────────────┘
```

Celular (< 768 px): mesma ordem; contador e botão "Criar token" descem para baixo do título
(`PageHeader actions` quebra linha, botão `fullWidth` abaixo de `sm`); a lista vira cartões; exemplos
e segurança ficam empilhados.

## 3. Cabeçalho

`PageHeader`:

| Parte | Conteúdo |
|---|---|
| `breadcrumb` | "Conta" (texto `text-muted-foreground`, sem link: a conta não tem página índice) |
| `title` | **Tokens de acesso** (`h1`, `tabIndex={-1}` para receber foco ao chegar pela rota, como `PasswordPage`) |
| `description` | "Conecte assistentes de IA à sua conta do Viralt pelo MCP. Cada token tem nome e data de expiração." |
| `actions` | (1) contador; (2) Button `primary` `leftIcon={faPlus}` **Criar token** |

**Contador** "{n} de 10 ativos" (`n` = `activeCount`, `10` = `maxActive` de `list`/`settings`; conta
"Ativo" + "Expira em breve"):

- `Badge variant="neutral"` com ícone `faKey`, `tabular-nums`, `id="tokens-counter"`.
- Com `n === maxActive`: `Badge variant="warning"` com ícone `faCircleExclamation` e o mesmo texto.
- Durante o carregamento: `Skeleton` de 7rem × 28px no lugar do selo.

**Botão Criar token** com `n === maxActive`: `disabled` + `aria-describedby="tokens-limit"`
(apontando para o texto do Alert de limite, §5.2). Nunca só desabilitado sem explicação visível.

## 4. Lista de tokens

Card `as="section"` `aria-labelledby="tokens-list-title"`; `CardHeader` com `CardTitle` (`h2`)
**Seus tokens** e `CardDescription` "Só o início de cada token fica guardado. O valor completo aparece
uma única vez, ao criar."

Ordem: a da API (mais recentes primeiro). Sem paginação (no máximo dezenas; revogados e expirados
continuam na lista).

### 4.1 Tabela (≥ md, 768 px)

`Table` com `caption="Seus tokens de acesso"` (`showCaption={false}`, o caption fica para leitores de
tela) e `rowKey = patId`. Envolvida em `hidden md:block`.

| Coluna (`key`) | Cabeçalho | Conteúdo |
|---|---|---|
| `name` (`rowHeader`) | Nome | Nome do token, `font-semibold`, `break-words` (até 60 caracteres; quebra, nunca corta) |
| `prefix` | Prefixo | `<code class="font-mono text-sm">vrt_pat_Ab3x…</code>`; a reticência é visual: `aria-label="Começa com vrt_pat_Ab3x"` |
| `status` | Situação | Selo (§4.3); para Revogado/Expirado, linha secundária `text-xs text-muted-foreground` "em 20 de nov. de 2026" |
| `createdAt` | Criado em | Data curta |
| `expiresAt` | Expira em | Data curta; com "Expira em breve" acrescenta `text-xs text-warning` "em 5 dias" / "hoje" / "amanhã" |
| `lastUsedAt` | Último uso | Data + hora curtas; `null` → **Nunca usado** em `text-muted-foreground` (texto, não traço) |
| `actions` (`actions`) | `<span class="sr-only">Ações</span>` | Ativo/Expira em breve: Button `outline` `size="sm"` com `leftIcon={faBan}` **Revogar**, `aria-label="Revogar o token {name}"`, texto e borda `danger` (`className="border-danger text-danger hover:bg-danger-subtle"`). Expirado/Revogado: nada visível + `<span class="sr-only">Nenhuma ação</span>` |

Linhas de tokens Expirado/Revogado: texto do nome em `text-muted-foreground` (o selo continua com
contraste normal). Nada de opacidade na linha inteira (cairia abaixo de 4,5:1).

Formatos (sempre `Intl` no idioma ativo, `<time dateTime="…">`):

- Data curta: `dateStyle: 'medium'` → pt "9 de mar. de 2027", en "Mar 9, 2027", es "9 mar 2027".
- Data + hora: `dateStyle: 'medium', timeStyle: 'short'`.
- Datas da API sem fuso (`timestamp without time zone` em UTC) são tratadas como UTC antes de
  formatar.
- "em N dias": `Intl.RelativeTimeFormat(lang, { numeric: 'auto' })` sobre dias de calendário
  (dá "hoje"/"amanhã" sozinho).

### 4.2 Cartões (< md)

Lista `<ul class="md:hidden flex flex-col gap-3" aria-label="Seus tokens de acesso">`; cada `<li>` é um
`Card variant` padrão com `p-4`:

```
┌───────────────────────────────────────────┐
│ Claude no notebook               [● Ativo]│  h3 (nome) + selo, quebra se precisar
│ vrt_pat_Ab3x…                             │  font-mono text-sm
│ Criado em    9 de dez. de 2026            │  <dl> grid 2 colunas, text-sm
│ Expira em    9 de mar. de 2027            │  dt muted, dd foreground
│ Último uso   Nunca usado                  │
│ [ ⊘ Revogar ]                             │  Button outline danger, fullWidth
└───────────────────────────────────────────┘
```

- `<dl>` com `grid grid-cols-[auto_1fr] gap-x-4 gap-y-1`; os rótulos são os mesmos cabeçalhos da
  tabela.
- O nome é `h3` (`font-sans text-base font-semibold`) para navegação por títulos.
- Revogar só em Ativo/Expira em breve, `fullWidth`.

As duas versões (tabela e cartões) existem no DOM e a não usada fica com `display: none`
(`hidden md:block` / `md:hidden`), então leitores de tela só veem uma.

### 4.3 Selos de situação

`Badge` com ícone + texto (nunca só cor):

| `status` da API | Texto | `Badge variant` | Ícone |
|---|---|---|---|
| `active` | Ativo | `success` | `faCircleCheck` |
| `expiring` | Expira em breve | `warning` | `faClock` |
| `expired` | Expirado | `neutral` | `faCalendarXmark` |
| `revoked` | Revogado | `danger` | `faBan` |

Contraste (tokens.md §5): `success` `#13703a`/`#e3f3e8`, `warning` `#8f5200`/`#fff0d1`, `danger`
`#b42318`/`#fde7e4`, `neutral` `#1a1030`/`#efe9f7`: todos ≥ 4,5:1.

### 4.4 Carregando e falha

- Carregando: `Table loading loadingRows={3}` (≥ md) e 2 `SkeletonCard` (< md). Botão Criar token
  desabilitado até a lista chegar (o contador ainda é desconhecido).
- Falha ao carregar: `Alert variant="danger"` dentro do card, "Não foi possível carregar seus
  tokens." com `action` Button `outline sm` **Tentar de novo**. A seção "Como usar" continua visível
  (usa `getSettings`; se essa chamada também falhar, o endereço mostra a origem padrão do §7.2).

## 5. Estados da página

### 5.1 Vazio (nenhum token, nem revogado)

No lugar da tabela/cartões, centralizado, `py-10`:

- Tile `size-14 rounded-full bg-primary-subtle text-primary` com `faKey` (decorativo).
- `h3` **Você ainda não tem tokens**.
- Texto "Crie um token para conectar seu assistente de IA (Claude, Cursor, VS Code…) à sua conta.
  Veja como usar logo abaixo."
- Button `primary` **Criar primeiro token** (abre o mesmo modal).

O contador mostra "0 de 10 ativos".

### 5.2 Limite atingido (10 ativos)

- Contador em `Badge warning`.
- Botão Criar token `disabled` + `aria-describedby="tokens-limit"`.
- No topo do card "Seus tokens": `Alert variant="warning"` `id="tokens-limit"`, título **Limite de
  tokens ativos atingido**, texto "Você tem 10 tokens ativos, o máximo permitido. Revogue um token que
  não usa mais para criar outro." (sem `dismissible`).
- O Alert some sozinho assim que um token é revogado (contador atualizado).

### 5.3 Só revogados/expirados

Lista normal (não é o estado vazio); contador "0 de 10 ativos"; botão habilitado.

## 6. Modal "Criar token"

`Modal size="lg"` (o mesmo tamanho nos dois passos, para não "pular"), `title`/`description` trocam
por passo. Aberto pelo botão do cabeçalho ou do estado vazio. Ao fechar, o foco volta ao botão que
abriu (`useReturnFocus`; se o botão ficou desabilitado por ter chegado a 10, o foco vai para o `h1`).

### 6.1 Passo 1: dados

- `title` **Criar token de acesso**; `description` "Dê um nome que lembre onde ele será usado e escolha
  quando ele deve expirar."
- `<form noValidate>` com:
  1. `Input` **Nome do token** (`required`, `maxLength={60}`, `autoComplete="off"`), placeholder
     "Ex.: Claude no notebook", `hint` "Até 60 caracteres. {n}/60" (contador `tabular-nums`; o
     `maxLength` impede passar de 60 ao digitar, então `NAME_TOO_LONG` só vem por colagem de texto
     com espaços nas pontas aparados ou pela API). Foco inicial do modal (`initialFocus`).
  2. `RadioGroup legend="Expiração"` com 5 `Radio` em linha que quebra (`flex flex-wrap gap-2`;
     estilo "pílula": `Radio` padrão com `wrapperClassName` de borda arredondada, igual ao filtro de
     envios do §32 de `components.md`):
     **7 dias** · **30 dias** · **90 dias** (marcado por padrão) · **1 ano** · **Data personalizada**.
  3. Só com "Data personalizada": `Input type="date"` **Data de expiração**, `min` = amanhã,
     `max` = hoje + 365 dias, valor inicial = hoje + 90; `hint` "Entre amanhã e {data máx.}."
     Ao aparecer, recebe o foco? **Não**: o foco fica no radio (o usuário chega ao campo com Tab).
  4. Linha de resumo `text-sm text-muted-foreground` com `faCalendar`, `aria-live="polite"`:
     "O token vai expirar em **9 de mar. de 2027**, às 23:59." (atualiza a cada mudança).
- `footer`: Button `outline` **Cancelar** (`ModalClose`) + Button `primary` **Criar token**
  (`type="submit"`, `form` do formulário, `loading` com `loadingText` "Criando…").

**Valor enviado** (`expiresAt`): fim do dia escolhido no fuso do navegador (23:59:59 local) convertido
para ISO UTC. Atalhos contam dias de calendário a partir de hoje (7 dias = hoje + 7; 1 ano = hoje +
365).

**Validação no cliente** (no envio; mesmas mensagens dos códigos da API):

| Situação | Onde aparece | Foco |
|---|---|---|
| Nome vazio (após `trim`) | erro do campo Nome | campo Nome |
| Nome > 60 | erro do campo Nome | campo Nome |
| Data personalizada vazia, ≤ hoje ou > hoje + 365 | erro do campo Data (ou do `RadioGroup` se não for personalizada) | campo Data |

**Erros da API** (`code` no corpo do 400):

| `code` | Onde | Texto pt |
|---|---|---|
| `NAME_REQUIRED` | erro do campo Nome | Informe um nome para o token. |
| `NAME_TOO_LONG` | erro do campo Nome | O nome pode ter no máximo 60 caracteres. |
| `EXPIRES_AT_INVALID` | erro do campo Data / `RadioGroup` | Escolha uma data de expiração entre amanhã e daqui a 1 ano. |
| `TOO_MANY_TOKENS` | `Alert danger` no topo do formulário; botão Criar desabilitado; a lista é recarregada por trás | Você já tem 10 tokens ativos. Revogue um token para criar outro. |
| `INTERACTIVE_SESSION_REQUIRED` (403) | `Alert danger` | Esta ação só pode ser feita pelo painel, com login normal. |
| outro / rede | `Alert danger` com `dismissible` | Não foi possível criar o token. Tente de novo. |

Erros de campo usam o `error` do `Input`/`RadioGroup` (`aria-invalid` + `aria-describedby` já vêm do
`Field`). Alertas do modal usam `announce` (região viva) e recebem foco (`tabIndex={-1}`).

### 6.2 Passo 2: "Copie seu token"

Ao receber 200, o mesmo modal troca o conteúdo (sem fechar/reabrir), `preventClose` passa a `true`
(Esc e clique fora não fecham: só o botão X e "Concluir", ambos deliberados).

- `title` **Copie seu token**; `description` "Token “{name}” criado. Expira em {data}."
- `Alert variant="warning"` (ícone do próprio Alert), título **Este valor não será mostrado de
  novo**, texto "Copie agora e guarde num lugar seguro, como um gerenciador de senhas. Se perder,
  revogue este token e crie outro."
- `Input readOnly` **Seu token** com `className="font-mono text-sm"`, `value={value}`,
  `spellCheck={false}`, seleciona tudo no foco; `rightSlot` = Button `primary` `size="sm"` `faCopy`
  **Copiar** (§8). O campo recebe o foco ao entrar no passo (`initialFocus` + `select()`), e o leitor
  de tela lê título + rótulo.
- Subtítulo `h3` **Como usar este token** + a mesma `Tabs` da seção da página (§7.3) **com o valor
  real no lugar do marcador** e um `Alert`-like `text-xs text-muted-foreground`: "Estes blocos já
  trazem o seu token. Depois de fechar, eles voltam a mostrar SEU_TOKEN_AQUI."
- `footer`: Button `primary` **Concluir** (fecha).

**Ao fechar** (X ou Concluir): o `value` é apagado do estado (também do Context/memória do serviço),
a lista é recarregada e o novo token aparece no topo como **Ativo**. `toast.success` "Token criado."
**não** é usado aqui (o passo 2 já é o retorno); ao fechar não há toast.

## 7. Seção "Como usar"

Card `as="section"` `aria-labelledby="howto-title"`, sempre visível abaixo da lista. `CardTitle`
(`h2`) **Como usar** com ícone `faBookOpen` decorativo. Subseções com `h3`
(`font-display text-lg font-semibold`).

### 7.1 O que é o MCP

Texto (2 frases + 1):

> O MCP (Model Context Protocol) é um padrão aberto que conecta assistentes de IA a outros sistemas.
> Com o servidor MCP do Viralt, o assistente opera a sua conta por você, com as mesmas regras e limites
> do painel. Você pede em linguagem natural e ele usa as ferramentas do Viralt.

`h3` **O que dá para fazer** + `<ul>` em `grid gap-2 sm:grid-cols-2`, cada item com ícone
`text-primary` decorativo:

| Ícone | Item |
|---|---|
| `faBullhorn` | **Campanhas**: listar, criar, editar, duplicar, publicar e excluir |
| `faListCheck` | **Tarefas** (métodos de pontuar): criar, editar, reordenar e excluir |
| `faGift` | **Prêmios** e campos do formulário |
| `faUsers` | **Participantes**: listar, ver ranking, desclassificar e exportar em CSV |
| `faClipboardCheck` | **Moderação**: aprovar ou recusar envios e ver respostas |
| `faTrophy` | **Sorteio**: sortear ganhadores e enviar os avisos |
| `faChartLine` | **Números** do painel e de cada campanha |

### 7.2 Endereço do servidor

`Input readOnly` **Endereço do servidor** (`font-mono text-sm`, valor `mcpUrl` de `getSettings`)
com `rightSlot` Button `outline sm` **Copiar**. `hint` "Transporte HTTP (Streamable HTTP). Autenticação
pelo cabeçalho Authorization com o seu token."

Se `getSettings` falhar: valor `{window.location.origin}/mcp` com `hint` extra "Não foi possível
confirmar o endereço; confira com o suporte se a conexão falhar." Enquanto carrega: `Skeleton` com a
altura do campo.

### 7.3 Abas por cliente

`Tabs label="Assistente que você usa"` (horizontal, rolável no celular, já com borda inferior) e
`defaultValue="claude-code"`. Cada painel: `<ol>` numerado (`list-decimal pl-5 flex flex-col gap-2
text-sm`) + bloco(s) de código (§7.4).

Variáveis: `{mcpUrl}` = endereço do §7.2; `{token}` = valor real (passo 2) ou o marcador
**`SEU_TOKEN_AQUI`** (en `YOUR_TOKEN_HERE`, es `TU_TOKEN_AQUI`).

**Claude Code** (`id="claude-code"`)

1. Crie um token acima e copie o valor.
2. No terminal, rode o comando abaixo (troque o marcador pelo token, se ele aparecer).
3. Abra o Claude Code e digite `/mcp`: o servidor **viralt** deve aparecer como conectado.

```bash
claude mcp add --transport http viralt {mcpUrl} --header "Authorization: Bearer {token}"
```

**Claude Desktop** (`id="claude-desktop"`)

1. Instale o Node.js 18 ou mais novo (o Claude Desktop usa o conector `mcp-remote`).
2. No Claude Desktop, abra **Configurações › Desenvolvedor › Editar configuração**. Isso abre o
   arquivo `claude_desktop_config.json`.
3. Cole o bloco abaixo (se o arquivo já tiver `mcpServers`, acrescente só a entrada `viralt`) e salve.
4. Feche e abra o Claude Desktop de novo. O Viralt aparece na lista de ferramentas.

```json
{
  "mcpServers": {
    "viralt": {
      "command": "npx",
      "args": ["-y", "mcp-remote", "{mcpUrl}", "--header", "Authorization:${VIRALT_AUTH}"],
      "env": { "VIRALT_AUTH": "Bearer {token}" }
    }
  }
}
```

**Cursor e VS Code** (`id="cursor-vscode"`): dois blocos, cada um com legenda `h4` própria.

1. **Cursor**: crie (ou abra) o arquivo `.cursor/mcp.json` no projeto, ou `~/.cursor/mcp.json` para
   todos os projetos, cole o bloco e salve. Em **Settings › MCP**, o Viralt deve aparecer ativo.
2. **VS Code**: crie (ou abra) `.vscode/mcp.json` no projeto, cole o segundo bloco, salve e clique em
   **Start** acima da entrada `viralt`. Use o modo **Agent** do chat.

```json
{
  "mcpServers": {
    "viralt": {
      "url": "{mcpUrl}",
      "headers": { "Authorization": "Bearer {token}" }
    }
  }
}
```

```json
{
  "servers": {
    "viralt": {
      "type": "http",
      "url": "{mcpUrl}",
      "headers": { "Authorization": "Bearer {token}" }
    }
  }
}
```

**Outro cliente** (`id="other"`)

1. Procure nas configurações do seu assistente a opção de adicionar um servidor MCP remoto (HTTP).
2. Preencha com os dados abaixo.
3. Se o cliente só aceita servidores locais (comando), use o conector `mcp-remote` como no Claude
   Desktop.

`<dl>` em grid (rótulo `text-muted-foreground`, valor `font-mono`): **Endereço** `{mcpUrl}` ·
**Transporte** Streamable HTTP · **Cabeçalho** `Authorization: Bearer {token}`; e o bloco copiável:

```text
URL: {mcpUrl}
Transporte: Streamable HTTP
Cabeçalho: Authorization: Bearer {token}
```

(As palavras "URL", "Transporte", "Cabeçalho" do bloco são traduzidas; o resto é literal.)

### 7.4 Bloco de código copiável

Composição (não há componente `CodeBlock` em `ui/`; é marcação local da página):

```
┌ figure ────────────────────────────────────────────────────────────┐
│ figcaption: "Comando do Claude Code"            [ ⧉ Copiar ]        │  text-xs font-semibold muted; Button outline sm
│ ┌ pre (tabIndex=0, role="region", aria-label=figcaption) ─────────┐ │
│ │ claude mcp add --transport http viralt https://… --header "…"  │ │  font-mono text-sm, overflow-x-auto
│ └────────────────────────────────────────────────────────────────┘ │
└────────────────────────────────────────────────────────────────────┘
```

- `figure`: `rounded-md border border-border bg-surface-2`.
- Cabeçalho do bloco: `flex items-center justify-between gap-2 border-b border-border px-3 py-1.5`.
- `pre`: `overflow-x-auto p-3 font-mono text-sm leading-relaxed text-foreground` com `tabIndex={0}`
  (região rolável alcançável por teclado) e o anel `focusRing` do `cn.ts`. Sem quebra de linha
  automática (preserva o JSON); o comando de uma linha rola na horizontal dentro do bloco, nunca a
  página.
- O marcador `SEU_TOKEN_AQUI` vai como texto puro dentro do `pre` (o que é copiado é exatamente o que
  se vê). Destaque visual opcional: envolver o marcador em `<mark class="rounded-sm bg-accent-subtle
  text-foreground">` (contraste `#1a1030`/`#fff1c7` ≥ 4,5:1); copiar usa a string, não o DOM.
- Abaixo dos blocos da página (fora do passo 2): `text-xs text-muted-foreground` "Troque
  SEU_TOKEN_AQUI pelo valor do seu token."
- O valor real do token só entra nos blocos dentro do passo 2 do modal. A seção da página **sempre**
  mostra o marcador (FR-012).

### 7.5 Exemplos de pedidos

`h3` **Exemplos de pedidos** + `<ul>` de citações (`flex flex-col gap-2`), cada uma em
`rounded-md bg-surface-2 px-3 py-2 text-sm` com ícone `faComment` decorativo. Sem botão de copiar
(são exemplos de linguagem, não comandos).

1. "Liste minhas campanhas ativas e quantos participantes cada uma tem."
2. "Crie uma campanha de sorteio de um fone de ouvido que termina na sexta às 18h, com as tarefas
   seguir no Instagram e indicar amigos."
3. "Quantos participantes a campanha Black Friday tem? Mostre os 10 primeiros do ranking."
4. "Adicione o prêmio 'Vale-compras de R$ 100' à campanha Natal 2026."
5. "Mostre os envios pendentes da campanha Concurso de Fotos para eu aprovar ou recusar."
6. "Sorteie 1 ganhador da campanha Natal 2026 e me mostre quem foi antes de enviar o aviso."
7. "Exporte em CSV os inscritos na newsletter da campanha Black Friday."

### 7.6 Cuidados de segurança

Bloco `rounded-lg border border-border bg-surface-2 p-4` com `h3` **Cuidados de segurança** (ícone
`faShieldHalved` `text-secondary`) e `<ul>` com ícone por item:

- `faUserLock` **Não compartilhe o token.** Quem tiver o valor age como você.
- `faUnlockKeyhole` **O token dá acesso a toda a sua conta**: campanhas, participantes, sorteios e
  exclusões. O assistente pede confirmação antes de ações que não têm volta, mas a decisão é sua.
- `faHourglassHalf` **Prefira expiração curta** e crie um token por assistente ou computador.
- `faBan` **Revogue na hora se ele vazar** (por exemplo, se aparecer num repositório ou print). A
  revogação vale imediatamente.
- `faKey` **Trocar a senha não revoga os tokens.** Revogue os que não reconhecer.
- `faEnvelope` Avisamos por e-mail 7 dias antes de um token expirar.

## 8. Copiar (comportamento comum)

Vale para: valor do token, endereço do servidor e cada bloco de código.

1. `navigator.clipboard.writeText(texto)`.
2. Sucesso: o botão troca ícone para `faCheck` e texto para **Copiado** por 2 s (largura mínima fixa
   `min-w-[6.5rem]` para não pular); a região viva da página/modal anuncia "Token copiado." /
   "Endereço copiado." / "Configuração copiada." (`aria-live="polite"`, `sr-only`; limpar e escrever de
   novo para repetir o anúncio).
3. Falha (sem permissão/HTTP): seleciona o texto do campo/`pre` e anuncia + mostra `toast.error`
   "Não foi possível copiar. O texto foi selecionado: use Ctrl+C (ou Cmd+C)."
4. O nome acessível do botão continua "Copiar …" com contexto: `aria-label="Copiar token"`,
   "Copiar endereço do servidor", "Copiar {figcaption}".

Uma única região viva por contexto: uma na página (fora do modal) e uma dentro do `Modal` (o
conteúdo fora do diálogo fica `aria-hidden` enquanto ele está aberto).

## 9. Revogar

`useConfirm()` (`ConfirmProvider` já está na cadeia de providers):

| Opção | Valor |
|---|---|
| `tone` | `danger` |
| `title` | Revogar o token “{name}”? |
| `description` | Quem estiver usando este token perde o acesso na hora. Isso não pode ser desfeito. |
| `confirmLabel` | Revogar token |
| `cancelLabel` | Cancelar |

- Confirmado: `revoke(patId)`; sucesso → `toast.success` "Token “{name}” revogado.", a linha passa a
  **Revogado** (sem botão) e o contador cai 1; o foco vai para o nome da linha (rowHeader com
  `tabIndex={-1}`) ou, no celular, para o `h3` do cartão.
- 404 (não é do usuário / já sumiu): recarrega a lista + `toast.error` "Este token não foi encontrado.
  A lista foi atualizada."
- Outro erro: `toast.error` "Não foi possível revogar o token. Tente de novo."

## 10. Acessibilidade (WCAG 2.1 AA)

- **Situação com texto** (1.4.1): selos têm palavra + ícone; "Expira em breve" ainda soma a data
  relativa em texto.
- **Tabela** (1.3.1): `caption` (oculto), `<th scope="col">` em todos os cabeçalhos, nome como
  `<th scope="row">`; coluna de ações com cabeçalho `sr-only` "Ações"; botões Revogar com nome
  completo ("Revogar o token Claude no notebook").
- **Cartões**: `<ul>` com `aria-label`, nome em `h3`, metadados em `<dl>`.
- **Modal** (Radix Dialog): foco inicial no campo Nome (passo 1) e no campo do token (passo 2); foco
  preso; Esc fecha só no passo 1; ao fechar, foco volta ao gatilho. Troca de passo anuncia o novo
  título (o `Dialog.Title` muda e o foco vai para o campo do token, cujo rótulo é lido com ele).
- **Formulário**: rótulos visíveis, `required`, erros ligados por `aria-describedby`, foco no
  primeiro campo com erro; `RadioGroup` com `fieldset`/`legend`; resumo da data em `aria-live`.
- **Copiar**: anúncio "Copiado" em `aria-live="polite"` (4.1.3); o estado não depende só do ícone.
- **Botão desabilitado com motivo**: `aria-describedby` para o texto do limite (que é visível).
- **Blocos de código**: `pre` focável com nome (`role="region"` + `aria-label`), rolagem horizontal
  interna, sem rolagem da página a 320 px (1.4.10).
- **Abas**: Radix Tabs (setas, Home/End, `aria-selected`), `label` do `Tabs`.
- **Alvos**: todos os botões ≥ 44 × 44 px (`min-h-11`); pílulas de expiração `min-h-11`.
- **Movimento**: só a troca de ícone do Copiar (sem animação); `prefers-reduced-motion` já coberto
  pelo tema.
- **Idioma**: marcador e textos traduzidos; `lang` do documento acompanha o i18n.
- Meta: axe-core (`wcag2a`, `wcag2aa`, `wcag21a`, `wcag21aa`) **0 violações** a 375 e 1280 px, com o
  modal aberto nos dois passos.

## 11. Componentes, props e tokens

| Peça | Componente `ui/` | Props-chave |
|---|---|---|
| Página | `PageContainer` `wide` + `PageHeader` | `title`, `description`, `breadcrumb`, `actions` |
| Contador | `Badge` | `neutral` / `warning`, `icon={faKey}` |
| Criar token | `Button` | `primary`, `leftIcon`, `disabled`, `aria-describedby` |
| Cartões de seção | `Card`, `CardHeader`, `CardTitle`, `CardDescription`, `CardContent` | `as="section"` |
| Lista ≥ md | `Table` | `columns` (rowHeader, actions), `caption`, `loading`, `empty` |
| Lista < md | `Card` por item | `<ul>`/`<li>`, `<dl>` |
| Situação | `Badge` | `success`/`warning`/`neutral`/`danger` + ícone |
| Revogar | `Button` + `useConfirm` | `outline sm` com classes `danger`; `tone="danger"` |
| Limite / erros / aviso | `Alert` | `warning`/`danger`, `title`, `announce`, `action` |
| Modal | `Modal` | `size="lg"`, `initialFocus`, `preventClose` (passo 2), `footer` |
| Nome / data / token / endereço | `Input` | `hint`, `error`, `readOnly`, `rightSlot`, `type="date"` |
| Expiração | `RadioGroup` + `Radio` | `legend`, `error` |
| Como usar | `Tabs` | `items`, `label`, `defaultValue` |
| Carregando | `Skeleton`, `SkeletonCard`, `Table loading` | — |

Tokens usados (todos já existentes): `background`, `surface`, `surface-2`, `muted`,
`muted-foreground`, `border`, `input`, `primary`(`-subtle`), `secondary`, `accent-subtle`,
`success`(`-subtle`), `warning`(`-subtle`), `danger`(`-subtle`), `ring`; `font-display`, `font-sans`,
`font-mono`; `radius-md`/`radius-lg`; `shadow-sm`. **Nenhum `theme.extend`/token novo.**

## 12. Textos e chaves i18n (`access_tokens.*`)

Interpolação no padrão do `i18next` (`{{x}}`); plurais com `_one`/`_other`. pt-BR com acentuação
completa.

### 12.1 Página e lista

| Chave | pt | en | es |
|---|---|---|---|
| `access_tokens.menu` | Tokens de acesso | Access tokens | Tokens de acceso |
| `access_tokens.breadcrumb` | Conta | Account | Cuenta |
| `access_tokens.title` | Tokens de acesso | Access tokens | Tokens de acceso |
| `access_tokens.description` | Conecte assistentes de IA à sua conta do Viralt pelo MCP. Cada token tem nome e data de expiração. | Connect AI assistants to your Viralt account through MCP. Each token has a name and an expiration date. | Conecta asistentes de IA a tu cuenta de Viralt mediante MCP. Cada token tiene nombre y fecha de vencimiento. |
| `access_tokens.counter` | {{count}} de {{max}} ativos | {{count}} of {{max}} active | {{count}} de {{max}} activos |
| `access_tokens.create` | Criar token | Create token | Crear token |
| `access_tokens.create_first` | Criar primeiro token | Create your first token | Crear el primer token |
| `access_tokens.list.title` | Seus tokens | Your tokens | Tus tokens |
| `access_tokens.list.description` | Só o início de cada token fica guardado. O valor completo aparece uma única vez, ao criar. | Only the start of each token is stored. The full value is shown only once, when you create it. | Solo se guarda el inicio de cada token. El valor completo se muestra una única vez, al crearlo. |
| `access_tokens.list.caption` | Seus tokens de acesso | Your access tokens | Tus tokens de acceso |
| `access_tokens.columns.name` | Nome | Name | Nombre |
| `access_tokens.columns.prefix` | Prefixo | Prefix | Prefijo |
| `access_tokens.columns.status` | Situação | Status | Estado |
| `access_tokens.columns.created` | Criado em | Created | Creado el |
| `access_tokens.columns.expires` | Expira em | Expires | Vence el |
| `access_tokens.columns.last_used` | Último uso | Last used | Último uso |
| `access_tokens.columns.actions` | Ações | Actions | Acciones |
| `access_tokens.prefix_aria` | Começa com {{prefix}} | Starts with {{prefix}} | Empieza con {{prefix}} |
| `access_tokens.never_used` | Nunca usado | Never used | Nunca usado |
| `access_tokens.no_action` | Nenhuma ação | No actions | Sin acciones |
| `access_tokens.status.active` | Ativo | Active | Activo |
| `access_tokens.status.expiring` | Expira em breve | Expiring soon | Vence pronto |
| `access_tokens.status.expired` | Expirado | Expired | Vencido |
| `access_tokens.status.revoked` | Revogado | Revoked | Revocado |
| `access_tokens.status_since` | em {{date}} | on {{date}} | el {{date}} |
| `access_tokens.revoke` | Revogar | Revoke | Revocar |
| `access_tokens.revoke_aria` | Revogar o token {{name}} | Revoke the token {{name}} | Revocar el token {{name}} |
| `access_tokens.empty.title` | Você ainda não tem tokens | You don't have any tokens yet | Aún no tienes tokens |
| `access_tokens.empty.body` | Crie um token para conectar seu assistente de IA (Claude, Cursor, VS Code…) à sua conta. Veja como usar logo abaixo. | Create a token to connect your AI assistant (Claude, Cursor, VS Code…) to your account. See how to use it below. | Crea un token para conectar tu asistente de IA (Claude, Cursor, VS Code…) a tu cuenta. Mira cómo usarlo más abajo. |
| `access_tokens.limit.title` | Limite de tokens ativos atingido | Active token limit reached | Límite de tokens activos alcanzado |
| `access_tokens.limit.body` | Você tem {{max}} tokens ativos, o máximo permitido. Revogue um token que não usa mais para criar outro. | You have {{max}} active tokens, the maximum allowed. Revoke a token you no longer use to create another one. | Tienes {{max}} tokens activos, el máximo permitido. Revoca un token que ya no uses para crear otro. |
| `access_tokens.load_error` | Não foi possível carregar seus tokens. | Your tokens could not be loaded. | No se pudieron cargar tus tokens. |
| `access_tokens.retry` | Tentar de novo | Try again | Intentar de nuevo |

### 12.2 Revogar

| Chave | pt | en | es |
|---|---|---|---|
| `access_tokens.revoke_confirm.title` | Revogar o token “{{name}}”? | Revoke the token “{{name}}”? | ¿Revocar el token “{{name}}”? |
| `access_tokens.revoke_confirm.description` | Quem estiver usando este token perde o acesso na hora. Isso não pode ser desfeito. | Anyone using this token loses access immediately. This cannot be undone. | Quien esté usando este token pierde el acceso de inmediato. No se puede deshacer. |
| `access_tokens.revoke_confirm.confirm` | Revogar token | Revoke token | Revocar token |
| `access_tokens.revoke_confirm.cancel` | Cancelar | Cancel | Cancelar |
| `access_tokens.revoke_success` | Token “{{name}}” revogado. | Token “{{name}}” revoked. | Token “{{name}}” revocado. |
| `access_tokens.revoke_not_found` | Este token não foi encontrado. A lista foi atualizada. | This token was not found. The list has been refreshed. | No se encontró este token. La lista se actualizó. |
| `access_tokens.revoke_error` | Não foi possível revogar o token. Tente de novo. | The token could not be revoked. Please try again. | No se pudo revocar el token. Inténtalo de nuevo. |

### 12.3 Criar (passo 1) e erros

| Chave | pt | en | es |
|---|---|---|---|
| `access_tokens.create_modal.title` | Criar token de acesso | Create access token | Crear token de acceso |
| `access_tokens.create_modal.description` | Dê um nome que lembre onde ele será usado e escolha quando ele deve expirar. | Give it a name that reminds you where it will be used and choose when it should expire. | Dale un nombre que te recuerde dónde se usará y elige cuándo debe vencer. |
| `access_tokens.create_modal.name_label` | Nome do token | Token name | Nombre del token |
| `access_tokens.create_modal.name_placeholder` | Ex.: Claude no notebook | E.g.: Claude on my laptop | Ej.: Claude en el portátil |
| `access_tokens.create_modal.name_hint` | Até 60 caracteres. {{count}}/60 | Up to 60 characters. {{count}}/60 | Hasta 60 caracteres. {{count}}/60 |
| `access_tokens.create_modal.expiry_legend` | Expiração | Expiration | Vencimiento |
| `access_tokens.create_modal.expiry_7` | 7 dias | 7 days | 7 días |
| `access_tokens.create_modal.expiry_30` | 30 dias | 30 days | 30 días |
| `access_tokens.create_modal.expiry_90` | 90 dias | 90 days | 90 días |
| `access_tokens.create_modal.expiry_365` | 1 ano | 1 year | 1 año |
| `access_tokens.create_modal.expiry_custom` | Data personalizada | Custom date | Fecha personalizada |
| `access_tokens.create_modal.date_label` | Data de expiração | Expiration date | Fecha de vencimiento |
| `access_tokens.create_modal.date_hint` | Entre amanhã e {{max}}. | Between tomorrow and {{max}}. | Entre mañana y el {{max}}. |
| `access_tokens.create_modal.expires_preview` | O token vai expirar em {{date}}, às 23:59. | The token will expire on {{date}} at 11:59 PM. | El token vencerá el {{date}} a las 23:59. |
| `access_tokens.create_modal.submit` | Criar token | Create token | Crear token |
| `access_tokens.create_modal.submitting` | Criando… | Creating… | Creando… |
| `access_tokens.create_modal.cancel` | Cancelar | Cancel | Cancelar |
| `access_tokens.errors.NAME_REQUIRED` | Informe um nome para o token. | Enter a name for the token. | Escribe un nombre para el token. |
| `access_tokens.errors.NAME_TOO_LONG` | O nome pode ter no máximo 60 caracteres. | The name can have at most 60 characters. | El nombre puede tener como máximo 60 caracteres. |
| `access_tokens.errors.EXPIRES_AT_INVALID` | Escolha uma data de expiração entre amanhã e daqui a 1 ano. | Choose an expiration date between tomorrow and 1 year from now. | Elige una fecha de vencimiento entre mañana y dentro de 1 año. |
| `access_tokens.errors.TOO_MANY_TOKENS` | Você já tem 10 tokens ativos. Revogue um token para criar outro. | You already have 10 active tokens. Revoke one to create another. | Ya tienes 10 tokens activos. Revoca uno para crear otro. |
| `access_tokens.errors.INTERACTIVE_SESSION_REQUIRED` | Esta ação só pode ser feita pelo painel, com login normal. | This action can only be done in the dashboard with a regular sign-in. | Esta acción solo se puede hacer desde el panel, con inicio de sesión normal. |
| `access_tokens.errors.generic` | Não foi possível criar o token. Tente de novo. | The token could not be created. Please try again. | No se pudo crear el token. Inténtalo de nuevo. |

### 12.4 Criado (passo 2) e Copiar

| Chave | pt | en | es |
|---|---|---|---|
| `access_tokens.created.title` | Copie seu token | Copy your token | Copia tu token |
| `access_tokens.created.description` | Token “{{name}}” criado. Expira em {{date}}. | Token “{{name}}” created. It expires on {{date}}. | Token “{{name}}” creado. Vence el {{date}}. |
| `access_tokens.created.warning_title` | Este valor não será mostrado de novo | This value won't be shown again | Este valor no se mostrará de nuevo |
| `access_tokens.created.warning_body` | Copie agora e guarde num lugar seguro, como um gerenciador de senhas. Se perder, revogue este token e crie outro. | Copy it now and keep it somewhere safe, like a password manager. If you lose it, revoke this token and create another one. | Cópialo ahora y guárdalo en un lugar seguro, como un gestor de contraseñas. Si lo pierdes, revoca este token y crea otro. |
| `access_tokens.created.token_label` | Seu token | Your token | Tu token |
| `access_tokens.created.how_to_title` | Como usar este token | How to use this token | Cómo usar este token |
| `access_tokens.created.filled_note` | Estes blocos já trazem o seu token. Depois de fechar, eles voltam a mostrar {{placeholder}}. | These blocks already include your token. After you close this, they will show {{placeholder}} again. | Estos bloques ya incluyen tu token. Después de cerrar, volverán a mostrar {{placeholder}}. |
| `access_tokens.created.done` | Concluir | Done | Listo |
| `access_tokens.copy.label` | Copiar | Copy | Copiar |
| `access_tokens.copy.done` | Copiado | Copied | Copiado |
| `access_tokens.copy.token_aria` | Copiar token | Copy token | Copiar token |
| `access_tokens.copy.url_aria` | Copiar endereço do servidor | Copy server address | Copiar dirección del servidor |
| `access_tokens.copy.block_aria` | Copiar {{label}} | Copy {{label}} | Copiar {{label}} |
| `access_tokens.copy.token_copied` | Token copiado. | Token copied. | Token copiado. |
| `access_tokens.copy.url_copied` | Endereço copiado. | Address copied. | Dirección copiada. |
| `access_tokens.copy.block_copied` | Configuração copiada. | Configuration copied. | Configuración copiada. |
| `access_tokens.copy.failed` | Não foi possível copiar. O texto foi selecionado: use Ctrl+C (ou Cmd+C). | Could not copy. The text is selected: press Ctrl+C (or Cmd+C). | No se pudo copiar. El texto quedó seleccionado: usa Ctrl+C (o Cmd+C). |

### 12.5 Como usar

| Chave | pt | en | es |
|---|---|---|---|
| `access_tokens.how_to.title` | Como usar | How to use | Cómo usar |
| `access_tokens.how_to.what_title` | O que é o MCP | What MCP is | Qué es MCP |
| `access_tokens.how_to.what_body` | O MCP (Model Context Protocol) é um padrão aberto que conecta assistentes de IA a outros sistemas. Com o servidor MCP do Viralt, o assistente opera a sua conta por você, com as mesmas regras e limites do painel. Você pede em linguagem natural e ele usa as ferramentas do Viralt. | MCP (Model Context Protocol) is an open standard that connects AI assistants to other systems. With the Viralt MCP server, the assistant runs your account for you, with the same rules and limits as the dashboard. You ask in plain language and it uses Viralt's tools. | MCP (Model Context Protocol) es un estándar abierto que conecta asistentes de IA con otros sistemas. Con el servidor MCP de Viralt, el asistente gestiona tu cuenta por ti, con las mismas reglas y límites del panel. Tú pides en lenguaje natural y él usa las herramientas de Viralt. |
| `access_tokens.how_to.can_do_title` | O que dá para fazer | What you can do | Qué puedes hacer |
| `access_tokens.how_to.can_do.campaigns` | **Campanhas**: listar, criar, editar, duplicar, publicar e excluir | **Campaigns**: list, create, edit, duplicate, publish and delete | **Campañas**: listar, crear, editar, duplicar, publicar y eliminar |
| `access_tokens.how_to.can_do.tasks` | **Tarefas** (métodos de pontuar): criar, editar, reordenar e excluir | **Tasks** (entry methods): create, edit, reorder and delete | **Tareas** (métodos para sumar puntos): crear, editar, reordenar y eliminar |
| `access_tokens.how_to.can_do.prizes` | **Prêmios** e campos do formulário | **Prizes** and form fields | **Premios** y campos del formulario |
| `access_tokens.how_to.can_do.participants` | **Participantes**: listar, ver ranking, desclassificar e exportar em CSV | **Participants**: list, view ranking, disqualify and export to CSV | **Participantes**: listar, ver ranking, descalificar y exportar en CSV |
| `access_tokens.how_to.can_do.moderation` | **Moderação**: aprovar ou recusar envios e ver respostas | **Moderation**: approve or reject submissions and view answers | **Moderación**: aprobar o rechazar envíos y ver respuestas |
| `access_tokens.how_to.can_do.draw` | **Sorteio**: sortear ganhadores e enviar os avisos | **Draw**: pick winners and send the notices | **Sorteo**: sortear ganadores y enviar los avisos |
| `access_tokens.how_to.can_do.numbers` | **Números** do painel e de cada campanha | **Numbers** for the dashboard and each campaign | **Cifras** del panel y de cada campaña |
| `access_tokens.how_to.url_label` | Endereço do servidor | Server address | Dirección del servidor |
| `access_tokens.how_to.url_hint` | Transporte HTTP (Streamable HTTP). Autenticação pelo cabeçalho Authorization com o seu token. | HTTP transport (Streamable HTTP). Authentication through the Authorization header with your token. | Transporte HTTP (Streamable HTTP). Autenticación con el encabezado Authorization y tu token. |
| `access_tokens.how_to.url_fallback` | Não foi possível confirmar o endereço; confira com o suporte se a conexão falhar. | The address could not be confirmed; check with support if the connection fails. | No se pudo confirmar la dirección; consulta con soporte si la conexión falla. |
| `access_tokens.how_to.clients_label` | Assistente que você usa | Assistant you use | Asistente que usas |
| `access_tokens.how_to.tab.claude_code` | Claude Code | Claude Code | Claude Code |
| `access_tokens.how_to.tab.claude_desktop` | Claude Desktop | Claude Desktop | Claude Desktop |
| `access_tokens.how_to.tab.cursor_vscode` | Cursor e VS Code | Cursor and VS Code | Cursor y VS Code |
| `access_tokens.how_to.tab.other` | Outro cliente | Other client | Otro cliente |
| `access_tokens.how_to.placeholder` | SEU_TOKEN_AQUI | YOUR_TOKEN_HERE | TU_TOKEN_AQUI |
| `access_tokens.how_to.placeholder_note` | Troque {{placeholder}} pelo valor do seu token. | Replace {{placeholder}} with your token value. | Reemplaza {{placeholder}} por el valor de tu token. |
| `access_tokens.how_to.claude_code.step1` | Crie um token acima e copie o valor. | Create a token above and copy its value. | Crea un token arriba y copia su valor. |
| `access_tokens.how_to.claude_code.step2` | No terminal, rode o comando abaixo (troque o marcador pelo token, se ele aparecer). | In the terminal, run the command below (replace the placeholder with your token if it appears). | En la terminal, ejecuta el comando de abajo (reemplaza el marcador por tu token si aparece). |
| `access_tokens.how_to.claude_code.step3` | Abra o Claude Code e digite /mcp: o servidor viralt deve aparecer como conectado. | Open Claude Code and type /mcp: the viralt server should show as connected. | Abre Claude Code y escribe /mcp: el servidor viralt debe aparecer como conectado. |
| `access_tokens.how_to.claude_code.block` | Comando do Claude Code | Claude Code command | Comando de Claude Code |
| `access_tokens.how_to.claude_desktop.step1` | Instale o Node.js 18 ou mais novo (o Claude Desktop usa o conector mcp-remote). | Install Node.js 18 or newer (Claude Desktop uses the mcp-remote connector). | Instala Node.js 18 o más reciente (Claude Desktop usa el conector mcp-remote). |
| `access_tokens.how_to.claude_desktop.step2` | No Claude Desktop, abra Configurações › Desenvolvedor › Editar configuração. Isso abre o arquivo claude_desktop_config.json. | In Claude Desktop, open Settings › Developer › Edit Config. This opens the claude_desktop_config.json file. | En Claude Desktop, abre Configuración › Desarrollador › Editar configuración. Así se abre el archivo claude_desktop_config.json. |
| `access_tokens.how_to.claude_desktop.step3` | Cole o bloco abaixo (se o arquivo já tiver mcpServers, acrescente só a entrada viralt) e salve. | Paste the block below (if the file already has mcpServers, add only the viralt entry) and save. | Pega el bloque de abajo (si el archivo ya tiene mcpServers, agrega solo la entrada viralt) y guarda. |
| `access_tokens.how_to.claude_desktop.step4` | Feche e abra o Claude Desktop de novo. O Viralt aparece na lista de ferramentas. | Quit and reopen Claude Desktop. Viralt shows up in the tools list. | Cierra y vuelve a abrir Claude Desktop. Viralt aparece en la lista de herramientas. |
| `access_tokens.how_to.claude_desktop.block` | Configuração do Claude Desktop (claude_desktop_config.json) | Claude Desktop configuration (claude_desktop_config.json) | Configuración de Claude Desktop (claude_desktop_config.json) |
| `access_tokens.how_to.cursor.step1` | Cursor: crie (ou abra) o arquivo .cursor/mcp.json no projeto, ou ~/.cursor/mcp.json para todos os projetos, cole o bloco e salve. Em Settings › MCP, o Viralt deve aparecer ativo. | Cursor: create (or open) .cursor/mcp.json in the project, or ~/.cursor/mcp.json for all projects, paste the block and save. In Settings › MCP, Viralt should show as enabled. | Cursor: crea (o abre) el archivo .cursor/mcp.json en el proyecto, o ~/.cursor/mcp.json para todos los proyectos, pega el bloque y guarda. En Settings › MCP, Viralt debe aparecer activo. |
| `access_tokens.how_to.vscode.step1` | VS Code: crie (ou abra) .vscode/mcp.json no projeto, cole o segundo bloco, salve e clique em Start acima da entrada viralt. Use o modo Agent do chat. | VS Code: create (or open) .vscode/mcp.json in the project, paste the second block, save and click Start above the viralt entry. Use Agent mode in chat. | VS Code: crea (o abre) .vscode/mcp.json en el proyecto, pega el segundo bloque, guarda y haz clic en Start encima de la entrada viralt. Usa el modo Agent del chat. |
| `access_tokens.how_to.cursor.block` | Configuração do Cursor (.cursor/mcp.json) | Cursor configuration (.cursor/mcp.json) | Configuración de Cursor (.cursor/mcp.json) |
| `access_tokens.how_to.vscode.block` | Configuração do VS Code (.vscode/mcp.json) | VS Code configuration (.vscode/mcp.json) | Configuración de VS Code (.vscode/mcp.json) |
| `access_tokens.how_to.other.step1` | Procure nas configurações do seu assistente a opção de adicionar um servidor MCP remoto (HTTP). | In your assistant's settings, look for the option to add a remote (HTTP) MCP server. | En la configuración de tu asistente, busca la opción para agregar un servidor MCP remoto (HTTP). |
| `access_tokens.how_to.other.step2` | Preencha com os dados abaixo. | Fill in the details below. | Completa con los datos de abajo. |
| `access_tokens.how_to.other.step3` | Se o cliente só aceita servidores locais (comando), use o conector mcp-remote como no Claude Desktop. | If the client only accepts local (command) servers, use the mcp-remote connector as in Claude Desktop. | Si el cliente solo acepta servidores locales (comando), usa el conector mcp-remote como en Claude Desktop. |
| `access_tokens.how_to.other.url` | Endereço | Address | Dirección |
| `access_tokens.how_to.other.transport` | Transporte | Transport | Transporte |
| `access_tokens.how_to.other.header` | Cabeçalho | Header | Encabezado |
| `access_tokens.how_to.other.block` | Dados de conexão | Connection details | Datos de conexión |
| `access_tokens.how_to.examples_title` | Exemplos de pedidos | Example requests | Ejemplos de pedidos |
| `access_tokens.how_to.examples.1` | Liste minhas campanhas ativas e quantos participantes cada uma tem. | List my active campaigns and how many participants each one has. | Enumera mis campañas activas y cuántos participantes tiene cada una. |
| `access_tokens.how_to.examples.2` | Crie uma campanha de sorteio de um fone de ouvido que termina na sexta às 18h, com as tarefas seguir no Instagram e indicar amigos. | Create a giveaway campaign for a pair of headphones ending Friday at 6 PM, with the tasks follow on Instagram and refer friends. | Crea una campaña de sorteo de unos auriculares que termine el viernes a las 18 h, con las tareas seguir en Instagram e invitar amigos. |
| `access_tokens.how_to.examples.3` | Quantos participantes a campanha Black Friday tem? Mostre os 10 primeiros do ranking. | How many participants does the Black Friday campaign have? Show the top 10 of the ranking. | ¿Cuántos participantes tiene la campaña Black Friday? Muestra los 10 primeros del ranking. |
| `access_tokens.how_to.examples.4` | Adicione o prêmio "Vale-compras de R$ 100" à campanha Natal 2026. | Add the prize "$100 gift card" to the Christmas 2026 campaign. | Agrega el premio "Vale de compra de 100 €" a la campaña Navidad 2026. |
| `access_tokens.how_to.examples.5` | Mostre os envios pendentes da campanha Concurso de Fotos para eu aprovar ou recusar. | Show the pending submissions of the Photo Contest campaign so I can approve or reject them. | Muestra los envíos pendientes de la campaña Concurso de Fotos para que los apruebe o rechace. |
| `access_tokens.how_to.examples.6` | Sorteie 1 ganhador da campanha Natal 2026 e me mostre quem foi antes de enviar o aviso. | Draw 1 winner for the Christmas 2026 campaign and show me who it is before sending the notice. | Sortea 1 ganador de la campaña Navidad 2026 y muéstrame quién es antes de enviar el aviso. |
| `access_tokens.how_to.examples.7` | Exporte em CSV os inscritos na newsletter da campanha Black Friday. | Export the newsletter subscribers of the Black Friday campaign to CSV. | Exporta en CSV los suscriptores del boletín de la campaña Black Friday. |
| `access_tokens.how_to.security_title` | Cuidados de segurança | Security tips | Cuidados de seguridad |
| `access_tokens.how_to.security.share` | **Não compartilhe o token.** Quem tiver o valor age como você. | **Don't share the token.** Anyone who has it acts as you. | **No compartas el token.** Quien lo tenga actúa como tú. |
| `access_tokens.how_to.security.full_access` | **O token dá acesso a toda a sua conta**: campanhas, participantes, sorteios e exclusões. O assistente pede confirmação antes de ações que não têm volta, mas a decisão é sua. | **The token gives access to your whole account**: campaigns, participants, draws and deletions. The assistant asks for confirmation before irreversible actions, but the decision is yours. | **El token da acceso a toda tu cuenta**: campañas, participantes, sorteos y eliminaciones. El asistente pide confirmación antes de acciones irreversibles, pero la decisión es tuya. |
| `access_tokens.how_to.security.short_expiry` | **Prefira expiração curta** e crie um token por assistente ou computador. | **Prefer a short expiration** and create one token per assistant or computer. | **Prefiere un vencimiento corto** y crea un token por asistente o computadora. |
| `access_tokens.how_to.security.revoke_leak` | **Revogue na hora se ele vazar** (por exemplo, se aparecer num repositório ou print). A revogação vale imediatamente. | **Revoke it right away if it leaks** (for example, in a repository or a screenshot). Revocation takes effect immediately. | **Revócalo enseguida si se filtra** (por ejemplo, en un repositorio o una captura). La revocación es inmediata. |
| `access_tokens.how_to.security.password` | **Trocar a senha não revoga os tokens.** Revogue os que não reconhecer. | **Changing your password doesn't revoke tokens.** Revoke any you don't recognize. | **Cambiar la contraseña no revoca los tokens.** Revoca los que no reconozcas. |
| `access_tokens.how_to.security.email` | Avisamos por e-mail 7 dias antes de um token expirar. | We'll email you 7 days before a token expires. | Te avisamos por correo 7 días antes de que venza un token. |

Os blocos de configuração (`{mcpUrl}`, `viralt`, chaves JSON, `Authorization: Bearer`) **não** são
traduzidos; só o marcador do token e os rótulos do bloco "Outro cliente". Texto com `**…**` é
renderizado com `Trans` (`<b>`), nunca com HTML vindo de dados.

## 13. Critérios de aceite do design

1. A 375 px a página não rola na horizontal (blocos de código rolam dentro de si).
2. Lista ≥ 768 px em tabela, abaixo disso em cartões, com os mesmos dados.
3. Os 4 selos aparecem com texto + ícone; "Nunca usado" em texto.
4. Com 10 ativos: selo do contador em aviso, botão desabilitado ligado ao texto do limite.
5. Modal: padrão 90 dias; data personalizada limitada a amanhã…hoje + 365; resumo da data ao vivo;
   erros por código no lugar certo.
6. Passo 2: valor em campo só leitura, Copiar anuncia "Copiado", Alert de aviso, blocos preenchidos;
   Esc/clique fora não fecham; ao fechar, o valor some e os blocos da página mostram o marcador.
7. Revogar pede confirmação `danger`, atualiza a linha e o contador.
8. "Como usar": o que é, 7 itens, endereço com Copiar, 4 abas com passos + bloco + Copiar, 7
   exemplos, 6 cuidados; tudo em pt, en e es.
9. axe-core 0 violações a 375 e 1280 px, modal aberto nos dois passos incluído.
