# Research: Layout compacto da página da campanha

Nenhum item ficou como NEEDS CLARIFICATION: as decisões de produto (D1–D7) foram aprovadas e o
design fixa as medidas. Abaixo, as decisões técnicas.

## R1. Arranjo por largura do contêiner, não da viewport

- **Decision**: `CampaignPageView` vira `@container/page`; classes `@4xl/page:` (56rem = 896 px) e
  `@5xl/page:` (64rem = 1024 px) do Tailwind 4. Quando o JS precisa da banda (limites de prêmios e
  ranking, barra do celular), usa `useContainerWidth` com uma função `getPageBand(width)` (valor
  inicial `compact`).
- **Rationale**: o mesmo componente roda no preview de 375 px lógicos dentro do construtor; breakpoints
  de viewport quebrariam o preview. Já é a regra do projeto (`entry-methods.md` §4.1).
- **Alternatives**: `sm:/lg:` (quebra o preview); só CSS para limites "3 / 5" (impossível esconder
  itens por contagem com acessibilidade correta sem duplicar DOM).

## R2. Ordem do DOM única

- **Decision**: grid com 3 filhos (hero `col-span-2`, coluna principal, `aside`); nada de `order` nem
  `row-span`.
- **Rationale**: WCAG 1.3.2 / 2.4.3; evita buraco entre inscrição e tarefas quando a lateral é alta.

## R3. Tarefa compacta = densidade do `EntryMethodCard`

- **Decision**: prop `density?: 'compact' | 'comfortable'` (padrão `comfortable` para widget e testes
  atuais), com `expanded` e `onToggle` controlados pelo pai. No `compact`, o cabeçalho é um `h3` com
  `button` de disclosure (`aria-expanded`, `aria-controls`); o corpo atual (formulários, recaps,
  mensagens `aria-live`) vira o painel com `hidden` quando fechado. Tipos de link disponíveis para
  inscritos mostram a ação na linha (elemento irmão do botão, nunca aninhado). Visitante: linha sem
  disclosure nem ação.
- **Rationale**: reaproveita toda a lógica de tarefas (feature 005–011) sem duplicar; o estado digitado
  sobrevive porque os formulários ficam montados (só `hidden`).
- **Alternatives**: componente novo de linha (duplicaria regras de estado); desmontar o corpo fechado
  (perderia o que foi digitado — viola FR-009).

## R4. Acordeão controlado pela lista

- **Decision**: `TaskList` guarda `openEntryId: number | null`. Abre automaticamente: tarefa com erro
  de envio recém-chegado (o card avisa via `onRequestOpen`) e a alvo de "Próxima tarefa". Nada abre no
  carregamento.
- **Rationale**: "uma por vez" (FR-009/010) exige estado no pai.

## R5. Grupo "Concluídas (N)" e "Ver todas"

- **Decision**: inscrito: concluídas não diárias ≥ 3 vão para um `<details>`-like controlado
  (`button aria-expanded` + lista `hidden`) no fim. Visitante: 4 primeiras + botão "Ver todas as N
  tarefas" que remove `hidden` dos itens restantes e mantém o foco no botão (que vira "Ver menos").
  Tudo concluído: lista inteira atrás de "Ver tarefas concluídas (N)".
- **Rationale**: D2/D7; itens ocultos com `hidden` ficam fora da árvore de acessibilidade.

## R6. Descrição com "Ver mais"

- **Decision**: hook `useLineClamp(ref)` mede `scrollHeight > clientHeight` com `ResizeObserver`;
  botão só aparece quando há corte. `whitespace-pre-line` preserva quebras.
- **Alternatives**: contar caracteres (errado com larguras diferentes).

## R7. Barra do celular

- **Decision**: último filho do grid, `sticky bottom-0`, `@4xl/page:hidden`; visível só quando o
  cartão de inscrição/progresso está acima da tela (`IntersectionObserver`: `!isIntersecting &&
  boundingClientRect.top < 0`); oculta com `hidden`. "Participar agora" foca o primeiro campo do
  formulário; "Próxima tarefa" escolhe a primeira disponível (obrigatória primeiro), abre via R4,
  rola (`behavior: 'auto'` com `prefers-reduced-motion`) e foca o botão do cabeçalho. No preview
  (`mode="preview"`) não observa nada e não aparece (o conteúdo é `inert`).
- **Rationale**: `fixed` sairia do contêiner do preview; `sticky` funciona dentro do `overflow-y-auto`.

## R8. Vídeo em janela

- **Decision**: botão "Assistir ao vídeo" abre `Components/ui/Modal`; o `iframe` só é montado com a
  janela aberta.
- **Rationale**: D4; economiza 300–400 px e o carregamento do YouTube.

## R9. Limites por banda (prêmios 3/5, ranking 3/5)

- **Decision**: limite calculado pela banda de R1; "Ver todos" expande no lugar. `PrizeCard` continua
  existindo para outros usos (widget); a página usa `PrizeListItem` (descrição `line-clamp-1` com
  `title` = texto completo, D5).

## R10. Validação

- **Decision**: testes Vitest para comportamento (acordeão, limites, barra, estados, i18n); medidas de
  altura, acima da dobra, rolagem horizontal e axe com puppeteer na stack Docker local, recriando a
  campanha de 9 tarefas e 5 prêmios pela API (roteiro em quickstart.md).
