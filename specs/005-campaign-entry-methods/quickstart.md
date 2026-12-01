# Quickstart: validar a feature 005

O Docker só roda no WSL2. A partir do PowerShell, use `wsl.exe -d Ubuntu -- bash <script>`.

## 1. Ambiente

1. `docker compose up -d` com `JWT_SECRET` (≥ 32 bytes) e `DB_MIGRATE_ON_STARTUP=true`, para aplicar
   as migrations `AddUnlockAfterPoints` e `ClientEntriesOneToMany`.
2. Seed: `ASPNETCORE_ENVIRONMENT=Development dotnet run --project Viralt.API -- --seed`. Isso cria a
   conta `demo@viralt.local` / `Demo1234!` e a campanha `demo` com tarefas VisitPage.
3. Frontend: `cd frontend && npm run dev`.

## 2. Construtor (US1, US3, US4)

| Passo | Esperado |
|---|---|
| Nova campanha | 7 passos na ordem: Básicas, Métodos de pontuar, Prêmios, Login (opcional), Aparência (opcional), Configurações (opcional), Revisar |
| Em 1280 px, digitar o título | o preview à direita mostra o título em até 1 s |
| Em 375 px | botão "Ver preview" que abre em tela cheia; `Esc` fecha e o foco volta |
| Métodos de pontuar → Adicionar | modal com categorias; só "Visitar página" selecionável, as outras "Em breve" |
| Adicionar VisitPage sem URL | erro no campo e a campanha não publica |
| Obrigatória marcada | "Liberar após" desabilitado |
| Duas tarefas, A (3 pts) e B (liberar após 5) | aviso "nunca será liberada"; trocar B para liberar após 3 tira o aviso |
| Descer A | a ordem muda na lista e no preview |
| Clicar na tarefa dentro do preview | nada acontece (nenhuma requisição na aba Network) |
| Publicar sem tarefas | Revisar mostra a pendência e o botão fica desabilitado |
| Publicar com tarefas e reabrir em edição | todas as tarefas voltam com todos os campos (SC-005) |
| API: `POST api/Campaign/update` com `isPublished: true` numa campanha sem tarefas | `400` |
| API: `POST api/CampaignEntry/insert` com `entryType: 2` | `400` |

## 3. Participante (US2)

Use a campanha `demo` com: T1 obrigatória (2 pts), T2 diária (1 pt), T3 liberar após 4 (5 pts).

| Passo | Esperado |
|---|---|
| Sem inscrição, tocar em T1 | foco vai para o formulário de inscrição |
| Inscrito: T2 e T3 | "Conclua as tarefas obrigatórias primeiro" |
| Tocar em T1 | URL abre em nova aba, "+2 pontos" anunciado, total 2 |
| Tocar em T2 | total 3, T2 "Concluída hoje" |
| T3 | "Falta 1 ponto para liberar" (singular e plural via i18n) |
| `POST complete-entry` de T2 de novo (curl) | `sucesso: false, code: already_completed_today` |
| `POST complete-entry` de T3 (curl) | `code: locked` |
| `POST complete-entry` com `entryId` de outra campanha | `code: entry_not_found` |
| Segundo participante cumprindo T1 | sucesso (sem violação de PK) |
| Simular o dia seguinte (testes unitários com `FixedTimeProvider` e fuso `America/Sao_Paulo`, virando à meia-noite local) | T2 pode ser cumprida de novo |

## 4. Página pública e olho (US5)

- Na lista de campanhas, o olho abre `/c/demo` em nova aba.
- `/c/demo` a 375 px: sem rolagem horizontal, botões ≥ 44 px. A 1280 px: coluna centralizada.
- Harness axe da 004 (`npm run build && npm run preview`) em `/c/demo` (inscrito e não inscrito) e no
  construtor (passo Métodos de pontuar e preview aberto), a 375 e a 1280 px: 0 violações A/AA.

## 5. Testes automatizados

- `cd backend && dotnet test Viralt.Tests`:
  - `EntryCompletionServiceTests` (todas as regras e códigos da tabela do contrato, diária por fuso);
  - `CampaignEntryValidatorTests`;
  - publicação sem tarefas;
  - `ClientEntry` 1:N (dois participantes, diária repetida).
- `cd frontend && npm test`:
  - estado derivado das tarefas (`entryMethodState`);
  - mapeamento do formulário para o preview;
  - `publicService` com `unlockAfterPoints`;
  - rotas e textos nos 3 idiomas.
