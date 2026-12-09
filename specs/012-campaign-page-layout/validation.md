# Validação: layout compacto da página da campanha

## T001 Baseline (layout antigo, 2026-12-09)

Medido com puppeteer na stack local (`document.documentElement.scrollHeight`), mesmas campanhas usadas
pelo ux-designer: `demo` (3 tarefas, 2 prêmios, ranking 10) e `layout12` (id 48: 9 tarefas, 5 prêmios,
descrição de 5 linhas, regulamento).

| Campanha | Viewport | Visitante | Inscrito |
|---|---|---|---|
| `demo` | 375 × 812 | 3325 | 3446 |
| `demo` | 1440 × 900 | 3293 | 3414 |
| `layout12` | 375 × 812 | 5215 | 5051 |
| `layout12` | 1440 × 900 | 5031 | 4895 |

A 375 px, o botão "Participar agora" fica em ≈ 1130 px e a primeira tarefa em ≈ 1250 px.

## T032 Testes e build

- `npm test`: 46 arquivos, 635 testes aprovados; `npm run build` ok.

## T033 Medidas no Docker (layout novo, 2026-12-09)

| Campanha | Viewport | Visitante | Inscrito | Meta | Botão "Participar agora" (base) | 1º prêmio (base) |
|---|---|---|---|---|---|---|
| `layout12` | 375 × 812 | **2149** (−59 %) | **2352** (−53 %) | ≤ 2450 / ≤ 2450 ✅ | 800 ✅ | 1447 |
| `layout12` | 1440 × 900 | **1333** (−74 %) | **1468** (−70 %) | ≤ 1600 / ≤ 1650 ✅ | 638 ✅ | 489 ✅ |
| `demo` | 375 × 812 | **1715** (−48 %) | **1788** | ≤ 2000 ✅ | 690 ✅ | — |
| `demo` | 1440 × 900 | **1094** (−67 %) | **1107** | ≤ 1300 ✅ | 571 ✅ | 482 ✅ |

Primeira medição ficou fora a 375 px (botão em 890 px, inscrito 2588 px): linhas de tarefa com 98 px
(texto de bloqueio no visitante, selos de 24 px, CTA longo na linha), aviso de obrigatórias grande e
hero alto. Corrigido pelo react-developer; segunda medição acima.

- Rolagem horizontal: nenhuma a 320, 375, 768, 1024, 1280, 1440 e 1920 px; preview do construtor
  (painel 1440 e modal "Ver preview" a 375): sem rolagem, sem barra, sem `iframe`.
- Fluxos (campanha `flow33117`, id 49, e `layout12`):
  - visitante: "Ver mais" funciona; a barra aparece só depois de rolar além da inscrição; "Participar
    agora" da barra foca `#join-name`;
  - inscrito: nenhuma tarefa aberta no carregamento; a ação da linha "Visitar" abre o link e credita
    (0 → 2 pontos); "Próxima tarefa" vai para a obrigatória e foca a ação da linha;
  - tudo concluído: "Você concluiu todas as tarefas!", lista atrás de "Ver tarefas concluídas", sem barra;
  - encerrada: "Inscrições encerradas", nenhuma tarefa visível para visitante nem inscrito.

## T034 Acessibilidade (axe A/AA)

0 violações em todos os cenários: `layout12` e `demo` visitante/inscrito a 375 e 1440 (tom claro,
`demo` com fundo Cobrir); `flow` inscrito a 375; tudo concluído a 375; tom escuro + fundo Mosaico a 375
e 1440 (visitante e tudo concluído); encerrada a 375 e 1440 (visitante e inscrito).
