# Contrato de interface: feature 010

## Design (ux-designer) — gate antes do react-developer e da versão final dos modelos

| Item | Entrega |
|---|---|
| D1 | Layout de e-mail (HTML de tabela, CSS inline, 600 px, modo claro, logo, botão CTA com link em texto ao lado, rodapé) e os 8 modelos em pt (textos finais), com en e es; mockups em `docs/design/email/` |
| D2 | Cartões públicos: Confirmar e-mail (enviar link, "enviamos um link para …", reenviar com contagem, sem e-mail, concluída) e Convidar amigos por e-mail (campo para até 5 e-mails, resultado por e-mail, lista mascarada, contador de pontos e limite) |
| D3 | Páginas de confirmação: `/c/:slug/confirm-email` e `/account/confirm-email` (carregando, sucesso com pontos, vencido/usado/inválido com "pedir novo link") |
| D4 | Aviso no painel "Confirme seu e-mail" com reenviar; aviso público "Confirme seu e-mail para começar a ganhar pontos" na campanha que exige verificação |

## Catálogo e construtor

- `entryActionCatalog.ts`: tipos 50 (`confirmEmail`) e 51 (`emailInvite`), `ENABLED_TYPES` = 49;
  ambos em `ONCE_ONLY_KINDS`; 51 sem Obrigatória.
- `EntryKindFields`: 51 → "Convites que pontuam" (1–20, opcional); 50 → sem campo, só a explicação.
- Seletor: "Já adicionada" para segunda tarefa 50 ou 51.

## Página pública

- `register` envia `language` (idioma ativo do i18next).
- `myParticipant.emailVerified` carregado junto de `myEntries`.
- Campanha com verificação exigida e participante não confirmado: aviso fixo no topo das tarefas com
  "Reenviar link"; cartões em estado `waitingEmail` (botão desabilitado com o motivo).
- Cartão 50: estados `available` (Enviar link), `sent` (reenviar após 60 s, contagem anunciada
  educadamente), `done`, `noEmail`.
- Cartão 51: formulário com até 5 campos de e-mail (adicionar/remover), resultado por e-mail em lista
  com ícone e texto, lista "Convites enviados" (mascarada, "inscreveu-se"), pontos ganhos e limite.
- Rota `/c/:slug/confirm-email?code=` chama `confirm-email` e mostra o resultado; botão "Voltar para a
  campanha".

## Painel

- `AuthContext` guarda `emailConfirmed`; aviso no layout do painel enquanto falso, com "Reenviar
  e-mail de confirmação" (429 → mensagem com o tempo).
- Rota `/account/confirm-email?code=` (pública) chama `api/auth/confirm-email`; logado, atualiza o
  estado e some o aviso.
- Editar conta: trocar o e-mail mostra "Enviamos um link para o novo e-mail".

## i18n

Textos novos em pt, en e es; erros em `entryMethod.errors.<code>` e `auth.errors.<code>`.

## Testes Vitest

Catálogo (49 disponíveis), cartões 50 e 51 (estados, resultado por e-mail), páginas de confirmação
(sucesso, vencido), aviso do painel e reenvio, envio de `language` no cadastro.
