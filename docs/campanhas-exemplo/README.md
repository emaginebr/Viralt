# Campanhas de exemplo

> Índice dos materiais de duas campanhas de **teste** (dados fictícios) do Viralt, a serem criadas pelo servidor MCP depois de revisadas e aprovadas.

**Created:** 2026-12-10
**Last Updated:** 2026-12-10

---

## Arquivos

| Arquivo | Conteúdo |
|---|---|
| [`avabot.md`](avabot.md) | Especificação da campanha do **AvaBot** (agentes de chatbot com IA): dados, visual, 9 tarefas, 3 prêmios, roteiro MCP e checklist |
| [`pontua.md`](pontua.md) | Especificação da campanha do **Pontua** (ponto eletrônico mobile-first para PMEs): dados, visual, 9 tarefas, 3 prêmios, roteiro MCP e checklist |
| [`paletas.md`](paletas.md) | Paletas de cores (recomendada + 2 alternativas por produto), contrastes, modo de fundo e overlay |
| [`avabot/`](avabot/) | `logo.png`, `logo-claro.png`, `mascote.png`, `fundo-1.png`, `fundo-2.png`, `topo.png` |
| [`pontua/`](pontua/) | `logo.png`, `simbolo.png`, `fundo-1.png`, `fundo-2.png`, `topo.png` |

## Fluxo

1. Revisar `avabot.md` e `pontua.md` e marcar o checklist da seção 8 de cada um.
2. Com a aprovação, o assistente executa o roteiro da seção 7 (uploads, `campaign_create`,
   `entry_create`, `prize_create`) e deixa a campanha como **rascunho**. A conta dona do token
   precisa estar com o e-mail confirmado; senão `campaign_create` falha com `EMAIL_NOT_CONFIRMED`
   (veja [`../MCP.pt-BR.md`](../MCP.pt-BR.md#erros)).
3. A publicação (`campaign_set_published`) só acontece depois de uma segunda aprovação, com o
   preview conferido.

Referências: [`../METODOS_DE_PONTUAR.pt-BR.md`](../METODOS_DE_PONTUAR.pt-BR.md),
[`../IMAGENS.pt-BR.md`](../IMAGENS.pt-BR.md), [`../MCP.pt-BR.md`](../MCP.pt-BR.md) e o contrato
[`specs/013-mcp-server/contracts/mcp-tools.md`](../../specs/013-mcp-server/contracts/mcp-tools.md).
