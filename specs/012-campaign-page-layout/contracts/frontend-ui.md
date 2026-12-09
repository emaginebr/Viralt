# Contract: componentes da página da campanha (frontend)

Medidas, classes e textos: `docs/design/campaign-page-layout.md` (§ citados). Aqui ficam as
interfaces e o comportamento que os testes verificam.

## 1. `PublicCampaignPage`

- Header, `main` e rodapé: `max-w-6xl` + `px-4 sm:px-6` (era `max-w-xl px-4`). Resto igual.

## 2. `CampaignPageView` (§4, §7)

- Raiz `@container/page`; grid com exatamente 3 filhos de layout + barra: hero (`col-span-2` no
  split), coluna principal, `<aside aria-label="{public.aside_label}">`, barra (§6.8).
- Ordem do DOM fixa: hero → inscrição/progresso → tarefas → prêmios → ranking → regulamento → barra.
- Props existentes mantidas (nenhuma quebra para `PublicCampaignPage` e `CampaignPreview`).
- `mode="preview"`: banda sempre `compact`, barra não renderiza, nenhuma observação/rolagem.

## 3. `CampaignHero` (§6.1, §6.2, §9.1)

- `h1` com o título; descrição `line-clamp-3 whitespace-pre-line`; botão "Ver mais"/"Ver menos"
  (`aria-expanded`, `aria-controls`) só quando cortada.
- Banda `compact` e prêmios > 0: link `href="#prizes"` "1º prêmio: {nome}" + "e mais N prêmios";
  ativar move o foco para `#prizes` (`tabindex="-1"`).
- Vídeo: botão "Assistir ao vídeo" → `Modal` com `iframe` (montado só aberto).
- `CountdownTimer variant="compact"` com participantes; encerrada: "Encerrada em {data}"; agendada:
  "Começa em".

## 4. `ProgressCard` (§6.3)

- `h2` "Você está participando!" com `tabindex="-1"` (alvo de foco pós-inscrição, como hoje).
- Pontos; "{done} de {total} tarefas concluídas"; barra decorativa `aria-hidden`.
- Sem tarefa de indicação: botões "Copiar link" (mesmo `onCopyLink`), WhatsApp, E-mail.
- Tudo concluído: título "Você concluiu todas as tarefas!", linha da diária quando houver, botões de
  indicar sempre.

## 5. `TaskList` (§6.4, §9.3)

```ts
interface TaskListProps {
  entries: CampaignEntryInfo[];          // já filtradas/ordenadas como hoje
  registered: boolean;
  mode: CampaignPageViewMode;
  // repassa os callbacks atuais do EntryMethodCard
}
interface TaskListHandle { openNext(): void }  // usado pela barra ("Próxima tarefa")
```

- Cabeçalho `h2` "Ganhe mais pontos" + resumo (visitante: "{n} tarefas · inscreva-se para liberar"
  com link `#join`; inscrito: "{done} de {total} concluídas").
- Visitante: 4 itens visíveis + "Ver todas as {n} tarefas" (> 4); linhas sem ação e sem disclosure.
- Inscrito: acordeão de uma aberta; concluídas não diárias ≥ 3 no grupo recolhido "Concluídas (N)".
- Tudo concluído: lista inteira atrás de "Ver tarefas concluídas (N)".
- `openNext()`: primeira disponível (obrigatória primeiro) → abre se expansível → rola → foca o botão
  do cabeçalho (ou a ação da linha se não expansível).

## 6. `EntryMethodCard` (densidade)

```ts
interface EntryMethodCardProps {
  // ...props atuais
  density?: 'compact' | 'comfortable';   // padrão 'comfortable' (widget e testes atuais)
  expanded?: boolean;                    // compact: controlado pela TaskList
  onToggle?: () => void;
  onRequestOpen?: () => void;            // compact: chamado quando chega erro de envio
}
```

- `compact`: `<article aria-labelledby>`; `<h3>` com `button aria-expanded aria-controls` (expansível)
  ou `div` (não expansível); selos e estado na linha; ação de link na linha para tipos de link
  disponíveis (nome completo em `sr-only`, "(abre em nova aba)"); corpo atual em
  `<div id hidden={!expanded}>` (montado sempre).
- Bordas por estado (disponível / obrigatória pendente / concluída) do §6.4.
- `comfortable`: comportamento atual inalterado.

## 7. `PrizeListItem` (§6.5)

```ts
interface PrizeListItemProps { prize: PrizeInfo; position: number; highlight?: boolean }
```

- `<li>`: miniatura `size-14` (`alt=""`) ou troféu; "Nº prêmio"; `h3` nome `line-clamp-2`; detalhe
  `line-clamp-1` "{qtd} unidades · {descrição}" ou "Mínimo de N pontos"; `title` com a descrição
  completa. 1º com `highlight` (`brand-edge`).
- Seção `id="prizes" tabindex="-1"`, resumo "{prizes} prêmios · {units} unidades", limite 3/5 +
  "Ver todos os {n} prêmios"/"Ver menos".

## 8. `LeaderboardTable variant="compact"` (§6.6, §9.5)

- Lista `<ol>`; limite 3/5 + "Ver os {n} primeiros"; participante atual destacado com "(você)";
  fora do recorte: linha extra após "…" (`aria-hidden`).

## 9. `CampaignJoinForm` (§6.3)

- `@container/join`; campos em `grid @lg/join:grid-cols-2`; rodapé com botão e aviso de privacidade.
  Mesmos campos, validação e mensagens.

## 10. `StickyBar` (§6.8)

- `sticky bottom-0 z-10 @4xl/page:hidden`; `hidden` enquanto o cartão de inscrição/progresso está
  visível ou abaixo; não renderiza em preview, tudo concluído, encerrada, pausada, agendada.
- Visitante: botão "Participar agora" → foca o primeiro campo do formulário.
- Inscrito: `role="region" aria-label="Seu progresso"`, "{points} pt · {done} de {total} tarefas",
  barra decorativa, botão "Próxima tarefa" → `TaskList.openNext()`.

## 11. Regulamento (§6.7) e `ClosedNotice` (§7)

- Regulamento: linha única com `h2` e link "Ler regulamento" (nova aba, aviso `sr-only`).
- `ClosedNotice`: "Inscrições encerradas" + "Esta campanha terminou em {data}. Os ganhadores serão
  avisados por e-mail." ou "A participação está pausada no momento."; inscrito vê os pontos finais.

## 12. i18n

Chaves do §15 do design em pt, en e es (pt `_one` usa `{{count}}`).
