# Contrato de UI (painel)

Design detalhado: `docs/design/campaign-detail.md` (ux-designer). Componentes de `Components/ui/`,
tokens do tema, i18n pt/en/es, WCAG AA.

## Lista de campanhas (`/campaigns`)

- Barra de filtros: busca | status | **marca** (`Select`: "Todas as marcas" + marcas da conta, com
  logo pequeno quando houver). Oculto quando a conta tem 0 marcas; exibido com 1+.
- Filtros na URL: `?q=&status=&brand=` (voltar da campanha preserva). "Limpar filtros" zera os três.
- Marca → recarrega a lista com `brandId` no servidor; busca/status continuam locais.
- Estado vazio com filtro de marca: "Nenhuma campanha desta marca." + limpar filtros.

## Página da campanha (`/campaigns/:id`)

Container query (como o construtor, `useContainerWidth`):

| Faixa | Layout |
|---|---|
| largo ≥ 1280 px | `grid-cols-[minmax(0,1fr)_399px]`: conteúdo à esquerda; prévia `CampaignPreview variant="wide"` à direita, `sticky top` |
| médio 896–1279 px | `grid-cols-[minmax(0,1fr)_301px]` com `variant="medium"` |
| estreito < 896 px | uma coluna; botão "Ver prévia" no cabeçalho (`variant="button"`, modal) |

Conteúdo (ordem): cabeçalho (título, status, slug, tipo, ações existentes) → números totais
(`StatCard` ×3) → **Cadastros por dia** → **Tarefas com mais retorno** → atalhos (`ActionCard` ×3)
→ código de incorporação.

### Cadastros por dia (`DailyBarChart`)

- Barras verticais, uma por dia; eixo X com datas curtas no idioma (`dd/MM`), rótulos espaçados
  quando há muitos dias; eixo Y com 3–5 marcas inteiras; rolagem horizontal acima de ~60 dias
  (barra mínima de 6 px), com o fim (dias mais recentes) visível ao abrir.
- Subtítulo: "{total} cadastros de {from} a {to} · fuso {timezone}" e destaque do melhor dia.
- Foco/hover na barra → tooltip "{data}: {n} cadastros"; barras focáveis por teclado (roving).
- Tabela equivalente (Data | Cadastros) acessível a leitor de tela e por "Ver como tabela".
- Estados: skeleton; vazio "Ainda não há cadastros" (com "A campanha começa em {data}" se futura);
  erro com "Tentar de novo" sem afetar o resto da página.

### Tarefas com mais retorno (`RankedBarList`)

- Uma linha por tarefa, ordenada: ícone do tipo + título (truncado, completo no `title`/tooltip),
  barra horizontal proporcional a `completions`, valor "{n} conclusões" e detalhe
  "{points} pontos · {participants} participantes".
- Tarefas com zero aparecem no fim, com barra vazia e texto "Nenhuma conclusão".
- Tabela equivalente (Tarefa | Conclusões | Pontos | Participantes).
- Estados: skeleton; vazio "Esta campanha ainda não tem tarefas"; erro como acima.

### Prévia

- Mesmo modelo e componente do construtor (`buildPreviewModel` + `CampaignPreview`), a partir da
  campanha salva (tarefas, prêmios, marca e perfis). Inerte, sem requisições.

## Logo

- Construtor (aparência e revisão), prévia, página pública, widget e confirmação de e-mail mostram o
  logo da **marca**; sem logo na marca → nenhum logo (o nome da marca continua no cabeçalho). O bloco
  de logo do construtor mostra o logo da marca com o link "Alterar na marca".
