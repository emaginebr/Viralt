# Quickstart: validar a feature 008

## 1. Ambiente

- Stack Docker (WSL2) com `docker compose up -d --build`. A migration `AddEntryEventDates` é
  aplicada com `DB_MIGRATE_ON_STARTUP=true`.
- Conta demo: `demo@viralt.local` / `Demo1234!`.

## 2. Construtor

| Passo | Esperado |
|---|---|
| "Escolher ação" e busca por "Instagram" | a ação está disponível, sem o selo "Em breve" |
| Contar as ações disponíveis no modal | 41 |
| Indicar amigos, Shopify, Pesquisa | "Em breve", não selecionáveis |
| Criar Código secreto sem código | erro no campo |
| Criar Pergunta, Carteira, Personalizada e Agenda | campos próprios; o resumo não mostra o código |

## 3. Participante (`/c/<slug>`)

| Passo | Esperado |
|---|---|
| Clicar em "Seguir no Instagram" | o link abre e os pontos são creditados |
| Código errado 5 vezes | `WRONG_CODE` 4 vezes e depois `TOO_MANY_ATTEMPTS` com o tempo |
| Código certo (outra tarefa ou depois de 10 minutos) | pontos creditados |
| Pergunta vazia e depois "Morango" | recusa e depois pontos |
| Carteira "abc" e depois um endereço válido | `INVALID_WALLET` e depois pontos |
| Agenda, "Baixar .ics" | o arquivo abre na agenda; pontos creditados |
| Ver o código-fonte e as respostas do GraphQL | o código secreto não aparece |

## 4. Organizador

Em `/campaigns/<id>/participants`, a coluna "Respostas" abre o modal com a pergunta, a carteira e o
código acertado de cada participante. Uma resposta com `<script>` aparece como texto.

## 5. Acessibilidade e automatizados

- axe com 0 violações no modal "Escolher ação", na página pública com os cartões novos e no modal de
  respostas, a 375 e a 1280 px.
- `dotnet test`, `npm test` e `npm run build`.
