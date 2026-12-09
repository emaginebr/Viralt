# Quickstart: validar o layout compacto da página da campanha

Pré-requisitos: stack local no Docker (WSL2) com o frontend reconstruído
(`docker compose up -d --build viralt-app` em `/mnt/c/repos/Viralt`), API em `http://127.0.0.1:5000`,
app em `http://localhost:3000`, conta `demo@viralt.local` / `Demo1234!`. Scripts node com
puppeteer-core + axe-core no scratchpad (nunca python).

## 1. Campanhas de medição

- `demo` (3 tarefas, 2 prêmios, ranking 10).
- Campanha rica (9 tarefas, 5 prêmios, descrição de 5 linhas, regulamento): reutilizar `layout12`
  (id 48) se existir; senão recriar pela API com os mesmos tipos de tarefa (site obrigatório,
  Facebook, YouTube, perfil do Instagram, diária, pergunta, código secreto, indicação, TikTok).

## 2. Altura (`document.documentElement.scrollHeight`)

| Cenário | 375 × 812 | 1440 × 900 |
|---|---|---|
| rica, visitante | ≤ 2450 | ≤ 1600 |
| rica, inscrito, linhas fechadas | ≤ 2450 | ≤ 1650 |
| demo, visitante | ≤ 2000 | ≤ 1300 |

## 3. Acima da dobra

- 375 × 812 e 1440 × 900: o botão "Participar agora" tem `getBoundingClientRect().bottom` ≤ altura da
  viewport no carregamento.
- 1440 × 900: o 1º prêmio também.

## 4. Rolagem horizontal

`scrollWidth <= clientWidth` a 320, 375, 768, 1024, 1280, 1440, 1920 e no preview do construtor
(painel e modal "Ver preview").

## 5. Acessibilidade

axe (`wcag2a`, `wcag2aa`, `wcag21a`, `wcag21aa`) 0 violações a 375 e 1440 nos estados visitante,
inscrito, tudo concluído e encerrada; tons claro e escuro (`themeBgColor` escuro); imagem de fundo
Cobrir e Mosaico.

## 6. Comportamento

1. Visitante: 4 tarefas + "Ver todas as 9 tarefas"; descrição com "Ver mais"; teaser "1º prêmio"
   leva ao foco em `#prizes` (celular); "Assistir ao vídeo" abre a janela e `Esc` fecha.
2. Celular: rolar além da inscrição → barra "Participar agora" → foca o primeiro campo.
3. Inscrever-se → foco em "Você está participando!"; nenhuma tarefa aberta.
4. Tarefa de link: botão da linha abre o link e credita (pontos sobem).
5. Pergunta: abrir, digitar, abrir outra, voltar → texto preservado; resposta errada abre/mostra o
   erro.
6. "Próxima tarefa" (barra) abre a próxima disponível (obrigatória primeiro) e foca o cabeçalho.
7. Concluir 3 tarefas não diárias → grupo "Concluídas (3)" recolhido no fim.
8. Concluir tudo → "Você concluiu todas as tarefas!", barra some.
9. Encerrar a campanha (`endTime` no passado) → "Inscrições encerradas", sem tarefas para visitante.
10. Construtor: preview mostra o arranjo de celular, sem rolagem horizontal.

## 7. Testes automatizados

```
cd frontend && npm test && npm run build
```
