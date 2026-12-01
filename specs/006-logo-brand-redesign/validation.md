# Validação: feature 006

## T001: linha de base (2026-12-01, branch `006-logo-brand-redesign`, estado da 005 não commitado)

| Verificação | Resultado |
|---|---|
| `npm test` (frontend) | 13 arquivos, 186 testes aprovados |
| `npm run build` | OK |
| Checklist `requirements.md` | 16/16 ✓ |

**Construtor** (`layout6.cjs`, T002): 7 passos × criação/edição × 320, 375, 1024, 1280, 1366, 1440,
1536, 1600 e 1920 px, mais zoom 200% a 1366 px.

| Medida | Antes |
|---|---|
| Rolagem horizontal da página | nenhuma em todas as larguras |
| Falhas totais | **14**, todas a 1366 px |
| Largura do formulário a 1366 px | **518 px** (meta ≥ 560) |
| Linhas do rótulo de passo a 1366 px | 2 em criação, **3 em edição** ("Métodos / de / pontuar"; meta ≤ 2) |
| Zoom 200% (viewport 683) | sem estouro; preview vai para o botão |

O aperto não aparece como rolagem: o grid espreme o formulário e quebra os rótulos. É isso que o
script mede.

## T011: gate de aprovação do design

O pacote D1–D7 foi entregue pelo `ux-designer` em `docs/design/` e está **aprovado**.

**Paleta e tipografia**

| Item | Valor |
|---|---|
| Fundo | `#120B1F` |
| surface | `#1C1330` |
| surface-2 | `#271B40` |
| primary | magenta `#FF4F9A`, texto em tinta (6,25:1) |
| secondary | violeta `#7B2CF0` |
| accent | âmbar `#FDB022` |
| Fonte de display | Fredoka (`@fontsource-variable/fredoka`) |

**Contraste recalculado pela sessão principal** (12 pares, todos conferem com a tabela do designer):

| Par | Ratio |
|---|---|
| texto/fundo | 17,19 |
| muted-foreground/surface | 8,17 |
| muted-foreground/surface-2 | 7,36 |
| tinta/primary | 6,25 |
| primary/muted | 4,74 |
| link/surface | 7,88 |
| tinta/accent | 10,44 |
| branco/secondary | 6,07 |
| input/muted (borda de controle, mínimo 3) | 4,24 |
| ring/surface-2 | 7,51 |
| danger/surface | 6,38 |
| tinta/magenta da marca | 4,57 |

**Mockups e axe**: 0 violações A/AA e 0 rolagem horizontal. A 1366 px, o mockup do construtor fica
em `medium`, com formulário de 721 px e rótulos de 1 linha.

**Variantes da logo**: geradas por script e conferidas visualmente. Os @2x ficaram abaixo de 37 KB
e o favicon tem 3,5 KB.

**Ajustes aceitos e já levados para data-model, contrato e tasks**

- Faixas do construtor: `wide` ≥ 1280 e `medium` 896–1279, com `max-w-[96rem]`.
- Fundo do organizador: vale o tom de maior contraste, e o fundo é ignorado abaixo de 4,5:1.
- Cor principal do organizador só como preenchimento dentro da campanha.
- Sidebar, header e footer passam a `surface`, com barra âmbar no item ativo.

**Fora do escopo** (registrado):

- aviso sobre cores inline escuras no editor rico;
- logo em SVG.

## T032: layout do construtor depois da mudança (`layout6.cjs`, imagem do frontend reconstruída)

Foram medidos 7 passos × criação/edição × 9 larguras, mais o zoom de 200%.

| Medida | Antes | Depois |
|---|---|---|
| Falhas totais | 14 | **0** |
| Rolagem horizontal da página | nenhuma | nenhuma |
| Formulário a 1366 px (faixa `medium`) | 518 px | **721 px** |
| Formulário a 1600 px (faixa `wide`) | — | 625 px |
| Rótulos de passo a 1366 px | até 3 linhas | 1 linha (stepper horizontal). O script conta 2 porque soma o selo |
| Zoom 200% | sem estouro | sem estouro |

## T033: axe (WCAG 2.1 A/AA), `run6.cjs`, a 375 e a 1280 px

Telas auditadas:

- `/`, login, cadastro e recuperação;
- `/widget/demo`;
- `/admin/dashboard`, detalhe da campanha e 404;
- `/c/demo` anônimo e inscrito;
- `/campaigns`;
- o construtor: básicas, métodos (vazio e com 1 item), modal do catálogo e modal de preview;
- a edição do demo nos passos de métodos, login, configurações e revisar.

**Total: 0 violações.**

Também foi auditada uma campanha com fundo claro do organizador. O `theme_bg_color` do demo foi
trocado para `#f5f0e6` por um instante e depois voltou a `NULL`. O resultado foi `data-tone=light` e
**0 violações** a 375 e a 1280 px.

## T034: conferência visual

Os screenshots ficam no scratchpad da sessão:

- `s6-home.png`
- `s6-login.png`
- `s6-campaigns.png`
- `s6-builder-1366.png`
- `s6-builder-1920.png`
- `s6-builder-375.png`
- `s6-public-375.png`
- `s6-public-light-375.png`

O que se vê neles:

- a logo aparece no topo, na sidebar, no "feito com" e no hero da campanha sem foto;
- o tema escuro não deixa trecho claro herdado, exceto a área da campanha de fundo claro, como
  esperado;
- a campanha de fundo claro usa a logo de escrita escura.

## T035: cores hex em `.tsx` (SC-002)

`grep -rlnE "#[0-9a-fA-F]{6}" frontend/src --include=*.tsx` encontra só
`Components/ui/ColorInput.tsx` e `test/campaignPreview.test.tsx`. ✓

## T038: conferência final

| Verificação | Antes (T001) | Depois |
|---|---|---|
| `npm test` | 13 arquivos / 186 testes | **16 arquivos / 227 testes** |
| `npm run build` | OK | OK |
| `dotnet test` | 209 aprovados / 1 ignorado | 209 aprovados / 1 ignorado (sem mudança no backend) |
