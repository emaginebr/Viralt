# Métodos de pontuar

> Como funcionam as tarefas que dão pontos ao participante: campos, regras do servidor, ações de link, perfil da marca × link de conteúdo, com resposta, do nível 3 (indicação, moderação de envios, pesquisa, newsletter e fidelidade) de e-mail (confirmar e-mail e convidar amigos por e-mail) e do Instagram ("Abrir no Instagram" + "Já fiz"), mapa de complexidade do catálogo, respostas e envios para o organizador, fluxo de criação em 7 passos e preview.

**Created:** 2026-12-01
**Last Updated:** 2026-12-10

---

## Sumário

1. [Conceito](#conceito)
2. [Mapa de complexidade](#mapa-de-complexidade)
3. [Campos de um método de pontuar](#campos-de-um-método-de-pontuar)
4. [Ações de link](#ações-de-link)
5. [Perfil da marca × link de conteúdo](#perfil-da-marca--link-de-conteúdo)
6. [Ações com resposta](#ações-com-resposta)
7. [Ações do nível 3](#ações-do-nível-3)
8. [Ações de e-mail](#ações-de-e-mail)
9. [Ações do Instagram](#ações-do-instagram)
10. [Regras de cumprimento](#regras-de-cumprimento)
11. [Segurança do código secreto](#segurança-do-código-secreto)
12. [Respostas para o organizador](#respostas-para-o-organizador)
13. [Publicação exige ao menos uma tarefa](#publicação-exige-ao-menos-uma-tarefa)
14. [Catálogo de ações](#catálogo-de-ações)
15. [Como habilitar uma ação nova](#como-habilitar-uma-ação-nova)
16. [Fluxo de criação em 7 passos](#fluxo-de-criação-em-7-passos)
17. [Preview da página da campanha](#preview-da-página-da-campanha)
18. [Referência para desenvolvimento](#referência-para-desenvolvimento)

---

## Conceito

Numa campanha Viralt, o **participante ganha pontos cumprindo tarefas** definidas pelo organizador: visitar uma página, seguir um perfil, responder a uma pergunta, digitar um código, indicar amigos, enviar um comprovante etc. Cada tarefa é um **método de pontuar** (no SweepWidget, *entry method*). Ela diz o que o participante precisa fazer e quantos pontos ele ganha ao fazer.

**Pontos e entradas são a mesma unidade.** Cada ponto vale uma entrada no sorteio e soma no ranking. Quanto mais pontos, mais chances no sorteio ou melhor posição no ranking, conforme o tipo da campanha.

O catálogo tem 57 ações. Desde a feature 011, **55 estão disponíveis**:

- **35 ações de link** (incluindo Visitar página): o organizador informa um link, o participante abre e ganha os pontos. Veja [Ações de link](#ações-de-link).
- **5 ações com resposta**: Ação personalizada, Pergunta bônus, Código secreto, Carteira de criptomoedas e Adicionar à agenda. Veja [Ações com resposta](#ações-com-resposta).
- **6 ações do nível 3**: Indicar amigos, Assinar a newsletter, Enviar arquivo, Compra manual, Pesquisa e Bônus de fidelidade. Veja [Ações do nível 3](#ações-do-nível-3).
- **2 ações de e-mail** (feature 010, também do nível 3): Confirmar e-mail e Convidar amigos por e-mail. Veja [Ações de e-mail](#ações-de-e-mail) e [`EMAILS.pt-BR.md`](EMAILS.pt-BR.md).
- **7 ações do Instagram** (feature 011): Seguir perfil (o antigo "Seguir no Instagram", tipo 2), Visitar perfil, Curtir publicação, Comentar em publicação, Marcar amigos, Compartilhar publicação e Publicar post, cada uma com frequência própria. Todas são cumpridas do mesmo jeito: "Abrir no Instagram" e depois "Já fiz", com os pontos na hora. Veja [Ações do Instagram](#ações-do-instagram).

As outras 2 (Compra na Shopify e Compra no WooCommerce) continuam com o selo "Em breve" e são recusadas pelo servidor. A estrutura comum (campos e regras de cumprimento) vale para todas as ações e não muda quando uma ação nova é liberada.

---

## Mapa de complexidade

As 57 ações estão classificadas em 4 níveis, mais o grupo do Instagram, que usa o mecanismo de honra do nível 1 com campos próprios. O mapa é a referência das próximas liberações.

| Nível | Critério | Ações | Status |
|---|---|---|---|
| **1. Link (honra)** | Mesmo mecanismo de Visitar página: o organizador informa um link e o participante abre. Muda só o nome, o ícone, o texto do botão e o texto padrão | Visitar página (1), Facebook (9), YouTube (10), TikTok (11), X (12), Pinterest (13), Threads (17), Twitch (18), LinkedIn (19), Telegram (20), Comentar no blog (21), Discord (23), Baixar o app (24), Deixar avaliação (25), Bluesky (26), Kick (27), Reddit (28), Spotify (29), SoundCloud (30), Tumblr (31), Medium (32), Etsy (33), Eventbrite (34), Feed RSS (35), Patreon (36), Steam (37), Snapchat (38), eBay (39), Podcast (40), Bandcamp (41), Substack (42), Financiamento coletivo (43), Product Hunt (44), Vimeo (45), Goodreads (48) | **Disponível** (35) |
| **2. Resposta do participante** | Sem integração externa: o participante digita algo e o sistema confere ou guarda | Ação personalizada (6), Pergunta bônus (7), Código secreto (8), Carteira de criptomoedas (22), Adicionar à agenda (49) | **Disponível** (5) |
| **3. Fluxo próprio, sem integração** | Depende de moderação do organizador ou de uma regra nova de pontos, sem serviço de terceiros | Indicar amigos (3), Assinar a newsletter (4), Enviar arquivo (5), Compra manual (16), Pesquisa (46), Bônus de fidelidade (47), Confirmar e-mail (50), Convidar amigos por e-mail (51) | **Disponível** (8: 6 da feature 009 e 2 da feature 010, que usam o envio de e-mail já integrado) |
| **Instagram (1)** | Sem integração: honra, como no nível 1 ("Abrir no Instagram" + "Já fiz"), com alvo normalizado (perfil ou publicação) e campos próprios por ação | Seguir perfil (2), Visitar perfil (52), Curtir publicação (53), Comentar em publicação (54), Marcar amigos (55), Compartilhar publicação (56), Publicar post (57) | **Disponível** (7, feature 011) |
| **4. Integração externa** | Exige API de terceiros, OAuth ou webhook | Compra na Shopify (14), Compra no WooCommerce (15), a verificação automática do Instagram (conta profissional do organizador conectada, sujeita à revisão da Meta) e a verificação real de seguir nas demais redes (versões "verificadas" do nível 1), além da integração da newsletter com serviços de e-mail marketing | Em breve |

As ações do nível 4 aparecem no construtor com o selo "Em breve", não podem ser selecionadas e são recusadas pelo servidor: `400` no `insert`/`update` (`entryType: tipo de ação indisponível`) e `entry_type_unavailable` no `complete-entry`.

```mermaid
flowchart LR
    n1["Nível 1: Link (honra)<br/>35 ações"]:::ok
    n2["Nível 2: Resposta do participante<br/>5 ações"]:::ok
    n3["Nível 3: Fluxo próprio<br/>8 ações"]:::ok
    ig["Instagram: honra (Abrir + Já fiz)<br/>7 ações"]:::ok
    n4["Nível 4: Integração externa<br/>2 ações + verificação de redes"]:::soon
    n1 --> n2 --> n3 --> n4
    n1 -. mesmo mecanismo .-> ig
    ig -. verificação automática (futuro) .-> n4
    classDef ok fill:#1f6f43,stroke:#2e9e60,color:#ffffff
    classDef soon fill:#4a4458,stroke:#6b6480,color:#ffffff
```

---

## Campos de um método de pontuar

### Campos comuns (todas as ações)

| Campo no construtor | Campo na API (`CampaignEntryDefinitionInfo`) | Coluna (`campaign_entries`) | Regra |
|---|---|---|---|
| **Rótulo** | `title` | `title` | Texto exibido ao participante. Obrigatório, até 300 caracteres. Vem preenchido com o texto padrão da ação (`entryActions.<key>.defaultLabel`, por exemplo "Siga-nos no Instagram") |
| **Pontos** | `entries` | `entries` | Inteiro ≥ 1. Padrão 1 |
| **Diária** | `daily` | `daily` | Se marcada, pode ser cumprida uma vez por dia. Se não, uma vez só. **Proibida** para Indicar amigos (3), Newsletter (4), Bônus de fidelidade (47), Confirmar e-mail (50) e Convidar amigos por e-mail (51): o checkbox fica desabilitado. Também proibida para Seguir perfil (2), Curtir publicação (53), Comentar em publicação (54) e Marcar amigos (55): nessas, a opção nem aparece (o formulário mostra "Uma vez por participante") |
| **Obrigatória** | `mandatory` | `mandatory` | O participante precisa cumpri-la antes das outras. **Proibida** para Indicar amigos (3) e Convidar amigos por e-mail (51). As ações do Instagram podem ser obrigatórias |
| **Liberar após N pontos** | `unlockAfterPoints` | `unlock_after_points` | Inteiro ≥ 0. `0` = liberada desde o início. Precisa ser `0` se a tarefa for obrigatória |

A **ordem** das tarefas (`sortOrder`, definida pelos botões Subir e Descer e gravada com `POST api/CampaignEntry/reorder`) é a mesma na página pública e no preview.

### Campos próprios por tipo

Os campos próprios reaproveitam colunas que já existiam em `campaign_entries` sempre que possível. Colunas novas:

- feature 008 (migration `AddEntryEventDates`): `event_start_at` e `event_end_at`;
- feature 009 (migration `AddLevel3EntryMethods`): `referral_limit`, `min_previous_campaigns` e `survey_data` (`jsonb`);
- feature 011 (migration `InstagramEntryMethods`): `min_mentions`. A coluna `require_verification` (que já existia) fica sempre `false` nas ações do Instagram;
- feature 014 (migration `Brands`): `use_brand_profile` (`boolean`, padrão `false`).

| Tipo | Campo no construtor | API | Coluna | Regra |
|---|---|---|---|---|
| Tipos com rede, 1 Visitar página, 2 e 52 | Destino da tarefa: "Perfil da marca" / "Site da marca" × "Link de conteúdo" | `useBrandProfile` | `use_brand_profile` | Feature 014. `true` = o alvo é o perfil da marca na rede do tipo (ou o site da marca, no tipo 1), resolvido na leitura, com `target_url` nulo. Forçado `true` em 2 e 52; `false` nos tipos que não podem usar perfil. Veja [Perfil da marca × link de conteúdo](#perfil-da-marca--link-de-conteúdo) |
| Link (35 tipos) | Link | `targetUrl` | `target_url` | Obrigatório quando não usa o perfil da marca: absoluto, `http`/`https`, até 500 caracteres, **e pertencente à marca da campanha** (`URL_NOT_FROM_BRAND`) |
| 3 Indicar amigos | Limite de indicações | `referralLimit` | `referral_limit` | Opcional, de 1 a 1000. Vazio (`null`) = sem limite. Só uma tarefa de indicação por campanha |
| 4 Assinar a newsletter | Texto de consentimento | `entryLabel` | `entry_label` | Obrigatório, até 300 caracteres (por exemplo "Quero receber novidades da Loja X por e-mail") |
| 5 Enviar arquivo | O que enviar | `instructions` | `instructions` | Obrigatório, até 500 caracteres |
| 6 Ação personalizada | Instrução | `instructions` | `instructions` | Obrigatória, até 500 caracteres |
| 6 Ação personalizada | Link | `targetUrl` | `target_url` | Opcional. Se informado, absoluto, `http`/`https`, até 500 |
| 7 Pergunta bônus | Pergunta | `entryLabel` | `entry_label` | Obrigatória, até 300 caracteres |
| 8 Código secreto | Código | `entryValue` | `entry_value` | Obrigatório, até 100 caracteres, sem espaço no início nem no fim. **Privado** (veja [Segurança do código secreto](#segurança-do-código-secreto)) |
| 8 Código secreto | Dica | `instructions` | `instructions` | Opcional, até 500 caracteres |
| 16 Compra manual | Instruções | `instructions` | `instructions` | Opcional, até 500 caracteres (como comprovar a compra) |
| 16 Compra manual | Rótulo do número do pedido | `entryLabel` | `entry_label` | Opcional, até 300 caracteres. Vazio = o cartão não pede número do pedido |
| 22 Carteira de criptomoedas | Rede (ex.: Ethereum, Bitcoin) | `entryLabel` | `entry_label` | Opcional, só como rótulo, até 60 caracteres |
| 46 Pesquisa | Introdução | `instructions` | `instructions` | Opcional, até 500 caracteres |
| 46 Pesquisa | Perguntas | `survey` | `survey_data` (`jsonb`) | De 1 a 10 perguntas (veja abaixo) |
| 47 Bônus de fidelidade | Mínimo de campanhas anteriores | `minPreviousCampaigns` | `min_previous_campaigns` | De 1 a 10. Vazio (`null`) vira 1 ao salvar |
| 49 Adicionar à agenda | Título do evento | `entryLabel` | `entry_label` | Opcional, até 300 caracteres. Sem título, vale o título da campanha |
| 49 Adicionar à agenda | Início do evento | `eventStartAt` | `event_start_at` | Opcional (`timestamp without time zone`, UTC) |
| 49 Adicionar à agenda | Fim do evento | `eventEndAt` | `event_end_at` | Opcional. Se houver início e fim, o fim precisa ser igual ou posterior ao início. **Sem fim, a campanha precisa ter data de término** |
| 50 Confirmar e-mail | — | — | — | Sem campo próprio: o construtor mostra só a explicação. Só uma por campanha |
| 51 Convidar amigos por e-mail | Convites que pontuam | `referralLimit` | `referral_limit` | Opcional, de 1 a 20. Vazio (`null`) = 20. Só uma por campanha |
| 2 Seguir perfil, 52 Visitar perfil | Perfil | `targetUrl` | `target_url` | Numa campanha com marca, **sempre o perfil de Instagram da marca** (`useBrandProfile` forçado, `targetUrl` ignorado; marca sem Instagram → `BRAND_PROFILE_MISSING`). Só em campanhas legadas sem marca: obrigatório, `@usuario`, `usuario` ou link do perfil, gravado **normalizado** (veja [Perfil e publicação](#perfil-e-publicação-normalizados)) |
| 53, 54, 55, 56 (publicação) | Link da publicação | `targetUrl` | `target_url` | Obrigatório: link de post (`/p/`) ou reel (`/reel/`) do Instagram, gravado normalizado. Numa campanha com marca, a marca precisa ter perfil de Instagram (`URL_NOT_FROM_BRAND`) |
| 54 Comentar em publicação | Palavra exigida | `entryLabel` | `entry_label` | Opcional, até 100 caracteres. É pública: aparece no cartão ("Use a palavra: …") |
| 55 Marcar amigos | Mínimo de amigos marcados | `minMentions` | `min_mentions` | Obrigatório, de 1 a 5. Nos demais tipos é sempre nulo |
| 57 Publicar post | Hashtags | `entryLabel` | `entry_label` | Até 100 caracteres, hashtags separadas por espaço (`#marca #promo`), cada uma `#` + 1 a 100 letras, números ou `_` |
| 57 Publicar post | Perfil a mencionar | `targetUrl` | `target_url` | Opcional; se informado, perfil do Instagram normalizado. **Hashtags ou perfil: pelo menos um dos dois** |
| Instagram (2, 52–57) | Instruções | `instructions` | `instructions` | Opcional, até 500 caracteres |
| Instagram (2, 52–57) | — | `requireVerification` | `require_verification` | Sem campo no construtor. O servidor grava sempre `false` nesses tipos, qualquer que seja o valor enviado |

No construtor, as datas do evento são editadas no fuso da campanha (`datetime-local`) e gravadas em UTC.

Os campos do nível 3 só são mantidos no tipo correspondente: ao salvar, o `CampaignEntryService` limpa `referralLimit` fora dos tipos 3 e 51 e `minPreviousCampaigns` fora do tipo 47.

#### Pesquisa (`survey` / `survey_data`)

```json
{
  "questions": [
    { "id": "q1", "text": "Qual produto você prefere?", "kind": "single", "required": true,
      "options": [ { "id": "o1", "text": "Camiseta" }, { "id": "o2", "text": "Boné" } ] },
    { "id": "q2", "text": "Por quê?", "kind": "text", "required": false, "options": [] }
  ]
}
```

- 1 a 10 perguntas; `id` de 1 a 20 caracteres `[A-Za-z0-9_-]`, únicos na pesquisa (gerados pelo frontend);
- `text` obrigatório, até 300 caracteres;
- `kind`: `text` (texto livre), `single` (escolha única) ou `multiple` (múltipla escolha);
- `single` e `multiple`: de 2 a 10 opções, com `id` únicos na pergunta e `text` obrigatório até 100 caracteres;
- `text`: sem opções;
- `required`: se a pergunta é obrigatória.

Na API REST, a pesquisa vai e volta como objeto (`survey`). No GraphQL, o campo é **`surveyData`, uma string JSON** com o mesmo conteúdo, que o frontend converte.

### Validação no servidor

O `CampaignEntryValidator` (FluentValidation) roda em `insert` e `update` e responde `400` com uma mensagem por campo:

| Mensagem | Quando |
|---|---|
| `entryType: tipo de ação indisponível` | O tipo não está em `EntryActionTypes.Enabled` (nível 4: 14 e 15) |
| `title: informe o rótulo` / `title: o rótulo deve ter no máximo 300 caracteres` | `title` vazio ou longo demais |
| `entries: os pontos devem ser no mínimo 1` | `entries < 1` |
| `unlockAfterPoints: não pode ser negativo` | `unlockAfterPoints < 0` |
| `unlockAfterPoints: uma ação obrigatória não pode ter desbloqueio` | `mandatory` com `unlockAfterPoints > 0` |
| `targetUrl: informe a URL da página` | Ação de link sem `targetUrl` |
| `targetUrl: informe uma URL absoluta http ou https` | `targetUrl` não absoluta ou fora de `http`/`https` (link, e ação personalizada com link) |
| `targetUrl: a URL deve ter no máximo 500 caracteres` | `targetUrl` longa demais |
| `instructions: informe a instrução` | Ação personalizada (6) sem instrução |
| `instructions: o texto deve ter no máximo 500 caracteres` | Instrução (5, 6, 16), dica (8) ou introdução (46) longa demais |
| `entryLabel: informe a pergunta` / `entryLabel: a pergunta deve ter no máximo 300 caracteres` | Pergunta bônus (7) |
| `entryValue: informe o código secreto` | Código secreto (8) sem código |
| `entryValue: o código deve ter no máximo 100 caracteres` | Código longo demais |
| `entryValue: o código não pode começar nem terminar com espaço` | Código com espaço nas pontas |
| `entryLabel: a rede deve ter no máximo 60 caracteres` | Carteira (22) |
| `entryLabel: o título do evento deve ter no máximo 300 caracteres` | Agenda (49) |
| `eventEndAt: o fim do evento deve ser igual ou posterior ao início` | Agenda (49) com fim antes do início |
| `eventEndAt: informe o fim do evento ou a data de término da campanha` | Agenda (49) sem `eventEndAt` numa campanha sem `endTime`. O validador não conhece a campanha: a regra é aplicada pelo `CampaignEntryService` (`insert`/`update`) e pelo `CampaignService` (publicação) |
| `daily: esta ação não pode ser diária` | Indicar amigos (3), Newsletter (4), Bônus de fidelidade (47), Confirmar e-mail (50) ou Convidar amigos por e-mail (51) com `daily: true` (`EntryActionTypes.OnceOnlyTypes`) |
| `mandatory: a ação de indicação não pode ser obrigatória` | Indicar amigos (3) com `mandatory: true` (travaria as demais tarefas até um amigo se inscrever) |
| `referralLimit: o limite deve estar entre 1 e 1000` | Indicar amigos (3) com limite fora da faixa |
| `entryLabel: informe o texto de consentimento` / `entryLabel: o texto de consentimento deve ter no máximo 300 caracteres` | Newsletter (4) |
| `instructions: informe o que o participante deve enviar` | Enviar arquivo (5) sem instrução |
| `entryLabel: o rótulo deve ter no máximo 300 caracteres` | Rótulo do número do pedido (16) longo demais |
| `survey: inclua de 1 a 10 perguntas` | Pesquisa (46) sem perguntas, com mais de 10 ou com pergunta nula |
| `survey.questions[i].id: informe um identificador de 1 a 20 caracteres (letras, números, _ ou -)` / `survey.questions[i].id: identificador repetido` | `id` da pergunta inválido ou repetido |
| `survey.questions[i].text: informe a pergunta` / `survey.questions[i].text: a pergunta deve ter no máximo 300 caracteres` | Texto da pergunta |
| `survey.questions[i].kind: use text, single ou multiple` | Tipo de pergunta desconhecido |
| `survey.questions[i].options: inclua de 2 a 10 opções` | Pergunta de escolha com menos de 2 ou mais de 10 opções |
| `survey.questions[i].options: uma pergunta de texto não tem opções` | Pergunta `text` com opções |
| `survey.questions[i].options[j].id: …` / `survey.questions[i].options[j].text: informe a opção` / `…: a opção deve ter no máximo 100 caracteres` | Opção inválida, repetida, vazia ou longa demais |
| `minPreviousCampaigns: o mínimo deve estar entre 1 e 10` | Bônus de fidelidade (47) fora da faixa |
| `mandatory: a ação de convite não pode ser obrigatória` | Convidar amigos por e-mail (51) com `mandatory: true` (só se cumpre pelo formulário de convite; travaria as demais tarefas) |
| `referralLimit: o limite de convites deve estar entre 1 e 20` | Convidar amigos por e-mail (51) com "Convites que pontuam" fora da faixa |
| `daily: esta ação só pode ser feita uma vez` | Seguir perfil (2), Curtir publicação (53), Comentar em publicação (54) ou Marcar amigos (55) com `daily: true` |
| `targetUrl: informe um perfil do Instagram (@usuario ou link)` | Seguir perfil (2) ou Visitar perfil (52) sem perfil válido, ou Publicar post (57) com perfil a mencionar inválido. Link de outro site é recusado |
| `targetUrl: informe o link de uma publicação do Instagram` | 53 a 56 sem link válido de post ou reel do Instagram |
| `minMentions: quantidade de amigos entre 1 e 5` | Marcar amigos (55) fora da faixa, ou `minMentions` informado em outro tipo |
| `entryLabel: a palavra exigida deve ter no máximo 100 caracteres` | Comentar em publicação (54) |
| `entryLabel: informe uma hashtag ou um perfil para mencionar` | Publicar post (57) sem hashtag e sem perfil |
| `entryLabel: hashtags inválidas` | Publicar post (57) com hashtag fora do formato ou texto acima de 100 caracteres |

Regras que dependem da campanha ficam no `CampaignEntryService`:

| Mensagem | Quando |
|---|---|
| `entryType: a campanha já tem uma tarefa de indicação` | Segunda tarefa Indicar amigos (3) na mesma campanha (`DUPLICATE_REFERRAL_ENTRY`). Sai como **`400`**, com a mensagem em `erros`, como as demais falhas de validação |
| `entryType: a campanha já tem uma tarefa de confirmação de e-mail` | Segunda tarefa Confirmar e-mail (50) (`DUPLICATE_CONFIRM_EMAIL_ENTRY`), `400` |
| `entryType: a campanha já tem uma tarefa de convite por e-mail` | Segunda tarefa Convidar amigos por e-mail (51) (`DUPLICATE_INVITE_ENTRY`), `400` |
| "A marca da campanha não tem perfil de {rede}. Cadastre o perfil na marca para usar esta tarefa." / "A marca da campanha não tem site cadastrado…" | Tarefa com `useBrandProfile` e a marca sem o perfil da rede (ou sem site, tipo 1): **`400` `BRAND_PROFILE_MISSING`**, com `network` (nulo quando falta o site). Feature 014 |
| "O link precisa ser do site ou de um perfil/link cadastrado na marca da campanha." (`erros: ["targetUrl: o link não pertence à marca da campanha"]`) | Link de conteúdo fora da marca: **`400` `URL_NOT_FROM_BRAND`**. Feature 014 |

As duas regras da marca valem só para campanhas com marca (todas as novas e as migradas); campanhas legadas sem marca seguem as regras anteriores.

Tarefa ou campanha de outro organizador responde `404`.

O construtor também mostra um **aviso** (que não bloqueia) quando o desbloqueio de uma tarefa é maior que a soma dos pontos das demais: essa tarefa nunca seria liberada. No modal "Escolher ação", Indicar amigos, Confirmar e-mail e Convidar amigos por e-mail aparecem desabilitadas com "Já adicionada" quando a campanha já tem uma.

### Alterações depois de publicada

- **Mudar os pontos** de uma tarefa vale só para os cumprimentos novos. Cada cumprimento guarda os pontos ganhos naquele momento (`client_entries.entries_earned`). Nos envios moderados, os pontos valem no momento da **aprovação** (veja [Moderação](#enviar-arquivo-e-compra-manual-moderação)).
- **Mudar o código secreto** vale só para as tentativas futuras.
- **Mudar a pesquisa** vale para as respostas novas. As antigas continuam visíveis com o texto da pergunta da época (retrato em `answer_data`).
- **Mudar o texto de consentimento** vale para os novos consentimentos. Cada consentimento guarda o texto que o participante aceitou.
- **Mudar o perfil ou a publicação alvo** de uma tarefa do Instagram mantém as conclusões antigas.
- **Remover** uma tarefa já cumprida mantém os pontos já ganhos. Os registros de cumprimento ficam com o FK nulo, e o total do participante não muda. Envios em análise de uma tarefa removida saem da moderação e não pontuam; consentimentos de uma newsletter removida saem da exportação.

---

## Ações de link

As 35 ações de link (`EntryActionTypes.LinkTypes`) usam **o mesmo mecanismo de Visitar página**. Desde a feature 011, o Instagram (tipo 2) saiu deste grupo e tem regras próprias (veja [Ações do Instagram](#ações-do-instagram)).

- o organizador informa o **link obrigatório** (absoluto, `http`/`https`, até 500 caracteres);
- o participante clica no botão do cartão, o link abre em nova aba e os pontos são creditados;
- não há verificação real: abrir o link conta como cumprido (**sistema de honra**, como no SweepWidget). A verificação real de seguir um perfil fica para o nível 4. As ações do Instagram seguem a mesma honra;
- o `entryValue` enviado no `complete-entry` é ignorado.

O que muda de uma ação para outra é só a apresentação:

| Item | Onde fica |
|---|---|
| Nome | `entryActions.<key>.name` |
| Texto padrão do rótulo | `entryActions.<key>.defaultLabel` |
| **Texto do botão** | `entryActions.<key>.cta` (por exemplo "Seguir no TikTok", "Inscrever-se no canal", "Entrar no Discord", "Avaliar"), nos três idiomas |
| Exemplo de link no campo | `entryActions.<key>.urlPlaceholder` |
| Ícone e cor da plataforma | `frontend/src/Services/entryActionCatalog.ts` (cores em `docs/design/entry-picker-redesign.md`) |

Numa campanha com marca, o link pode vir do **perfil da marca** em vez de ser digitado (veja a seção seguinte).

**Tarefa de link sem URL (legado).** O seed antigo criou tarefas de Instagram (tipo 2) sem link. Essas tarefas, hoje "Seguir perfil", seguem a mesma regra das ações de link sem URL:

- mostram o erro de URL no construtor, que exige o link antes de publicar;
- **não aparecem na página pública nem no widget** (`isEntryShownToParticipant`, em `entryMethodState.ts`). O preview do construtor continua mostrando o cartão;
- **não podem ser cumpridas**: o servidor responde `entry_type_unavailable`;
- se forem obrigatórias, **não bloqueiam** as demais tarefas.

---

## Perfil da marca × link de conteúdo

Desde a feature 014, toda campanha pertence a uma **marca**, que guarda o site, os perfis nas redes sociais e os links extras da empresa (veja [`MARCAS.pt-BR.md`](MARCAS.pt-BR.md)). As tarefas que apontam para um endereço passam a usar esses dados, para que uma marca não promova perfis de outras empresas.

### Os dois destinos

| Destino | `useBrandProfile` | O que acontece |
|---|---|---|
| **Perfil da marca** (ou **Site da marca**, no tipo 1) | `true` | A tarefa não guarda endereço (`target_url` nulo); o alvo é resolvido na leitura: perfil da marca na rede do tipo ou `websiteUrl` da marca. Mudou o perfil na marca, mudou o alvo de todas as tarefas que o usam |
| **Link de conteúdo** | `false` | O organizador informa o `targetUrl` (um post, vídeo, página de avaliação, app), que precisa **pertencer à marca** |

### Quais tipos têm o quê

| Grupo | Tipos | Destino |
|---|---|---|
| Rede com escolha | Tipos com rede, exceto Instagram: 9, 10, 11, 12, 13, 17, 18, 19, 20, 23, 26–33, 36–39, 41, 42, 45, 48 | "Perfil da marca" (padrão no construtor) ou "Link de conteúdo" |
| Site com escolha | 1 Visitar página | "Site da marca" (padrão) ou "Link de conteúdo" |
| Instagram perfil | 2 Seguir perfil, 52 Visitar perfil | **Sempre** o perfil da marca (`useBrandProfile` forçado) |
| Instagram publicação | 53–56 | Link da publicação, com a regra da marca |
| Sem rede, com URL | 6 (com link), 21, 24, 25, 34, 35, 40, 43, 44 | Só "Link de conteúdo" (site ou link extra da marca) |
| Sem URL | 57 (perfil a mencionar opcional) e os demais | Sem mudança |

### Quando um link de conteúdo pertence à marca

| Tipo | Regra |
|---|---|
| Rede cujo link contém o perfil (X, TikTok, Threads, Twitch, Telegram, SoundCloud, Bluesky, Kick, Reddit, Snapchat, Tumblr, Medium, Substack, Patreon, Bandcamp, Etsy) | Domínio da rede **e** começar pelo perfil cadastrado (`x.com/marca/status/1` para o perfil `x.com/marca`) |
| Rede cujo link não contém o perfil (posts do Instagram, Facebook, YouTube, LinkedIn, Pinterest, Discord, Spotify, Vimeo, Steam, eBay, Goodreads) | Domínio da rede **e** a marca ter o perfil daquela rede |
| Sem rede (1, 6, 21, 24, 25, 34, 35, 40, 43, 44) | Host do site da marca (ou subdomínio) **ou** começar por um link extra da marca (App Store, Google Play, página de avaliação…) |

As URLs são comparadas sem `www.`/`m.`, em minúsculas, sem querystring nem barra final; `twitter.com` vale como `x.com` e `threads.net` como `threads.com`. A tabela completa de redes, domínios e tipos está em [`MARCAS.pt-BR.md`](MARCAS.pt-BR.md#catálogo-de-redes).

### Erros

| `code` | HTTP | Quando |
|---|---|---|
| `BRAND_PROFILE_MISSING` | 400 | `useBrandProfile` e a marca não tem o perfil da rede (ou o site, no tipo 1). A resposta traz `network` (nulo quando falta o site) |
| `URL_NOT_FROM_BRAND` | 400 | Link de conteúdo fora do site, dos perfis e dos links extras da marca |

Os mesmos códigos aparecem ao **trocar a marca** de uma campanha em rascunho (as tarefas são revalidadas contra a nova marca). Do outro lado, a marca não deixa remover um perfil, link extra ou site que alguma tarefa usa (`409` `BRAND_PROFILE_IN_USE`, com as campanhas afetadas).

### Legado e leitura

- O `targetUrl` sai **resolvido** em `GET api/CampaignEntry/list/{campaignId}`, no GraphQL (admin e público), no preview e no MCP, junto com `useBrandProfile`.
- Na migração, as tarefas 2/52 que apontavam para o perfil copiado para a marca viraram `useBrandProfile = true`. As demais ficaram como link próprio e só passam pela regra da marca quando são editadas.
- Campanhas legadas sem marca seguem as regras anteriores (`useBrandProfile` sempre `false`).
- No construtor, uma tarefa de perfil sem o perfil na marca mostra o aviso "A marca {marca} não tem perfil de {rede}" com o atalho "Adicionar perfil de {rede} na marca" (nova aba); o resumo da tarefa recolhida mostra "Perfil da marca · instagram.com/marca" ou o selo "Falta perfil na marca".

---

## Ações com resposta

São as 5 ações do nível 2. Não dependem de serviço externo.

| Ação | O que o organizador configura | O que o participante faz | Conferência no servidor | Guarda a resposta? |
|---|---|---|---|---|
| **6 Ação personalizada** | Instrução e link opcional | Lê a instrução e clica em "Fiz". Se houver link, ele abre em nova aba | Nenhuma (honra) | Não |
| **7 Pergunta bônus** | A pergunta | Digita a resposta e clica em "Responder" | Resposta de 1 a 300 caracteres (após `Trim`), senão `INVALID_ANSWER` | Sim |
| **8 Código secreto** | O código (privado) e uma dica opcional | Digita o código e clica em "Enviar código" | Igual ao código do organizador, ignorando maiúsculas/minúsculas e espaços nas pontas, senão `WRONG_CODE`; limite de tentativas (`TOO_MANY_ATTEMPTS`) | Sim (o código acertado) |
| **22 Carteira de criptomoedas** | A rede (opcional, só rótulo) | Digita o endereço e clica em "Informar carteira" | 26 a 128 caracteres de `[A-Za-z0-9:_-]`, senão `INVALID_WALLET`. Não há consulta à blockchain | Sim |
| **49 Adicionar à agenda** | Título, início e fim do evento (opcionais) | Clica em "Adicionar à agenda" e escolhe "Baixar arquivo (.ics)" ou "Google Agenda" | Nenhuma (honra) | Não |

Na página pública, os cartões de pergunta, código e carteira têm um campo com rótulo e o botão de envio. O erro aparece dentro do cartão, numa região `aria-live`, traduzido pela chave `entryMethod.errors.<code>`. O botão de envio nunca fica desabilitado por campo vazio: o erro aparece no próprio campo.

### Adicionar à agenda

O evento é gerado **no navegador** (`frontend/src/Services/calendarLinks.ts`), sem backend nem serviço externo:

- **Arquivo `.ics`** (RFC 5545): um `VEVENT` com `UID`, `DTSTART`/`DTEND` em UTC, `SUMMARY` e `DESCRIPTION` com o link da campanha, baixado como Blob;
- **Google Agenda**: link `https://calendar.google.com/calendar/render?action=TEMPLATE&text=…&dates=…&details=…`.

Os pontos entram quando o participante escolhe uma das opções (honra), sem confirmar que o evento foi salvo.

Como o evento é montado:

| Dados da tarefa | Evento |
|---|---|
| Início e fim | Do início ao fim informados (se o fim não for posterior ao início, dura 1 hora) |
| Só início | 1 hora a partir do início |
| Só fim | 1 hora terminando no fim |
| Nenhum | 1 hora terminando na data de término da campanha |

Se não houver fim do evento nem data de término da campanha, a tarefa não pode ser salva nem publicada (veja [Publicação](#publicação-exige-ao-menos-uma-tarefa)).

---

## Ações do nível 3

São as 6 ações liberadas pela feature 009. Nenhuma depende de serviço externo: a newsletter é só a lista exportável e a compra manual é só o comprovante moderado.

| Ação | Mecanismo | Como pontua | Endpoint do participante |
|---|---|---|---|
| **3 Indicar amigos** | Link de indicação `?ref=` do participante | Automaticamente, a cada amigo novo inscrito pelo link | Nenhum (o `complete-entry` responde `REFERRAL_AUTOMATIC`) |
| **4 Assinar a newsletter** | Caixa de consentimento | Ao confirmar com a caixa marcada | `complete-entry` com `consent: true` |
| **5 Enviar arquivo** | Envio de arquivo moderado | Só na **aprovação** do organizador | `submit-entry` (multipart) |
| **16 Compra manual** | Comprovante moderado + número do pedido opcional | Só na **aprovação** do organizador | `submit-entry` (multipart) |
| **46 Pesquisa** | Formulário de 1 a 10 perguntas | Ao enviar respostas válidas | `complete-entry` com `surveyAnswers` |
| **47 Bônus de fidelidade** | Participação em outras campanhas do mesmo organizador | Ao resgatar, se elegível | `complete-entry` |

### Indicar amigos

- O cartão mostra o **link de indicação** do participante (com o código público `referral_token`), os botões **Copiar** e **Compartilhar** e o contador de indicações que pontuaram ("N de M" quando há limite). O cartão não tem botão de cumprir.
- **A indicação é sempre registrada** em `referrals` quando o `?ref=` é válido: código público de um participante da mesma campanha, e-mail do amigo diferente do e-mail de quem indicou e ainda não inscrito na campanha. Autoindicação com o mesmo e-mail e e-mail já inscrito não geram indicação.
- **Os pontos são creditados automaticamente** na inscrição do amigo (`EntryCompletionService.CreditReferral`), se todas as condições valem **naquele momento**:
  - a campanha está aberta;
  - a campanha tem uma tarefa tipo 3 habilitada;
  - a tarefa está liberada para quem indicou: sem obrigatória cumprível pendente e com o total de pontos ≥ `unlockAfterPoints`;
  - o limite (`referral_limit`) não foi atingido. Ele conta as linhas da tarefa já creditadas para quem indicou; `null` = sem limite.
- Passando, grava uma linha em `client_entries` (uma por indicação, `status 1`, com os pontos da tarefa), soma `clients.total_entries` e preenche `referrals.entry_id` e `referrals.bonus_entries_awarded`, tudo num único `SaveChanges`.
- **Sem crédito retroativo.** Sem tarefa, com a tarefa bloqueada ou com o limite atingido, a indicação fica registrada com `entry_id` nulo e `bonus_entries_awarded = 0`, e não pontua depois, mesmo que a tarefa seja liberada. O cartão bloqueado esconde o link e explica que as indicações pontuam só depois que a tarefa for liberada.
- **O ponto fixo acabou.** Antes, toda indicação dava 1 ponto, sem tarefa. Agora a indicação só pontua quando a campanha tem a tarefa "Indicar amigos", com os pontos definidos nela.
- Com o limite atingido, a inscrição do amigo funciona normalmente, mas o cartão mostra "Limite atingido" (estado `referralCapped`).
- Só uma tarefa de indicação por campanha; ela não pode ser diária nem obrigatória. As linhas de indicação não contam como "já cumprida".
- **Legado.** As tarefas tipo 3 criadas pelo seed antigo passam a funcionar como "Indicar amigos" sem limite. Uma tarefa tipo 3 antiga marcada como obrigatória **não bloqueia** as demais (o participante não consegue cumpri-la sozinho).

```mermaid
sequenceDiagram
    participant A as Amigo
    participant API as PublicController (register)
    participant R as ReferralService
    participant E as EntryCompletionService
    A->>API: Inscrição com ?ref=referral_token
    API->>R: Registra a indicação (código válido, e-mail novo e diferente)
    R-->>API: referral_id
    API->>E: CreditReferral(quem indicou, campanha, referral_id)
    alt Campanha aberta, tarefa 3 liberada e abaixo do limite
        E->>E: Grava client_entries (status 1) + soma total_entries<br/>+ referrals.entry_id e bonus_entries_awarded
    else Sem tarefa, bloqueada ou limite atingido
        E-->>API: 0 pontos (sem crédito retroativo)
    end
    API-->>A: Inscrição concluída (resposta inalterada)
```

### Enviar arquivo e Compra manual (moderação)

O participante envia o arquivo pelo cartão (`POST api/Public/submit-entry`, veja [Envio de arquivo](#envio-de-arquivo-submit-entry)). O envio vira uma linha em `client_entries` com estado de moderação (`status`):

| `status` | Estado | `entries_earned` | Soma no total? |
|---|---|---|---|
| `1` | Aprovado (padrão; todas as linhas antigas e todas as demais ações) | Pontos da tarefa | Sim |
| `2` | Em análise | `0` | Não |
| `3` | Recusado (motivo opcional, até 300 caracteres) | `0` | Não |

- **Os pontos entram só na aprovação**, e valem os **pontos atuais** da tarefa (podem ter mudado desde o envio). A aprovação grava a linha e soma `clients.total_entries` num único `SaveChanges`.
- Só um envio **Em análise** aceita decisão. Aprovar ou recusar de novo responde `409` (`SUBMISSION_ALREADY_REVIEWED`); envio de tarefa removida responde `409` (`SUBMISSION_ENTRY_DELETED`).
- A decisão vale **mesmo com a campanha encerrada**, para não prejudicar quem enviou dentro do prazo.
- Na Compra manual, o número do pedido (opcional, até 100 caracteres, aparado) fica em `client_entries.entry_value`. Na tarefa Enviar arquivo, ele é ignorado.

Como os estados entram nas regras de cumprimento (research R2):

- **Aprovado** conta como cumprido (como antes).
- **Em análise** bloqueia um novo envio da mesma tarefa (`SUBMISSION_PENDING`) e **conta como cumprido para "obrigatória primeiro"**: o participante não fica travado esperando a análise.
- **Recusado** é ignorado: o participante pode enviar de novo (uma linha nova).
- Numa tarefa diária, valem só as linhas aprovadas ou em análise do dia.

```mermaid
stateDiagram-v2
    [*] --> EmAnalise: participante envia (5, 16)
    EmAnalise: Em análise (2), 0 pontos
    Aprovado: Aprovado (1), pontos atuais da tarefa
    Recusado: Recusado (3), 0 pontos
    EmAnalise --> Aprovado: organizador aprova
    EmAnalise --> Recusado: organizador recusa (motivo opcional)
    Recusado --> [*]: participante pode reenviar (nova linha)
    Aprovado --> [*]
```

Na página pública, o cartão mostra "Em análise" (estado `pending`, que vence até "Campanha encerrada", porque a decisão ainda vem), "Recusado: {motivo}" com a opção de reenviar (estado `rejected`) ou "Concluída". O participante lê o próprio estado e o motivo por `myEntries(token)` (`status` e `rejectionReason`).

### Privacidade dos arquivos

Arquivos de participantes (comprovantes podem ter dados pessoais) seguem o oposto das imagens de campanha, que são públicas (gravadas com ACL `public-read`, veja [`IMAGENS.pt-BR.md`](IMAGENS.pt-BR.md#armazenamento)) e permanentes:

- **ACL privada**: o arquivo vai para o mesmo bucket (`emagine`, prefixo `viralt/`), em `submissions/{campaignId}/{guid}.{ext}`, com `S3CannedACL.Private` (`IImageAppService.UploadSubmissionAsync`). O GUID de 128 bits torna a chave impossível de adivinhar.
- **A chave nunca é exposta**: o banco guarda só a chave relativa (`client_entries.file_key`) e o tipo detectado (`file_content_type`). Nenhuma resposta pública, do painel ou do GraphQL traz a chave ou a URL.
- **Proxy autenticado**: o organizador abre o arquivo por `GET api/Client/submission-file/{clientEntryId}`, que confere o dono da campanha, lê o objeto do S3 (`OpenReadAsync`) e devolve o conteúdo com o tipo gravado no envio, `Content-Disposition: inline`, `X-Content-Type-Options: nosniff` e `Cache-Control: private, no-store`. Outro dono recebe `404`; falha do S3, `502`.
- Os arquivos ficam guardados enquanto a campanha existir; não há rotina de expiração nesta versão. Se a gravação do envio falhar depois do upload, o arquivo é apagado (sem órfão).

> **Pendência de produção.** Na validação da feature 009, a privacidade foi conferida pelo desenho e pelo teste unitário (`PutObjectRequest.CannedACL`), porque o emulador usado na época não aplicava ACL. Hoje o Viralt usa o bucket real em todos os ambientes (sem S3 falso ou local; veja [`IMAGENS.pt-BR.md`](IMAGENS.pt-BR.md#configuração)), então a conferência pode ser feita também a partir de um ambiente local com as chaves preenchidas. A privacidade não depende de bucket policy: o bucket `emagine` não tem nenhuma (confirmado em 2026-12-10, quando as imagens de campanha sem ACL pública respondiam `403 AccessDenied` pela URL pública), então quem decide a leitura é a ACL de cada objeto. As imagens de campanha passaram a ser gravadas com ACL `public-read`, e os envios dos participantes continuam com ACL `private`. Esse comportamento indica que um objeto `Private` sob `viralt/submissions/` responde `403` pela URL pública, mas ainda vale conferir isso diretamente com um envio real. Não crie uma bucket policy de leitura pública sobre o prefixo `viralt/`: ela tornaria os comprovantes públicos. Registro em `specs/009-level3-entry-methods/validation.md`.

### Pesquisa

- O organizador monta de 1 a 10 perguntas (texto livre, escolha única ou múltipla escolha) no editor do passo "Métodos de pontuar", com introdução opcional.
- O participante responde no próprio cartão (um `fieldset` com `legend` por pergunta, "(obrigatória)" em texto, erros por pergunta e resumo de erros em `aria-live`) e envia pelo `complete-entry` com `surveyAnswers`:

```json
{ "token": "…", "entryId": 60,
  "surveyAnswers": [ { "questionId": "q1", "optionIds": ["o1"] }, { "questionId": "q2", "text": "Uso todo dia" } ] }
```

- O servidor confere: obrigatórias respondidas; texto de 1 a 300 caracteres (aparado); opções que existem; `single` com exatamente 1 opção; `multiple` com ao menos 1 opção se obrigatória; pergunta desconhecida ou repetida é recusada. A recusa é `INVALID_SURVEY` com `erros`, uma mensagem por pergunta (`"q1: …"`).
- Aceitas, as respostas são gravadas em `client_entries.answer_data` (`jsonb`) como **retrato**, com o texto da pergunta e das opções da época:

```json
[
  { "questionId": "q1", "question": "Qual produto você prefere?", "answer": ["Camiseta"] },
  { "questionId": "q2", "question": "Por quê?", "answer": "Uso todo dia" }
]
```

### Assinar a newsletter

- O organizador escreve o **texto de consentimento** (obrigatório, até 300 caracteres). No cartão, ele é o `label` da caixa de consentimento.
- O participante marca a caixa e confirma. O `complete-entry` exige que o participante **tenha e-mail** (`EMAIL_REQUIRED`; o cartão explica que é preciso e-mail) e `consent: true` (`CONSENT_REQUIRED`).
- O consentimento grava a data (`completed_at`) e o **texto exibido naquele momento** em `client_entries.entry_value`. Uma vez só: a tarefa não pode ser diária.
- **Exportação CSV**: `GET api/Client/newsletter/{campaignId}` (autenticado, dono; outro dono → `404`) devolve `newsletter-{campaignId}.csv` (`text/csv; charset=utf-8`):
  - UTF-8 com BOM, linhas terminadas em **CRLF**;
  - cabeçalho `Nome,E-mail,Data,Consentimento`; data `yyyy-MM-dd HH:mm:ss` (UTC);
  - uma linha por participante (o primeiro consentimento aprovado);
  - todo valor entre aspas, com aspas internas dobradas (`""`);
  - **neutralização de fórmulas**: valores que começam com `=`, `+`, `-`, `@`, tab ou CR ganham um `'` no início, para a planilha nunca executá-los;
  - consentimentos de uma tarefa de newsletter **removida** não saem no CSV.

```csv
Nome,E-mail,Data,Consentimento
"Ana","ana@x.com","2026-12-06 18:00:00","Quero receber novidades da Loja X"
```

A integração com serviços de e-mail marketing fica para o nível 4.

### Bônus de fidelidade

- O organizador define o **mínimo de campanhas anteriores** (1 a 10, padrão 1). O participante clica em "Resgatar bônus".
- Elegível quando o **e-mail normalizado** do participante aparece em pelo menos esse número de **outras** campanhas do **mesmo organizador** (`COUNT(DISTINCT campaign_id)` em `clients`, `ClientRepository.CountOtherCampaignsByEmail`). Conta a inscrição em qualquer outra campanha do dono, **publicada ou não**, independentemente de ter pontuado.
- Recusas: `EMAIL_REQUIRED` (participante sem e-mail) e `LOYALTY_NOT_ELIGIBLE`, com mensagem fixa ("Bônus para quem já participou antes") que **não revela** quais nem quantas campanhas foram encontradas.
- Uma vez só: a tarefa não pode ser diária.
- Indicação e fidelidade usam o e-mail informado na inscrição. A confirmação só é exigida quando a campanha liga "Exigir confirmação de e-mail" (veja [Ações de e-mail](#ações-de-e-mail)).

---

## Ações de e-mail

São as 2 ações da feature 010. Elas usam o envio de e-mail do Viralt (MailerSend, já integrado) e os modelos de `backend/Viralt.Infra/EmailTemplates/`. O funcionamento completo dos e-mails, dos links e dos limites está em [`EMAILS.pt-BR.md`](EMAILS.pt-BR.md).

| Ação | Mecanismo | Como pontua | Endpoint do participante |
|---|---|---|---|
| **50 Confirmar e-mail** | Link de confirmação enviado ao e-mail da inscrição (24 h, uso único) | Ao abrir o link, uma vez só | `send-confirmation` (pede o link) e `confirm-email` (abre o link). O `complete-entry` credita só se o participante já estiver confirmado |
| **51 Convidar amigos por e-mail** | O participante digita até 5 e-mails; o Viralt envia o convite com o link de indicação dele | **No envio**: os pontos da tarefa a cada convite enviado com sucesso | `invite-friends` (o `complete-entry` responde `USE_INVITE_FORM`) |

### Confirmar e-mail (50)

- O cartão tem o botão **Enviar link de confirmação**. O participante recebe `participant-confirm-email` e, ao abrir o link (`/c/:slug/confirm-email?code=`), o e-mail fica confirmado e os pontos são creditados **na mesma chamada**, pelas regras de cumprimento (campanha aberta, obrigatórias primeiro, desbloqueio, uma vez só).
- **A confirmação vale para a campanha toda**, não só para a tarefa: confirmado uma vez, o participante fica confirmado nessa campanha. Se a tarefa for adicionada depois da confirmação, o cartão mostra "Seu e-mail já está confirmado" com o botão **Receber os pontos**, que credita pelo `complete-entry` (o tipo 50 é aceito de participante já confirmado, uma vez só).
- **Participante sem e-mail** (campanha que não pede e-mail): a tarefa não pode ser cumprida (`EMAIL_REQUIRED`; o cartão explica o motivo). Uma tarefa 50 **obrigatória não bloqueia** as demais para esse participante (como uma obrigatória que ninguém consegue cumprir); para quem tem e-mail, bloqueia normalmente.
- Confirmar depois de a campanha encerrar confirma o e-mail, mas não dá os pontos.
- Uma por campanha; não pode ser diária; pode ser obrigatória.

### Convidar amigos por e-mail (51)

- O organizador define os **pontos por convite** e, se quiser, **Convites que pontuam** (`referralLimit`, 1 a 20; vazio = 20).
- O participante informa de 1 a 5 e-mails por envio. Cada e-mail recebe um status (`sent`, `INVALID_EMAIL`, `SELF`, `DUPLICATE`, `ALREADY_INVITED`, `ALREADY_REGISTERED`, `LIMIT_REACHED` ou `SEND_FAILED`); só os `sent` dão pontos. Limites: 20 convites por participante por campanha (ou o `referralLimit`) e **um convite por e-mail de destino por campanha**, de qualquer participante.
- Os pontos entram **no envio** (cada convite enviado grava uma linha em `client_entries`, como uma linha por indicação em "Indicar amigos"). Se o envio de um e-mail falhar, o convite e os pontos dele são desfeitos.
- O cartão lista os convites já enviados com o e-mail **parcialmente oculto** (`f1***@x.com`) e "inscreveu-se" quando o amigo se inscreve, os pontos ganhos e o contador "N de M convites". No limite, o cartão fica `inviteCapped`.
- Se o amigo se inscrever pelo link do convite, vale também a tarefa **Indicar amigos (3)**, quando a campanha tiver essa tarefa.
- Uma por campanha; não pode ser diária nem obrigatória. O convite não tem texto livre do participante.

### Campanha que exige confirmação de e-mail

Com **"Exigir confirmação de e-mail"** ligada (passo Login; "E-mail obrigatório" fica ligado e travado):

- a inscrição envia o link sem pedido (dentro das boas-vindas, se ligadas);
- **regra 4b**: até confirmar, toda tarefa é recusada com `EMAIL_NOT_CONFIRMED`, exceto a 50. Na página, os cartões ficam `waitingEmail` e um aviso no topo oferece "Reenviar link";
- **indicação adiada**: o amigo indicado (por `?ref=` ou pelo convite) só faz quem indicou pontuar em "Indicar amigos" depois de **confirmar o e-mail**, e só se quem indicou também estiver confirmado. As regras do crédito são avaliadas no momento da confirmação, sem crédito retroativo.

---

## Ações do Instagram

São as 7 ações da feature 011 (`EntryActionTypes.InstagramTypes` = {2, 52, 53, 54, 55, 56, 57}). Elas substituem o antigo "Seguir no Instagram", que era um link de honra e podia ser marcado como diário, o que não fazia sentido. Nenhuma ação chama o Instagram ou a Meta: não há serviço externo nem secret novo. No construtor, elas formam a categoria **Instagram**, a primeira do modal "Escolher ação".

| Valor | Ação | O organizador informa | Frequência |
|---|---|---|---|
| 2 | **Seguir perfil** | Perfil | **Só uma vez** |
| 52 | **Visitar perfil** | Perfil | Uma vez ou diária |
| 53 | **Curtir publicação** | Link da publicação | **Só uma vez** |
| 54 | **Comentar em publicação** | Link da publicação; palavra exigida (opcional) | **Só uma vez** |
| 55 | **Marcar amigos** | Link da publicação; mínimo de amigos marcados (1 a 5) | **Só uma vez** |
| 56 | **Compartilhar publicação** | Link da publicação | Uma vez ou diária |
| 57 | **Publicar post** | Hashtags e/ou perfil a mencionar; instruções | Uma vez ou diária |

### Como o participante cumpre

As 7 ações funcionam do mesmo jeito, sem opção de modo para o organizador:

1. O participante toca em **"Abrir no Instagram"**: o alvo (perfil ou publicação; no 57, o perfil a mencionar, se houver) abre em nova aba. O cartão mostra o que fazer: a palavra exigida (54), quantos amigos marcar (55) ou as hashtags e o perfil a mencionar (57).
2. Volta à campanha e toca em **"Já fiz"**.
3. O `POST api/Public/complete-entry` passa pelas [regras de cumprimento](#regras-de-cumprimento) (campanha aberta, obrigatórias primeiro, desbloqueio, frequência) e os **pontos entram na hora**, com `status 1`. O `entryValue` enviado é ignorado.

Isso vale também para o **Publicar post (57)**. Nenhuma ação do Instagram passa pela moderação: o `submit-entry` não aceita tipos do Instagram (responde `entry_type_unavailable`), e o participante não informa o @ dele em nenhum momento.

**O que o Viralt confere**: só que a pessoa abriu o alvo e confirmou, mais as regras gerais. **O que não confere**: se ela realmente seguiu, curtiu, comentou (com a palavra), marcou os amigos, compartilhou ou publicou. É o mesmo sistema de honra das [ações de link](#ações-de-link).

### Frequência

- **Só uma vez** (2, 53, 54, 55): estão em `OnceOnlyTypes`. O formulário não mostra "Diária" e o servidor recusa `daily: true` (`daily: esta ação só pode ser feita uma vez`). Só dá para seguir, curtir, comentar ou marcar amigos numa publicação uma vez.
- **Diária permitida** (52, 56, 57): seguem a regra de dia-calendário no fuso da campanha que já vale para as demais tarefas diárias.
- **Legado.** A migration `InstagramEntryMethods` grava `daily = false` em todas as tarefas tipo 2 que eram diárias. Elas viram "Seguir perfil", só uma vez. Os pontos já ganhos são mantidos, e quem já cumpriu a tarefa (em qualquer dia) não recebe de novo, porque a tarefa passa a ser "uma vez só".

### Perfil e publicação normalizados

O helper `InstagramUrl` (`backend/Viralt.Domain/Utils/InstagramUrl.cs`) guarda cada alvo de um jeito só. Com isso, a página mostra o rótulo `@marca` e monta o link certo.

| Entrada | Aceita | Gravado como |
|---|---|---|
| **Perfil** (2, 52; opcional no 57) | `@marca`, `marca` ou `http(s)://(www.\|m.)instagram.com/marca/` (com ou sem querystring). Usuário de 1 a 30 caracteres `[A-Za-z0-9._]`, sem ponto no início nem no fim e sem `..`. Caminhos reservados (`p`, `reel`, `reels`, `explore`, `stories`, `accounts`, `direct`, `tv`) são recusados | `https://www.instagram.com/marca/` (minúsculas) |
| **Publicação** (53–56) | `instagram.com/p/{id}`, `/reel/{id}` ou `/{usuario}/p/{id}`, com `id` de 5 a 64 caracteres `[A-Za-z0-9_-]` | `https://www.instagram.com/p/{id}/` ou `/reel/{id}/`, sem querystring nem fragmento |

Links que não são do Instagram (inclusive `instagr.am`) são recusados. A resposta do `insert`/`update` devolve o `targetUrl` já normalizado.

Tarefas tipo 2 antigas com um link que não é do Instagram continuam funcionando ("Abrir" + "Já fiz"). Só são validadas quando o organizador editar a tarefa; aí a mensagem pede um perfil do Instagram.

### Verificação

Nesta versão, nenhuma ação do Instagram é conferida: todas são de honra. A coluna `campaign_entries.require_verification` (`requireVerification` na API) é forçada a `false` nos tipos do Instagram, e o construtor não mostra nenhuma opção de verificação.

**Limite do Instagram.** O Instagram não informa quem segue um perfil, quem curtiu nem quem compartilhou uma publicação. A **verificação automática** fica como trabalho futuro (nível 4): depende de o organizador conectar a conta profissional do Instagram e de a Meta aprovar as permissões do app. Mesmo assim, ela só conseguiria conferir comentários, amigos marcados e posts com menção ou hashtag.

```mermaid
sequenceDiagram
    participant P as Participante
    participant IG as Instagram
    participant API as PublicController (complete-entry)
    participant E as EntryCompletionService
    P->>IG: "Abrir no Instagram" (nova aba)
    P->>API: "Já fiz" (token, entryId)
    API->>E: Regras de cumprimento (campanha, obrigatórias, desbloqueio, frequência)
    alt Passa
        E->>E: Grava client_entries (status 1) + soma total_entries
        E-->>P: Pontos creditados na hora
    else Falha
        E-->>P: Código da regra (ex.: already_completed)
    end
```

### Contagens por tarefa

`GET api/CampaignEntry/list/{campaignId}` (dono) traz, em **cada** tarefa, `stats: { approved, pending, rejected }`, calculado por agrupamento em `client_entries`. No passo "Métodos de pontuar", as tarefas de Instagram mostram o alvo (`@marca` ou "Publicação") e, quando houver conclusões, "12 concluídos". Como as ações do Instagram não passam por moderação, `pending` e `rejected` ficam em zero nelas.

### Códigos de recusa do Instagram

As ações do Instagram não têm código próprio. Valem os códigos gerais do `complete-entry` (`campaign_closed`, `EMAIL_NOT_CONFIRMED`, `mandatory_pending`, `locked`, `already_completed`, `already_completed_today`) e `entry_type_unavailable`, que aparece em dois casos: tarefa sem alvo configurado no `complete-entry` e qualquer tarefa do Instagram enviada ao `submit-entry`. Na página, cada código é anunciado em `role="alert"`.

---

## Regras de cumprimento

O participante cumpre uma tarefa com `POST api/Public/complete-entry` (anônimo), enviando o **token secreto** dele e, conforme o tipo, o valor digitado em `entryValue`, o consentimento (`consent`) ou as respostas da pesquisa (`surveyAnswers`):

```json
{ "token": "<token secreto>", "entryId": 45, "entryValue": "VIRALT2026" }
```

Nas ações de link, nas ações do Instagram, na ação personalizada, na agenda e no bônus de fidelidade, `entryValue` é ignorado. Envio de arquivo e compra manual usam o `submit-entry` (veja [Envio de arquivo](#envio-de-arquivo-submit-entry)).

As regras ficam no servidor (`EntryCompletionService`), não só na interface. São avaliadas **nesta ordem**, e a primeira que falha define a recusa:

1. **Corpo da requisição presente.**
2. **Participante válido**, achado só pelo token secreto. O código público de indicação (`referral_token`) não é aceito.
3. **Tarefa da mesma campanha** do participante. Uma tarefa de outra campanha é tratada como inexistente.
4. **Campanha aberta**: publicada, com `status` diferente de 3 (encerrada), 4 (pausada) e 5 (arquivada), e com o horário atual entre `startTime` e `endTime`.
   - **4b. E-mail confirmado** (feature 010): se a campanha exige confirmação de e-mail (`requireEmailVerification`) e o participante ainda não confirmou, a tarefa é recusada com `EMAIL_NOT_CONFIRMED`, **exceto Confirmar e-mail (50)**, que segue a regra dela no passo 9. Vale também para o `submit-entry` e o `invite-friends`.
5. **Tarefa cumprível**: tipo habilitado (`EntryActionTypes.Enabled`) e, nas ações de link e nas do Instagram com alvo (2, 52 a 56), com `targetUrl` preenchida. No Publicar post (57), o perfil é opcional.
6. **Obrigatórias primeiro**: se a tarefa não é obrigatória e existe uma obrigatória ainda não cumprida, a tarefa é recusada. Envio **em análise** conta como cumprido; envio **recusado**, não. Uma obrigatória que ninguém consegue cumprir (tipo desabilitado, link sem URL ou Indicar amigos antiga marcada como obrigatória) **não bloqueia**. Uma Confirmar e-mail (50) obrigatória não bloqueia o participante **sem e-mail**.
7. **Desbloqueio**: se o total de pontos do participante é menor que `unlockAfterPoints`, a tarefa está bloqueada. A resposta traz `pointsMissing` (quantos pontos faltam).
8. **Única ou diária** (não vale para Indicar amigos nem para Convidar amigos por e-mail, cujas linhas são uma por indicação creditada ou por convite enviado). Linhas recusadas são ignoradas:
   - existe envio **em análise** da mesma tarefa: recusa `SUBMISSION_PENDING`;
   - tarefa não diária já cumprida é recusada. Newsletter e fidelidade são sempre "uma vez só", mesmo que uma tarefa antiga esteja marcada como diária;
   - tarefa diária já cumprida **no mesmo dia-calendário** é recusada. O dia vira à meia-noite no **fuso da campanha** (`campaigns.timezone`, IANA). Sem fuso, ou com fuso desconhecido, vale `America/Sao_Paulo`.
9. **Resposta por tipo**, logo antes de gravar:
   - **8 Código secreto**: primeiro o bloqueio por tentativas (`TOO_MANY_ATTEMPTS`), depois a comparação (`WRONG_CODE`);
   - **7 Pergunta bônus**: resposta de 1 a 300 caracteres (`INVALID_ANSWER`);
   - **22 Carteira**: formato do endereço (`INVALID_WALLET`);
   - **3 Indicar amigos**: sempre recusado (`REFERRAL_AUTOMATIC`), porque o crédito é automático;
   - **5 Enviar arquivo e 16 Compra manual**: sempre recusados (`FILE_REQUIRED`); use o `submit-entry`;
   - **4 Newsletter**: participante com e-mail (`EMAIL_REQUIRED`) e `consent: true` (`CONSENT_REQUIRED`);
   - **46 Pesquisa**: respostas válidas (`INVALID_SURVEY` com `erros` por pergunta);
   - **47 Bônus de fidelidade**: participante com e-mail (`EMAIL_REQUIRED`) e ao menos N campanhas anteriores do mesmo dono (`LOYALTY_NOT_ELIGIBLE`);
   - **50 Confirmar e-mail**: participante sem e-mail → `EMAIL_REQUIRED`; e-mail não confirmado → `EMAIL_NOT_CONFIRMED` (o cartão oferece "Enviar link de confirmação"); confirmado → credita (uma vez);
   - **51 Convidar amigos por e-mail**: sempre recusado (`USE_INVITE_FORM`); os pontos entram pelo `invite-friends`;
   - **Instagram (2, 52–57)**: credita como as ações de link (honra), inclusive o 57.

Se tudo passa, o servidor grava o cumprimento (`client_entries`, `status 1`) e soma os pontos em `clients.total_entries` num único `SaveChanges`. O que é gravado além disso:

| Tipo | Coluna | Valor |
|---|---|---|
| 7, 8, 22 | `entry_value` | Resposta aparada (`Trim`) |
| 4 | `entry_value` | Texto de consentimento atual da tarefa |
| 46 | `answer_data` | Retrato das respostas |
| Demais | — | Nada (`null`) |

Tentativas erradas não são gravadas.

### Limite de tentativas do código secreto

- **5 erros seguidos** por participante e tarefa bloqueiam novas tentativas por **10 minutos**.
- Durante o bloqueio, a resposta é `TOO_MANY_ATTEMPTS` com `retryAfterSeconds` (segundos até a próxima tentativa). O bloqueio é conferido **antes** da comparação, então nem o código certo passa enquanto ele vale.
- Um **acerto zera** a sequência de erros.
- O contador fica num `IMemoryCache` (singleton) com a chave `entry-secret-code:{clientId}:{entryId}`. Ele não é persistido: reiniciar a API zera os contadores. O cluster roda 1 réplica da API.

### Rate limit por IP

| Policy | Endpoint | Limite | Acima do limite |
|---|---|---|---|
| **`entry`** | `complete-entry` (todas as tarefas, inclusive pesquisa, newsletter e resgate do bônus) | **30 requisições por minuto por IP** (janela fixa) | `429` |
| **`entry-upload`** | `submit-entry` | **5 envios por minuto por IP** (janela fixa) | `429` |
| **`email`** | `send-confirmation`, `invite-friends` (e, na conta do organizador, `resend-confirmation` e `forgot-password`) | **10 por minuto por IP** (janela fixa), **um contador único** para as quatro rotas | `429` |
| **`auth`** | `confirm-email` (público e da conta) | 10 por minuto por IP | `429` |

As policies ficam em `backend/Viralt.Application/Startup.cs`. O limite de envios é mais baixo para proteger armazenamento e banda. A `email` é um limitador global que só conta as rotas marcadas com `[EmailRateLimit]`, por isso se soma à policy própria da rota. Os limites por participante (1 link por minuto) e por convite estão em [`EMAILS.pt-BR.md`](EMAILS.pt-BR.md#limites-de-envio).

### Respostas

Sucesso (`200`):

```json
{ "sucesso": true, "entriesEarned": 3, "totalEntries": 8, "completedAt": "2026-12-01T14:03:00" }
```

Recusa (`200` com `sucesso: false` e o campo `code`, que o frontend traduz pela chave `entryMethod.errors.<code>`):

| `code` | Quando |
|---|---|
| `invalid_request` | Corpo vazio |
| `client_not_found` | Token inválido (inclui o uso do `referral_token`) |
| `entry_not_found` | Tarefa inexistente ou de outra campanha |
| `campaign_closed` | Campanha não publicada, com status 3, 4 ou 5, antes de `startTime` ou depois de `endTime` |
| `entry_type_unavailable` | Tipo de ação não habilitado, ou ação de link (ou do Instagram com alvo) sem URL. No `submit-entry`, também tarefa que não é 5 nem 16 (inclusive as do Instagram) |
| `mandatory_pending` | Existe obrigatória cumprível não cumprida (nem em análise) e a tarefa não é obrigatória |
| `locked` | Total de pontos menor que `unlockAfterPoints` (com `pointsMissing`) |
| `SUBMISSION_PENDING` | Já existe envio em análise desta tarefa |
| `already_completed` | Tarefa não diária (ou "uma vez só") já cumprida |
| `already_completed_today` | Tarefa diária já cumprida hoje, no fuso da campanha |
| `TOO_MANY_ATTEMPTS` | Código secreto bloqueado após 5 erros seguidos (com `retryAfterSeconds`) |
| `WRONG_CODE` | Código secreto diferente do código do organizador |
| `INVALID_ANSWER` | Pergunta bônus com resposta vazia ou acima de 300 caracteres. No `submit-entry`, número do pedido acima de 100 caracteres |
| `INVALID_WALLET` | Endereço de carteira fora de 26–128 caracteres de `[A-Za-z0-9:_-]` |
| `REFERRAL_AUTOMATIC` | Indicar amigos: os pontos entram sozinhos quando um amigo se inscreve |
| `FILE_REQUIRED` | Enviar arquivo ou Compra manual pelo `complete-entry`, ou `submit-entry` sem arquivo |
| `FILE_TOO_LARGE` | `submit-entry` com arquivo acima de 10 MB |
| `INVALID_FILE_TYPE` | `submit-entry` com arquivo que não é JPG, PNG, WEBP, GIF ou PDF (pela assinatura) |
| `CONSENT_REQUIRED` | Newsletter sem `consent: true` |
| `EMAIL_REQUIRED` | Newsletter, fidelidade ou Confirmar e-mail com participante sem e-mail |
| `EMAIL_NOT_CONFIRMED` | Regra 4b (campanha que exige confirmação e participante não confirmado), ou Confirmar e-mail (50) antes de abrir o link |
| `USE_INVITE_FORM` | Convidar amigos por e-mail (51) pelo `complete-entry`: use o `invite-friends` |
| `INVALID_SURVEY` | Pesquisa com obrigatória sem resposta, opção ou pergunta desconhecida, cardinalidade errada ou texto inválido (com `erros`) |
| `LOYALTY_NOT_ELIGIBLE` | Bônus de fidelidade sem campanhas anteriores suficientes (mensagem fixa, sem números) |

Os códigos das rotas de e-mail (`send-confirmation`, `confirm-email`, `invite-friends`: `EMAIL_ALREADY_CONFIRMED`, `CONFIRMATION_RATE_LIMITED`, `INVALID_CONFIRMATION_LINK`, `CONFIRMATION_LINK_EXPIRED`, `CONFIRMATION_LINK_USED`, `SEND_FAILED`, `NO_INVITE_SENT` e os status por e-mail do convite) estão em [`EMAILS.pt-BR.md`](EMAILS.pt-BR.md).

Os códigos das features 008, 009 e 010 estão em maiúsculas; os antigos continuam em minúsculas. Exemplos:

```json
{ "sucesso": false, "code": "TOO_MANY_ATTEMPTS", "mensagem": "Too many wrong codes. Try again later", "retryAfterSeconds": 587 }
```

```json
{ "sucesso": false, "code": "INVALID_SURVEY", "mensagem": "Invalid survey answers", "erros": ["q1: …"] }
```

Acima do rate limit, a resposta é `429`, sem corpo `sucesso`.

### Envio de arquivo (`submit-entry`)

`POST api/Public/submit-entry` (anônimo, `multipart/form-data`, rate limit `entry-upload`), com os campos `token`, `entryId`, `file` (obrigatório nas tarefas 5 e 16) e `orderNumber` (opcional, até 100 caracteres, só na Compra manual). Tarefas de outros tipos, inclusive as do Instagram, são recusadas com `entry_type_unavailable`. O `RequestSizeLimit` do endpoint é 11 MB (acima disso, `413`).

Ordem das conferências nas tarefas 5 e 16:

1. Regras 1 a 8 do `complete-entry` (mesma ordem, com os estados de moderação);
2. tipo 5 ou 16, senão `entry_type_unavailable`;
3. arquivo presente, senão `FILE_REQUIRED`;
4. tamanho até 10 MB, senão `FILE_TOO_LARGE`;
5. número do pedido até 100 caracteres (aparado), senão `INVALID_ANSWER`. Ele vem **antes** da assinatura, para que nenhum arquivo seja gravado e depois recusado;
6. assinatura JPG, PNG, WEBP, GIF ou PDF (`%PDF-`), conferida no upload, senão `INVALID_FILE_TYPE`;
7. upload privado no S3 e gravação em `client_entries` com `status 2` e `entries_earned 0`.

```mermaid
flowchart TD
    s(["Participante envia o arquivo pelo cartão"]) --> rl{"Até 5 envios/min deste IP?"}
    rl -- não --> r429["HTTP 429"]
    rl -- sim --> rules{"Regras 1 a 8 do complete-entry<br/>(em análise bloqueia, recusado é ignorado)"}
    rules -- falha --> rr["Código da regra<br/>(ex.: SUBMISSION_PENDING)"]
    rules -- passa --> t{"Tarefa 5 ou 16?"}
    t -- não --> r1["entry_type_unavailable"]
    t -- sim --> f{"Arquivo presente?"}
    f -- não --> r2["FILE_REQUIRED"]
    f -- sim --> size{"Até 10 MB?"}
    size -- não --> r3["FILE_TOO_LARGE"]
    size -- sim --> order{"Número do pedido até 100 caracteres?"}
    order -- não --> r4["INVALID_ANSWER"]
    order -- sim --> sig{"Assinatura JPG, PNG, WEBP, GIF ou PDF?"}
    sig -- não --> r5["INVALID_FILE_TYPE"]
    sig -- sim --> up["Upload privado no S3<br/>submissions/{campaignId}/{guid}.{ext}"]
    up --> row["Grava client_entries<br/>status 2, entries_earned 0"]
    row --> ok(["sucesso: status 2, entriesEarned 0"])
```

Sucesso:

```json
{ "sucesso": true, "status": 2, "entriesEarned": 0, "totalEntries": 8, "completedAt": "2026-12-06T18:00:00" }
```

Falha do S3 responde `502` com mensagem genérica (como no upload de imagens). No navegador, o cartão confere tipo e tamanho antes de enviar (`accept="image/jpeg,image/png,image/webp,image/gif,application/pdf"`).

### Diagrama do cumprimento de tarefa

```mermaid
flowchart TD
    start(["Participante aciona o cartão<br/>(link, Já fiz, Fiz, Enviar, agenda, pesquisa, newsletter ou resgate)"]) --> rl{"Até 30 req/min deste IP?"}
    rl -- não --> r429["HTTP 429"]
    rl -- sim --> body{"Corpo presente?"}
    body -- não --> r0["invalid_request"]
    body -- sim --> client{"Token secreto válido?"}
    client -- não --> r1["client_not_found"]
    client -- sim --> entry{"Tarefa existe e é da mesma campanha?"}
    entry -- não --> r2["entry_not_found"]
    entry -- sim --> openc{"Campanha aberta?<br/>publicada, status fora de 3/4/5, dentro do período"}
    openc -- não --> r3["campaign_closed"]
    openc -- sim --> verif{"4b. Campanha exige e-mail confirmado,<br/>participante não confirmado<br/>e a tarefa não é a 50?"}
    verif -- sim --> r3b["EMAIL_NOT_CONFIRMED"]
    verif -- não --> type{"Tipo habilitado e,<br/>se for link ou Instagram com alvo, com URL?"}
    type -- não --> r4["entry_type_unavailable"]
    type -- sim --> mand{"Tarefa não obrigatória e há obrigatória<br/>cumprível pendente?<br/>(em análise conta como cumprida)"}
    mand -- sim --> r5["mandatory_pending"]
    mand -- não --> lock{"Total de pontos menor que unlockAfterPoints?"}
    lock -- sim --> r6["locked + pointsMissing"]
    lock -- não --> isref{"Indicar amigos (3) ou<br/>Convidar por e-mail (51)?"}
    isref -- sim --> answer
    isref -- não --> pend{"Envio em análise desta tarefa?"}
    pend -- sim --> rp["SUBMISSION_PENDING"]
    pend -- não --> prev{"Já cumprida antes?<br/>(recusadas ignoradas)"}
    prev -- não --> answer
    prev -- sim --> daily{"É diária e não é<br/>newsletter nem fidelidade?"}
    daily -- não --> r7["already_completed"]
    daily -- sim --> today{"Cumprida hoje no fuso da campanha?<br/>fallback America/Sao_Paulo"}
    today -- sim --> r8["already_completed_today"]
    today -- não --> answer{"Tipo da tarefa"}
    answer -- "8 Código secreto" --> blocked{"Bloqueado por tentativas?"}
    blocked -- sim --> r9["TOO_MANY_ATTEMPTS + retryAfterSeconds"]
    blocked -- não --> match{"Código confere?<br/>ignora caixa e espaços nas pontas"}
    match -- não --> fail["Soma 1 erro<br/>(5º erro bloqueia por 10 min)"]
    fail --> r10["WRONG_CODE ou TOO_MANY_ATTEMPTS"]
    match -- sim --> credit
    answer -- "7 Pergunta bônus" --> q{"Resposta de 1 a 300 caracteres?"}
    q -- não --> r11["INVALID_ANSWER"]
    q -- sim --> credit
    answer -- "22 Carteira" --> w{"26 a 128 caracteres de [A-Za-z0-9:_-]?"}
    w -- não --> r12["INVALID_WALLET"]
    w -- sim --> credit
    answer -- "3 Indicar amigos" --> r13["REFERRAL_AUTOMATIC"]
    answer -- "5 e 16 (envio)" --> r14["FILE_REQUIRED (use submit-entry)"]
    answer -- "4 Newsletter" --> nl{"Tem e-mail e consent = true?"}
    nl -- não --> r15["EMAIL_REQUIRED ou CONSENT_REQUIRED"]
    nl -- sim --> credit
    answer -- "46 Pesquisa" --> sv{"Respostas válidas?"}
    sv -- não --> r16["INVALID_SURVEY + erros"]
    sv -- sim --> credit
    answer -- "47 Fidelidade" --> ly{"Tem e-mail e N campanhas<br/>anteriores do mesmo dono?"}
    ly -- não --> r17["EMAIL_REQUIRED ou LOYALTY_NOT_ELIGIBLE"]
    ly -- sim --> credit
    answer -- "50 Confirmar e-mail" --> ce{"Tem e-mail e já confirmou?"}
    ce -- não --> r18["EMAIL_REQUIRED ou EMAIL_NOT_CONFIRMED"]
    ce -- sim --> credit
    answer -- "51 Convidar por e-mail" --> r19["USE_INVITE_FORM (use invite-friends)"]
    answer -- "Link, Instagram, 6 e 49 (honra)" --> credit["Grava client_entries (status 1; entry_value em 4, 7, 8 e 22;<br/>answer_data em 46) e soma clients.total_entries num único SaveChanges"]
    credit --> ok(["sucesso: entriesEarned, totalEntries, completedAt"])
```

### Estados da tarefa na página pública

O frontend (`frontend/src/Services/entryMethodState.ts`) reflete as mesmas regras para mostrar o estado de cada tarefa. Na página pública, cada tarefa é uma linha compacta (ícone, título, pontos, selos e estado); a coluna "Botão / texto de apoio" abaixo descreve o que aparece na linha ou, nas tarefas com formulário ou instruções, no painel que ela abre (veja [Layout da página pública](#layout-da-página-pública)). O primeiro estado que se aplica vence:

| Estado | Condição | Botão / texto de apoio |
|---|---|---|
| `pending` | Envio em análise (5 ou 16) sem aprovado. Vence até a campanha encerrada, porque a decisão ainda vem | "Em análise" (texto, não só cor), sem novo envio |
| `closed` | Campanha fora do período ou encerrada | Desabilitado, "Campanha encerrada" |
| `waitingEmail` | Campanha que exige confirmação, participante não confirmado e a tarefa não é a 50 (regra 4b) | Desabilitado com o motivo; aviso no topo com "Reenviar link" |
| `waitingMandatory` | Tarefa não obrigatória e existe obrigatória não cumprida | Desabilitado, "Conclua as tarefas obrigatórias primeiro" |
| `locked` | Total de pontos menor que o desbloqueio | Desabilitado com cadeado, "Faltam N pontos para liberar". Na indicação, o link fica escondido e o cartão explica que as indicações pontuam depois de liberar |
| `referralCapped` | Indicar amigos com o limite de indicações atingido | "Limite atingido" |
| `inviteCapped` | Convidar amigos por e-mail com o limite de convites atingido | Formulário fechado, lista de convites e contador |
| `doneToday` | Diária já cumprida hoje (fuso da campanha) | "Concluída hoje", "Disponível de novo amanhã" |
| `done` | Não diária já cumprida (aprovada) | "Concluída" |
| `rejected` | Último envio recusado | "Recusado: {motivo}" (texto puro), com novo envio |
| `available` | Caso contrário | Botão com o texto da ação (`entryActions.<key>.cta`), campo + envio, formulário da pesquisa, caixa de consentimento, seletor de arquivo, link de indicação ou, no Instagram, "Abrir no Instagram" + "Já fiz" |

Indicar amigos nunca fica "Concluída": o cartão conta as indicações que pontuaram (linhas aprovadas da tarefa) e fica `available` até o limite. Convidar amigos por e-mail funciona igual, contando os convites enviados.

O cartão Confirmar e-mail tem estados internos além de `available` e `done`: "link enviado" (reenviar após 60 s) e "sem e-mail" (não pode ser cumprida). Veja [`EMAILS.pt-BR.md`](EMAILS.pt-BR.md#confirmação-do-participante).

Um visitante não inscrito vê as linhas das tarefas sem as ações; ao tocar numa tarefa, é levado ao formulário de inscrição, com a dica "Inscreva-se para ganhar pontos".

---

## Segurança do código secreto

- O código fica em `campaign_entries.entry_value` e é **privado**:
  - o tipo GraphQL `CampaignEntryType` ignora `EntryValue` (junto de `ExternalProvider` e `ExternalEntryId`), então o código **nunca sai no GraphQL**, nem no schema público nem no admin;
  - a página pública e o widget nunca recebem o código.
- O organizador lê o código para editá-lo por **`GET api/CampaignEntry/list/{campaignId}`** (autenticado e filtrado pelo dono; outro dono recebe `404`).
- No construtor, o campo do código é do tipo senha, com o botão Mostrar/Ocultar. O resumo da tarefa recolhida mostra só "Código definido".
- A comparação é feita no servidor em **tempo constante**: os dois valores são aparados, convertidos para maiúsculas (invariante), passados por SHA-256 e comparados com `CryptographicOperations.FixedTimeEquals`. Nem o conteúdo nem o tamanho do código vazam pelo tempo de resposta. Um código em branco nunca confere.
- A força bruta é contida por dois limites: 5 erros seguidos por participante e tarefa bloqueiam por 10 minutos, e o `complete-entry` aceita até 30 requisições por minuto por IP.
- Só o código **acertado** fica guardado como resposta do participante. Tentativas erradas não são gravadas.

---

## Respostas para o organizador

O organizador vê as respostas das tarefas de **Pergunta bônus (7)**, **Código secreto (8)**, **Carteira de criptomoedas (22)** e **Pesquisa (46)** (`EntryActionTypes.AnswerTypes`).

### API

`GET api/Client/answers/{campaignId}`: autenticado e filtrado pelo dono. Campanha inexistente ou de outro organizador responde `404`.

```json
[
  { "clientId": 7, "entryId": 45, "entryType": 7, "entryTitle": "Qual seu sabor favorito?",
    "value": "Morango", "completedAt": "2026-12-06T15:00:00" },
  { "clientId": 7, "entryId": 60, "entryType": 46, "entryTitle": "Pesquisa rápida", "value": null,
    "answers": [ { "questionId": "q1", "question": "Qual produto você prefere?", "answer": ["Camiseta"] } ],
    "completedAt": "2026-12-06T18:00:00" }
]
```

- Vem de `client_entries` com o join nas tarefas da campanha, filtrado pelos tipos 7, 8, 22 (com `entry_value` preenchido) e 46 (com `answer_data`), ordenado por participante e data (`EntryAnswerService`).
- No tipo 46, `value` é nulo e `answers` traz o retrato de `answer_data` (texto da pergunta da época; `answer` é texto ou lista de opções).
- Tarefas de outros tipos ficam fora. Envios moderados têm tela própria (veja [Tela de participantes](#tela-de-participantes)); consentimentos da newsletter saem no CSV.

### Tela de participantes

Na lista de participantes da campanha (`ParticipantListPage`):

**Coluna Respostas e modal Respostas.** A coluna mostra a contagem de respostas de cada participante e um botão que abre o modal **Respostas** (`AnswersModal.tsx`):

- uma seção por tarefa com resposta, na ordem das tarefas, com o ícone e o nome da ação;
- a tarefa sem resposta aparece como **"Sem resposta"**;
- as respostas de uma tarefa diária aparecem da mais recente para a mais antiga, com data e hora;
- o endereço da carteira tem um botão para copiar; o código secreto aparece como "código aceito";
- a pesquisa mostra cada pergunta com a resposta (lista para múltipla escolha);
- **todo valor é exibido como texto puro** (nunca interpretado como HTML), inclusive respostas com `<script>`;
- em telas pequenas, o modal ocupa a tela inteira.

As respostas são carregadas sob demanda, sem pesar a listagem.

**Aba Envios (moderação).** Quando a campanha tem tarefa Enviar arquivo (5) ou Compra manual (16), ou já tem envios, a página ganha as abas **Participantes** e **Envios** (`?tab=envios`, `SubmissionsPanel.tsx`):

- selo com o número de envios em análise ("N em análise", em texto, não só cor) e filtro por estado (todos, em análise, aprovados, recusados);
- lista com participante, tarefa, data do envio, número do pedido, pontos e estado, dos mais recentes para os mais antigos;
- visualizador: a imagem é carregada por `fetch` autenticado (`clientService.getSubmissionFile` → Blob → `URL.createObjectURL`, revogado ao fechar); o PDF abre em nova aba a partir do Blob. O endereço do arquivo nunca aparece;
- **Aprovar** sem confirmação; **Recusar** abre um modal com o motivo opcional (até 300 caracteres); depois da decisão, o foco vai para o próximo pendente;
- `409` (já analisado ou tarefa removida) aparece como mensagem na tela.

As ações do Instagram não aparecem na aba Envios: os pontos delas entram na hora, sem moderação.

**Exportar newsletter (CSV).** Quando a campanha tem tarefa Newsletter (4), o botão **Exportar newsletter (CSV)** baixa o arquivo de `GET api/Client/newsletter/{campaignId}`. Sem consentimentos, a tela avisa que a lista está vazia.

A exportação das respostas em planilha ainda não faz parte desta versão.

---

## Publicação exige ao menos uma tarefa

Uma campanha só pode ser **publicada** se tiver ao menos um método de pontuar.

- `POST api/Campaign/insert` com `isPublished: true` é sempre recusado, porque uma campanha nova ainda não tem tarefas.
- `POST api/Campaign/update` com `isPublished: true`, numa campanha que **não estava publicada** e não tem tarefas, responde:

```json
{ "sucesso": false, "mensagem": "A campanha precisa de ao menos um método de pontuar para ser publicada." }
```

Campanhas antigas, já publicadas sem tarefas, continuam editáveis. Por isso o construtor cria a campanha com `isPublished: false`, salva as tarefas e os prêmios e só então publica com `update`.

**Agenda sem fim.** Publicar (`update` com `isPublished: true`) uma campanha **sem data de término** que tenha uma tarefa "Adicionar à agenda" **sem `eventEndAt`** é recusado com `PUBLISH_CALENDAR_WITHOUT_END`:

```json
{ "sucesso": false, "mensagem": "A ação \"Adicionar à agenda\" precisa do fim do evento ou da data de término da campanha." }
```

O erro do campo é `eventEndAt: informe o fim do evento ou a data de término da campanha`. A mesma regra vale ao salvar a tarefa (`insert`/`update` em `api/CampaignEntry`).

---

## Catálogo de ações

Os valores de `EntryActionType` são **fixos e nunca reutilizados**: ficam gravados como inteiro em `campaign_entries.entry_type`. No modal "Escolher ação" do construtor, as ações aparecem agrupadas por categoria (Instagram, Redes sociais, Engajamento, Compras, Outros); dentro de cada grupo, as disponíveis vêm primeiro. Só as disponíveis são selecionáveis; as demais aparecem com o selo "Em breve".

**Status nesta versão: 55 disponíveis de 57 (níveis 1, 2 e 3 e as 7 do Instagram), 2 "Em breve" (nível 4: só 14 e 15).**

| Valor | `EntryActionType` | Nome (pt) | Categoria | Nível | `kind` | Texto do botão (pt) | Status |
|---|---|---|---|---|---|---|---|
| 1 | `VisitPage` | Visitar página | Engajamento | 1 | `link` | Visitar página | **Disponível** |
| 2 | `InstagramFollow` | Seguir perfil | Instagram | Instagram | `instagram` | Seguir @marca | **Disponível** |
| 3 | `ReferAFriend` | Indicar amigos | Engajamento | 3 | `referral` | Indicar amigos (o cartão mostra o link, sem botão de cumprir) | **Disponível** |
| 4 | `NewsletterSubscription` | Assinar a newsletter | Engajamento | 3 | `newsletter` | Assinar a newsletter | **Disponível** |
| 5 | `UploadFile` | Enviar arquivo | Engajamento | 3 | `upload` | Enviar arquivo | **Disponível** |
| 6 | `CreateYourOwn` | Ação personalizada | Outros | 2 | `custom` | Fiz | **Disponível** |
| 7 | `BonusFormField` | Pergunta bônus | Engajamento | 2 | `question` | Responder | **Disponível** |
| 8 | `SecretCode` | Código secreto | Engajamento | 2 | `secretCode` | Enviar código | **Disponível** |
| 9 | `Facebook` | Facebook | Redes sociais | 1 | `link` | Curtir no Facebook | **Disponível** |
| 10 | `YouTube` | YouTube | Redes sociais | 1 | `link` | Inscrever-se no canal | **Disponível** |
| 11 | `TikTok` | TikTok | Redes sociais | 1 | `link` | Seguir no TikTok | **Disponível** |
| 12 | `X` | X (Twitter) | Redes sociais | 1 | `link` | Seguir no X | **Disponível** |
| 13 | `Pinterest` | Pinterest | Redes sociais | 1 | `link` | Seguir no Pinterest | **Disponível** |
| 14 | `ShopifyPurchase` | Compra na Shopify | Compras | 4 | — | — | Em breve |
| 15 | `WooCommercePurchase` | Compra no WooCommerce | Compras | 4 | — | — | Em breve |
| 16 | `ManualPurchase` | Compra manual | Compras | 3 | `purchase` | Enviar comprovante | **Disponível** |
| 17 | `Threads` | Threads | Redes sociais | 1 | `link` | Seguir no Threads | **Disponível** |
| 18 | `Twitch` | Twitch | Redes sociais | 1 | `link` | Seguir na Twitch | **Disponível** |
| 19 | `LinkedIn` | LinkedIn | Redes sociais | 1 | `link` | Seguir no LinkedIn | **Disponível** |
| 20 | `Telegram` | Telegram | Redes sociais | 1 | `link` | Entrar no Telegram | **Disponível** |
| 21 | `BlogComment` | Comentar no blog | Engajamento | 1 | `link` | Comentar no blog | **Disponível** |
| 22 | `CryptoWallet` | Carteira de criptomoedas | Outros | 2 | `wallet` | Informar carteira | **Disponível** |
| 23 | `Discord` | Discord | Redes sociais | 1 | `link` | Entrar no Discord | **Disponível** |
| 24 | `DownloadApp` | Baixar o app | Engajamento | 1 | `link` | Baixar o app | **Disponível** |
| 25 | `LeaveReview` | Deixar avaliação | Engajamento | 1 | `link` | Avaliar | **Disponível** |
| 26 | `Bluesky` | Bluesky | Redes sociais | 1 | `link` | Seguir no Bluesky | **Disponível** |
| 27 | `Kick` | Kick | Redes sociais | 1 | `link` | Seguir na Kick | **Disponível** |
| 28 | `Reddit` | Reddit | Redes sociais | 1 | `link` | Entrar na comunidade | **Disponível** |
| 29 | `Spotify` | Spotify | Redes sociais | 1 | `link` | Seguir no Spotify | **Disponível** |
| 30 | `SoundCloud` | SoundCloud | Redes sociais | 1 | `link` | Seguir no SoundCloud | **Disponível** |
| 31 | `Tumblr` | Tumblr | Redes sociais | 1 | `link` | Seguir no Tumblr | **Disponível** |
| 32 | `Medium` | Medium | Redes sociais | 1 | `link` | Seguir no Medium | **Disponível** |
| 33 | `Etsy` | Etsy | Outros | 1 | `link` | Visitar a loja | **Disponível** |
| 34 | `Eventbrite` | Eventbrite | Outros | 1 | `link` | Inscrever-se no evento | **Disponível** |
| 35 | `Rss` | Feed RSS | Outros | 1 | `link` | Assinar o feed | **Disponível** |
| 36 | `Patreon` | Patreon | Redes sociais | 1 | `link` | Apoiar no Patreon | **Disponível** |
| 37 | `Steam` | Steam | Redes sociais | 1 | `link` | Adicionar à lista de desejos | **Disponível** |
| 38 | `Snapchat` | Snapchat | Redes sociais | 1 | `link` | Seguir no Snapchat | **Disponível** |
| 39 | `Ebay` | eBay | Outros | 1 | `link` | Visitar a loja | **Disponível** |
| 40 | `Podcast` | Podcast | Redes sociais | 1 | `link` | Ouvir o podcast | **Disponível** |
| 41 | `Bandcamp` | Bandcamp | Redes sociais | 1 | `link` | Seguir no Bandcamp | **Disponível** |
| 42 | `Substack` | Substack | Redes sociais | 1 | `link` | Assinar no Substack | **Disponível** |
| 43 | `Crowdfunding` | Financiamento coletivo | Outros | 1 | `link` | Apoiar o projeto | **Disponível** |
| 44 | `ProductHunt` | Product Hunt | Outros | 1 | `link` | Votar no Product Hunt | **Disponível** |
| 45 | `Vimeo` | Vimeo | Redes sociais | 1 | `link` | Seguir no Vimeo | **Disponível** |
| 46 | `Survey` | Pesquisa | Engajamento | 3 | `survey` | Responder pesquisa | **Disponível** |
| 47 | `LoyaltyBonus` | Bônus de fidelidade | Outros | 3 | `loyalty` | Resgatar bônus | **Disponível** |
| 48 | `Goodreads` | Goodreads | Redes sociais | 1 | `link` | Seguir no Goodreads | **Disponível** |
| 49 | `AddToCalendar` | Adicionar à agenda | Engajamento | 2 | `calendar` | Adicionar à agenda | **Disponível** |
| 50 | `ConfirmEmail` | Confirmar e-mail | Engajamento | 3 | `confirmEmail` | Confirmar e-mail (o cartão mostra "Enviar link de confirmação") | **Disponível** |
| 51 | `EmailInvite` | Convidar amigos por e-mail | Engajamento | 3 | `emailInvite` | Convidar amigos (formulário de até 5 e-mails) | **Disponível** |
| 52 | `InstagramVisitProfile` | Visitar perfil | Instagram | Instagram | `instagram` | Visitar @marca | **Disponível** |
| 53 | `InstagramLike` | Curtir publicação | Instagram | Instagram | `instagram` | Curtir a publicação | **Disponível** |
| 54 | `InstagramComment` | Comentar em publicação | Instagram | Instagram | `instagram` | Comentar na publicação (com "Use a palavra: …") | **Disponível** |
| 55 | `InstagramTagFriends` | Marcar amigos | Instagram | Instagram | `instagram` | Comentar marcando N amigos | **Disponível** |
| 56 | `InstagramShare` | Compartilhar publicação | Instagram | Instagram | `instagram` | Compartilhar a publicação | **Disponível** |
| 57 | `InstagramPublishPost` | Publicar post | Instagram | Instagram | `instagram` | Publicar com #marca (mostra as hashtags e o @ a mencionar) | **Disponível** |

Os textos em inglês e espanhol ficam em `frontend/public/locales/{en,es}/translation.json`. O desenho dos botões e cartões está em `docs/design/entry-methods.md` (ações de e-mail em §11, Instagram em §12) e `docs/design/components.md` (cartões do nível 3 em §31–§33; cartões de e-mail, páginas de confirmação e aviso do painel em §34–§36; Instagram em §37–§39). As ações do Instagram usam o tile `primary` com o selo `faInstagram`, sem a cor de marca do Instagram.

O valor 3 (Indicar amigos) coincide com tarefas do seed antigo, que passam a funcionar como Indicar amigos sem limite. O valor 2 foi mantido na feature 011 (era "Seguir no Instagram", de link) e passou a ser **Seguir perfil**, para que as conclusões antigas continuem apontando para a mesma tarefa; tarefas antigas sem link seguem as regras de [tarefa de link sem URL](#ações-de-link), e as diárias viraram "uma vez só" (veja [Frequência](#frequência)).

---

## Como habilitar uma ação nova

Cada ação nova terá a própria especificação (campos próprios, verificação, texto do botão). Antes de começar, confira o nível da ação no [Mapa de complexidade](#mapa-de-complexidade). Os pontos de alteração no código são sempre estes:

| # | Onde | O que fazer | Responsável |
|---|---|---|---|
| 1 | `backend/Viralt.DTO/Campaign/EntryActionType.cs` (enum) | Usar o valor que já existe. Nunca renumerar nem reutilizar um valor | `dotnet-developer` |
| 2 | `EntryActionTypes`, no mesmo arquivo | **Ação de link**: incluir o tipo em `LinkTypes` (ele entra em `Enabled` automaticamente, e passam a valer a URL obrigatória e a honra). **Outra ação**: incluir em `Enabled`; se o cumprimento guardar a resposta do participante para o modal Respostas, incluir também em `AnswerTypes`; se os pontos dependerem da aprovação do organizador (envio pelo `submit-entry`, aba Envios), incluir em **`ModeratedTypes`**; se a ação nunca puder ser diária, incluir em **`OnceOnlyTypes`** (o validador recusa `daily: true` e o cumprimento a trata como "uma vez só"). Uma ação nova do Instagram entra em **`InstagramTypes`** (e em `InstagramProfileTypes` ou `InstagramPostTypes`, conforme o alvo) e é cumprida pelo `complete-entry`, como as demais de honra. Estar em `Enabled` libera o `insert`/`update` e o cumprimento | `dotnet-developer` |
| 3 | `backend/Viralt.Domain/Validators/CampaignEntryValidator.cs` | Ação de link: nada a fazer (o bloco `When(IsLink)` já cobre). Outra ação: adicionar um bloco `When(x => x.EntryType == (int)EntryActionType.<Tipo>, ...)` com as regras dos campos próprios, uma mensagem por campo (estruturas aninhadas, como a pesquisa, usam validadores filhos, por exemplo `EntrySurveyValidators.cs`). Regras que dependem da campanha ficam no `CampaignEntryService` (e no `CampaignService`, se afetarem a publicação) | `dotnet-developer` |
| 4 | `backend/Viralt.Domain/Services/EntryCompletionService.cs` | Se a ação conferir a entrada do participante, tratá-la em `CheckAnswer`, com um `code` de recusa novo em `EntryCompletionCodes` (`EntryCompletionResult.cs`). Ações moderadas passam pelo `EntrySubmissionService`. Ações de honra não precisam de mudança | `dotnet-developer` |
| 5 | `backend/Viralt.GraphQL/Types/CampaignEntryType.cs` e `ClientEntryType.cs` | Se a ação tiver um campo privado, garantir que ele está em `descriptor.Ignore(...)` (como `entryValue`, `fileKey`, `fileContentType` e `answerData`). Campos novos públicos são expostos explicitamente | `dotnet-developer` |
| 6 | `frontend/src/Services/entryActionCatalog.ts` | Ação de link: incluir o tipo em `LINK_TYPES` (espelho de `LinkTypes`). Outra ação: incluir em `ANSWER_KINDS` com o `kind` dela e, se guardar resposta, em `ANSWER_TYPES`; se for "uma vez só", o `kind` entra em `ONCE_ONLY_KINDS` (checkbox Diária desabilitado); se for moderada, em `MODERATED_KINDS`. `ENABLED_TYPES` é derivado de `LINK_TYPES` e `ANSWER_KINDS`. O `define()` preenche `kind`, `ctaKey` (`entryActions.<key>.cta`), `extraFields` (por `KIND_FIELDS`), `onceOnly` e `moderated`. Um `kind` novo entra em `EntryActionKind` (`frontend/src/types/entryAction.ts`), em `KIND_FIELDS` e no cartão (`Components/EntryMethodCard`). Campos novos entram em `EntryActionExtraField`, na validação (`entryMethodValidation.ts`) e no passo do construtor (`steps/EntriesStep.tsx`). Estados novos do cartão entram em `entryMethodState.ts`. Se for plataforma, incluir a cor em `PLATFORM_TOKEN` | `react-developer` |
| 7 | `frontend/public/locales/{pt,en,es}/translation.json` | Conferir `entryActions.<key>.name` e `defaultLabel` e adicionar **`entryActions.<key>.cta`** (texto do botão), `urlPlaceholder` (ações de link), os rótulos e dicas dos campos novos, os estados novos e os erros novos em `entryMethod.errors.<code>`, nos três idiomas | `react-developer` |
| 8 | Testes | Cobrir validador, `EntryCompletionService` (e `EntrySubmissionService`, se moderada), GraphQL (campo privado fora), catálogo (contagem de disponíveis), validação, cartão e estados no frontend | `qa-developer` |

Se a ação precisar de uma coluna nova em `campaign_entries` ou `client_entries`, ela entra por migration EF Core, seguindo as convenções do banco (`snake_case`, `timestamp without time zone` para datas, `jsonb` para estruturas lidas e gravadas inteiras), como fizeram a `AddEntryEventDates` e a `AddLevel3EntryMethods`.

---

## Fluxo de criação em 7 passos

O construtor de campanhas (`CampaignBuilderPage`) segue esta ordem:

| # | Passo | Opcional | Conteúdo |
|---|---|---|---|
| 1 | Informações básicas | Não | **Marca** (obrigatória, primeiro campo; fixa depois de publicada ou com participantes), título, slug, descrição, imagem, tipo da campanha, datas e fuso, senha |
| 2 | **Métodos de pontuar** | Não | Lista de tarefas (veja abaixo) |
| 3 | Prêmios | Não | Lista de prêmios |
| 4 | Login | Sim | Campos pedidos na inscrição (nome, e-mail, telefone) e "Exigir confirmação de e-mail" (com ela ligada, "E-mail obrigatório" fica ligado e travado). Padrão: nome e e-mail obrigatórios, sem verificação |
| 5 | Aparência | Sim | Cores, tema e demais campos visuais. O logo vem da marca (somente leitura, com "Editar marca") |
| 6 | Configurações | Sim | Rastreamento, e-mail de boas-vindas, proteção (VPN e países), termos, redirecionamento |
| 7 | Revisar e publicar | — | Resumo de cada passo com o atalho "Editar", pendências e o botão Publicar |

```mermaid
flowchart LR
    s1["1. Informações básicas"] --> s2["2. Métodos de pontuar"]
    s2 --> s3["3. Prêmios"]
    s3 --> s4["4. Login<br/>(opcional)"]
    s4 --> s5["5. Aparência<br/>(opcional)"]
    s5 --> s6["6. Configurações<br/>(opcional)"]
    s6 --> s7["7. Revisar e publicar"]
```

- Os passos opcionais têm o selo "Opcional" e nunca bloqueiam o botão "Próximo". Se forem pulados, valem os padrões.
- **Pendências que impedem a publicação**: marca não escolhida, título vazio, nenhuma tarefa, tarefa inválida (incluindo tarefa de link sem URL, agenda sem fim numa campanha sem término, newsletter sem texto de consentimento, envio de arquivo sem instrução e pesquisa inválida) e nenhum prêmio (em campanha de sorteio). Cada pendência é um link para o passo correspondente.

### Passo "Métodos de pontuar"

1. Sem tarefas, o passo explica que o participante ganha pontos cumprindo tarefas e mostra o botão **Adicionar método de pontuar**.
2. O botão abre o modal **Escolher ação**, com o catálogo agrupado por categoria, o ícone e a cor de cada plataforma e a busca por nome. Com uma tarefa de indicação, de confirmação de e-mail ou de convite por e-mail já adicionada, a ação correspondente aparece desabilitada com "Já adicionada".
3. Escolher uma ação adiciona um item à lista com Rótulo (texto padrão da ação), Pontos, Diária, Obrigatória e Liberar após N pontos, mais os campos próprios do tipo (veja [Campos próprios por tipo](#campos-próprios-por-tipo)). "Liberar após N pontos" fica desabilitado quando Obrigatória está marcada. Diária fica desabilitada em Indicar amigos, Newsletter, Bônus de fidelidade, Confirmar e-mail e Convidar amigos por e-mail, e oculta em Seguir perfil, Curtir publicação, Comentar em publicação e Marcar amigos ("Uma vez por participante"); Obrigatória, em Indicar amigos e Convidar amigos por e-mail.
4. As ações do Instagram pedem só os campos da ação (link da publicação, palavra exigida, mínimo de amigos, hashtags), sem opção de verificação. Seguir perfil e Visitar perfil não pedem perfil: mostram o Instagram da marca ("Esta tarefa sempre usa o perfil da marca."). O link é validado ao sair do campo.
5. No topo do passo, uma faixa mostra de qual marca vêm os perfis e links ("Perfis e links vêm da marca {marca}", com "Editar marca"). Tarefas de rede e Visitar página têm o grupo **Destino da tarefa** ("Perfil da marca"/"Site da marca" × "Link de conteúdo"; veja [Perfil da marca × link de conteúdo](#perfil-da-marca--link-de-conteúdo)), com a URL resolvida em modo somente leitura ou o aviso de perfil ausente.
6. O código secreto é um campo de senha com o botão Mostrar/Ocultar.
7. A Pesquisa tem um editor de perguntas: adicionar, reordenar e remover perguntas e opções, escolher o tipo (texto, escolha única, múltipla escolha) e marcar a pergunta como obrigatória.
8. Cada item tem os botões Subir, Descer e Remover. Remover uma tarefa já salva pede confirmação. Uma tarefa nova vem recolhida; o resumo da tarefa recolhida mostra o link (ações de link) ou "Perfil da marca · {endereço}" (ou o selo "Falta perfil na marca"), a pergunta, "Código definido", a rede, a data do evento, "Sem limite" / "Até N indicações", o início do texto de consentimento ou da instrução de envio, "Comprovante" (+ "com número do pedido"), "N perguntas", "Quem participou de N campanha(s)" ou, no Instagram, o alvo (`@marca` ou "Publicação") e a contagem "N concluídos".
9. Erros e avisos aparecem junto do campo: link inválido, link que não é da marca (`URL_NOT_FROM_BRAND`), perfil ausente na marca (`BRAND_PROFILE_MISSING`), perfil ou publicação que não é do Instagram, campo obrigatório vazio, texto longo demais, fim do evento antes do início, pontos menores que 1, limite ou mínimo fora da faixa, pergunta ou opção inválida e desbloqueio inalcançável (só aviso).

---

## Preview da página da campanha

Em todos os passos, o organizador vê um preview da página pública, montado a partir dos dados **ainda não salvos** (campanha, prêmios e tarefas na ordem da lista).

- O preview usa o mesmo componente da página pública (`CampaignPageView`) em `mode="preview"`. Os botões, os campos de resposta, o formulário da pesquisa, a caixa de consentimento, o seletor de arquivo e o link de indicação ficam inertes: o preview não chama a API, não cria inscrições, não envia arquivos e não credita pontos.
- O preview mostra sempre o layout de celular no estado de visitante: cada tarefa aparece como linha compacta (ícone, título, pontos e selos), sem painéis abertos, e nada é clicável. Tarefas de link sem URL aparecem no preview, mas não na página pública.
- **Telas a partir de 1280 px**: o preview fica numa coluna fixa à direita do formulário, dentro de uma moldura de celular de 375 px.
- **Telas menores**: o botão **Ver preview** abre o preview num modal em tela cheia. O modal fecha com `Esc` ou com o botão Fechar, e o foco volta ao botão.
- As alterações aparecem no preview em até 1 segundo.

No painel, o ícone de olho da lista de campanhas abre a página pública (`/c/:slug`) em nova aba.

### Layout da página pública

A página pública (`CampaignPageView`) usa um layout compacto (feature 012). O desenho completo está em [`docs/design/campaign-page-layout.md`](design/campaign-page-layout.md).

- **Colunas pela largura do contêiner da página**, não da janela: uma coluna abaixo de 896 px; duas colunas a partir de 896 px, com a página limitada a 1152 px. O topo (capa com a contagem regressiva) ocupa as duas colunas; a coluna da esquerda tem a inscrição ou o progresso e as tarefas; a da direita, os prêmios, o ranking (ou os ganhadores) e os termos. A ordem de leitura e de teclado é a mesma em qualquer largura.
- **Tarefas em linhas compactas**: ícone, título, pontos, selos e estado. Tarefas de link têm o botão na própria linha; tarefas com formulário ou instruções abrem como acordeão, uma de cada vez, sem perder o texto já digitado.
- **Visitante**: vê 4 tarefas e o botão "Ver todas as N tarefas", sem ações até se inscrever.
- **Concluídas**: a partir de 3 tarefas concluídas (não diárias), elas vão para o grupo recolhido "Concluídas (N)". Com tudo concluído, a lista fica atrás de "Ver tarefas concluídas (N)".
- **Conteúdo resumido**: a descrição é cortada em 3 linhas com "Ver mais"; o vídeo do YouTube abre num modal ("Assistir ao vídeo"); os prêmios aparecem em linhas (3 no celular, 5 no desktop, mais "Ver todos"); o ranking mostra 3 ou 5 posições e "Ver os N primeiros"; os termos ficam numa única linha.
- **Barra fixa no celular**: depois que o cartão de inscrição ou de progresso sai da tela, aparece uma barra no rodapé com "Participar agora" (visitante) ou com os pontos e "Próxima tarefa" (inscrito), que leva à próxima tarefa disponível, obrigatórias primeiro.
- **Campanha encerrada**: aviso "Inscrições encerradas"; havendo ganhadores, a lista de ganhadores (nome e prêmio, só campos públicos) substitui o ranking. **Campanha pausada**: "A participação está pausada no momento."

Com 9 tarefas e 5 prêmios, a página caiu de 5215 para 2149 px de altura no celular e de 5031 para 1333 px no desktop.

---

## Referência para desenvolvimento

### API do organizador (`api/CampaignEntry` e `api/Client`, autenticadas e filtradas pelo dono)

| Método | Rota | Descrição |
|---|---|---|
| GET | `/api/CampaignEntry/list/{campaignId}` | Lista as tarefas da campanha, **incluindo o código secreto** (`entryValue`), para o construtor, com `stats: { approved, pending, rejected }` em cada tarefa, `useBrandProfile` e o `targetUrl` já resolvido pela marca |
| POST | `/api/CampaignEntry/insert` | Cria uma tarefa (`BRAND_PROFILE_MISSING` / `URL_NOT_FROM_BRAND` nas regras da marca) |
| POST | `/api/CampaignEntry/update` | Altera uma tarefa |
| POST | `/api/CampaignEntry/reorder` | Grava a ordem das tarefas |
| DELETE | `/api/CampaignEntry/delete/{id}` | Remove uma tarefa (os cumprimentos são mantidos) |
| GET | `/api/Client/answers/{campaignId}` | Respostas dos participantes nas tarefas 7, 8, 22 e 46 |
| GET | `/api/Client/submissions/{campaignId}?status=2` | Envios das tarefas 5 e 16 (`EntrySubmissionInfo[]`, sem a chave do arquivo), mais recentes primeiro; `status` opcional (1, 2 ou 3) |
| GET | `/api/Client/submission-file/{clientEntryId}` | Conteúdo do arquivo (proxy autenticado do S3), `inline`, `nosniff`, `private, no-store`. Falha do S3 → `502` |
| POST | `/api/Client/submissions/{clientEntryId}/approve` | Em análise → aprovado; soma os pontos atuais da tarefa. Já decidido ou tarefa removida → `409` |
| POST | `/api/Client/submissions/{clientEntryId}/reject` | Corpo `{ "reason": "Foto ilegível" }` (opcional, até 300; mais longo → `400`). Em análise → recusado |
| GET | `/api/Client/newsletter/{campaignId}` | CSV dos consentimentos da newsletter (`newsletter-{campaignId}.csv`) |

Outro dono, em qualquer rota, recebe `404`.

Exemplos de corpo de `insert`/`update`:

```json
{
  "entryId": 0, "campaignId": 12, "entryType": 2,
  "title": "Siga-nos no Instagram", "entries": 3,
  "daily": false, "mandatory": false, "unlockAfterPoints": 0,
  "targetUrl": "@exemplo", "sortOrder": 0
}
```

A resposta devolve `"targetUrl": "https://www.instagram.com/exemplo/"`. Marcar amigos:

```json
{
  "entryId": 0, "campaignId": 12, "entryType": 55,
  "title": "Marque 2 amigos", "entries": 3,
  "daily": false, "mandatory": false, "unlockAfterPoints": 0,
  "targetUrl": "https://www.instagram.com/p/C1a2B3c4D5e/?igsh=xyz",
  "minMentions": 2, "sortOrder": 1
}
```

Nas ações do Instagram, `requireVerification` pode ser omitido: o servidor grava sempre `false`.

```json
{
  "entryId": 0, "campaignId": 12, "entryType": 8,
  "title": "Digite o código secreto", "entries": 5,
  "daily": false, "mandatory": false, "unlockAfterPoints": 0,
  "entryValue": "VIRALT2026", "instructions": "O código foi divulgado na live de sexta.",
  "sortOrder": 1
}
```

```json
{
  "entryId": 0, "campaignId": 12, "entryType": 49,
  "title": "Adicione o evento à sua agenda", "entries": 1,
  "daily": false, "mandatory": false, "unlockAfterPoints": 0,
  "entryLabel": "Live do sorteio", "eventStartAt": "2026-12-20T22:00:00", "eventEndAt": "2026-12-20T23:00:00",
  "sortOrder": 2
}
```

```json
{
  "entryId": 0, "campaignId": 12, "entryType": 3,
  "title": "Indique seus amigos", "entries": 3,
  "daily": false, "mandatory": false, "unlockAfterPoints": 0,
  "referralLimit": 2, "sortOrder": 3
}
```

```json
{
  "entryId": 0, "campaignId": 12, "entryType": 46,
  "title": "Pesquisa rápida", "entries": 2,
  "daily": false, "mandatory": false, "unlockAfterPoints": 0,
  "instructions": "Leva menos de um minuto.",
  "survey": { "questions": [
    { "id": "q1", "text": "Qual produto você prefere?", "kind": "single", "required": true,
      "options": [ { "id": "o1", "text": "Camiseta" }, { "id": "o2", "text": "Boné" } ] }
  ] },
  "sortOrder": 4
}
```

### API pública

| Método | Rota | Descrição |
|---|---|---|
| POST | `/api/Public/register` | Inscrição (aceita `language`: `pt`, `en` ou `es`, idioma dos e-mails). Com `?ref=` válido, registra a indicação e, se houver tarefa 3 liberada para quem indicou, credita os pontos dela; numa campanha que exige confirmação, o crédito espera o `confirm-email` do amigo. Envia boas-vindas e/ou o link de confirmação e marca o convite por e-mail como inscrito. A resposta não muda |
| POST | `/api/Public/complete-entry` | Cumpre uma tarefa (anônimo, com o token secreto; campos opcionais `entryValue`, `consent`, `surveyAnswers`). Rate limit `entry`: 30/min por IP, `429` acima disso |
| POST | `/api/Public/submit-entry` | Envia arquivo das tarefas 5 e 16 (anônimo, multipart: `token`, `entryId`, `file`, `orderNumber`). Não aceita tipos do Instagram (`entry_type_unavailable`). Rate limit `entry-upload`: 5/min por IP, `429` acima disso |
| POST | `/api/Public/send-confirmation` | `{ token }`: envia o link de confirmação (1/min por participante). Rate limit `email` |
| POST | `/api/Public/confirm-email` | `{ code }`: confirma o e-mail, credita a tarefa 50 e a indicação adiada. Sempre `200`. Rate limit `auth` |
| POST | `/api/Public/invite-friends` | `{ token, entryId, emails[] }` (1 a 5): convites da tarefa 51, com status por e-mail. Rate limit `email` |

Contratos e respostas das três rotas de e-mail: [`EMAILS.pt-BR.md`](EMAILS.pt-BR.md#referência-para-desenvolvimento).

Exemplo de corpo de `insert` da tarefa 51:

```json
{
  "entryId": 0, "campaignId": 12, "entryType": 51,
  "title": "Convide seus amigos por e-mail", "entries": 2,
  "daily": false, "mandatory": false, "unlockAfterPoints": 0,
  "referralLimit": 10, "sortOrder": 5
}
```

### GraphQL

- **Admin**: `campaignById(campaignId) { campaignEntries { entryId entryType title entries daily mandatory unlockAfterPoints sortOrder targetUrl icon entryLabel instructions eventStartAt eventEndAt referralLimit minPreviousCampaigns surveyData minMentions requireVerification } }`, filtrado pelo dono.
- **Público**: `campaign(slug) { campaignEntries { … os mesmos campos … } }`.
- **`surveyData`** é uma **string JSON** com a definição da pesquisa (na API REST, o mesmo conteúdo é o objeto `survey`).
- **Nunca expostos** (em nenhum schema): `entryValue` (código secreto), `externalProvider` e `externalEntryId` da tarefa; `fileKey`, `fileContentType` e `answerData` do cumprimento.
- **Participante**: `myEntries(token)` devolve todas as linhas de cumprimento (`entryId`, `completedAt`, `entriesEarned`, `status`, `rejectionReason`). Uma tarefa diária pode ter várias linhas; Indicar amigos tem uma linha por indicação creditada e Convidar amigos por e-mail, uma por convite enviado.
- **`myParticipant(token) { emailVerified }`**: se o participante já confirmou o e-mail nesta campanha (feature 010). Carregado junto de `myEntries`.
- **`myInvites(token) { maskedEmail createdAt registered }`** (feature 010): convites enviados pelo participante, com o e-mail **parcialmente oculto** (`f1***@x.com`); o e-mail completo do convidado nunca sai.

### Dados

```mermaid
erDiagram
    campaigns ||--o{ campaign_entries : "tem"
    campaigns ||--o{ clients : "tem"
    clients ||--o{ client_entries : "cumpre"
    campaign_entries ||--o{ client_entries : "é cumprida em"
    clients ||--o{ referrals : "indica"
    campaign_entries |o--o{ referrals : "pontua"
    clients ||--o{ email_confirmation_tokens : "confirma"
    users ||--o{ email_confirmation_tokens : "confirma"
    clients ||--o{ email_invites : "convida"
    campaigns ||--o{ email_invites : "tem"
    campaign_entries |o--o{ email_invites : "pontua"

    campaign_entries {
        bigint entry_id PK
        bigint campaign_id FK
        int entry_type
        varchar title
        int entries
        bool daily
        bool mandatory
        int unlock_after_points
        int sort_order
        varchar target_url "link (nível 1), link opcional (6), perfil (2, 52, 57) ou publicação (53-56) do Instagram"
        varchar entry_label "pergunta (7), rede (22), evento (49), consentimento (4), rótulo do pedido (16), palavra (54), hashtags (57)"
        varchar entry_value "código secreto (8), privado"
        varchar instructions "instrução (5, 6, 16), dica (8), introdução (46)"
        timestamp event_start_at "início do evento (49)"
        timestamp event_end_at "fim do evento (49)"
        int referral_limit "limite de indicações (3) ou convites que pontuam (51)"
        int min_previous_campaigns "mínimo de campanhas anteriores (47)"
        jsonb survey_data "perguntas da pesquisa (46)"
        int min_mentions "mínimo de amigos marcados (55)"
        bool require_verification "sempre false no Instagram"
        bool use_brand_profile "alvo = perfil/site da marca (014)"
    }
    clients {
        bigint client_id PK
        bigint campaign_id FK
    }
    client_entries {
        bigint client_entry_id PK
        bigint client_id FK
        bigint entry_id FK
        timestamp completed_at
        int entries_earned "0 em análise ou recusado"
        int status "1 aprovado, 2 em análise, 3 recusado"
        varchar entry_value "resposta (7, 8, 22), consentimento (4), pedido (16)"
        varchar file_key "chave privada no S3 (5, 16)"
        varchar file_content_type "tipo detectado (5, 16)"
        varchar rejection_reason "motivo da recusa"
        timestamp reviewed_at "data da decisão"
        jsonb answer_data "retrato das respostas (46)"
    }
    referrals {
        bigint referral_id PK
        bigint campaign_id FK
        bigint referrer_client_id FK
        bigint referred_client_id FK
        bigint entry_id FK "tarefa 3 que pontuou, nulo se não pontuou"
        int bonus_entries_awarded "pontos creditados ou 0"
        timestamp created_at
    }
    email_confirmation_tokens {
        bigint token_id PK
        int purpose "1 conta, 2 participante"
        bigint user_id FK "quando purpose = 1"
        bigint client_id FK "quando purpose = 2"
        varchar email "normalizado no pedido"
        varchar token_hash "SHA-256 do código, único"
        timestamp created_at
        timestamp expires_at "created_at + 24 h"
        timestamp used_at "uso único ou substituído"
    }
    email_invites {
        bigint invite_id PK
        bigint campaign_id FK
        bigint client_id FK "quem convidou"
        bigint entry_id FK "tarefa 51"
        varchar email "normalizado, único por campanha"
        timestamp created_at
        bigint registered_client_id "amigo inscrito, nulo até lá"
    }
```

- `client_entries` é 1:N com `campaign_entries`: uma tarefa diária gera uma linha por dia cumprido, e Indicar amigos, uma linha por indicação creditada. Há um índice em `(client_id, entry_id)`.
- `client_entries.status` já existia (padrão 1); todas as linhas anteriores à feature 009 são "aprovado". Linhas em análise ou recusadas não somam em `clients.total_entries`.
- `referrals.entry_id` tem o FK `fk_campaign_entry_referral` (`ClientSetNull`).
- `completed_at`, `reviewed_at`, `event_start_at` e `event_end_at` são gravados em UTC (`timestamp without time zone`). A comparação de "mesmo dia" converte para o fuso da campanha.
- Feature 010 (migration `AddTransactionalEmails`): `email_confirmation_tokens` guarda só o hash do código do link; `email_invites` tem índice único `ux_email_invites_campaign_email` em `(campaign_id, email)` (um convite por e-mail por campanha). Colunas novas: `clients.email_verified_at`, `clients.language` e `users.email_confirmed_at` (preenchida com `created_at` nas contas que já existiam). `clients.email_verified` já existia e passou a ser usada.
- Feature 011 (migration `InstagramEntryMethods`): coluna `campaign_entries.min_mentions` (`integer null`) e o ajuste de dados `UPDATE campaign_entries SET daily = false WHERE entry_type = 2 AND daily = true`. `campaign_entries.require_verification` já existia e fica sempre `false` nos tipos do Instagram.
- Feature 014 (migration `Brands`): coluna `campaign_entries.use_brand_profile` (`boolean not null`, padrão `false`); com `true`, `target_url` fica nulo e o alvo vem da marca da campanha. A migration converteu as tarefas 2/52 que apontavam para o perfil copiado para a marca (veja [`MARCAS.pt-BR.md`](MARCAS.pt-BR.md#migração-dos-dados-existentes)).

### Arquivos principais

| Camada | Arquivo |
|---|---|
| Catálogo e conjuntos (`LinkTypes`, `AnswerTypes`, `ModeratedTypes`, `OnceOnlyTypes`, `InstagramTypes`, `Enabled`) e `ClientEntryStatus` | `backend/Viralt.DTO/Campaign/EntryActionType.cs` |
| Rede ↔ tipo de tarefa ↔ domínios (feature 014) | `backend/Viralt.DTO/Brand/BrandNetworks.cs` |
| Regras da marca nas tarefas (`BelongsToBrand`, `ResolveTargetUrl`) | `backend/Viralt.Domain/Services/BrandUrlRules.cs` (aplicadas por `CampaignEntryService`) |
| Códigos de recusa | `backend/Viralt.DTO/Campaign/EntryCompletionResult.cs` |
| Regras de arquivo (10 MB, pasta `submissions/`) | `backend/Viralt.DTO/Storage/SubmissionFileRules.cs` |
| Validação | `backend/Viralt.Domain/Validators/CampaignEntryValidator.cs`, `EntrySurveyValidators.cs` |
| Regras de cumprimento, código secreto, tentativas, pesquisa, newsletter, fidelidade e crédito de indicação | `backend/Viralt.Domain/Services/EntryCompletionService.cs` |
| Envio de arquivo e moderação | `backend/Viralt.Domain/Services/EntrySubmissionService.cs` |
| Normalização de perfil e publicação do Instagram | `backend/Viralt.Domain/Utils/InstagramUrl.cs` |
| Contagens por tarefa (`stats`) | `backend/Viralt.DTO/Campaign/EntryStatsInfo.cs`, `backend/Viralt.Domain/Services/CampaignEntryService.cs`, `backend/Viralt.Infra/Repository/CampaignEntryRepository.cs` |
| Exportação da newsletter (CSV) | `backend/Viralt.Domain/Services/NewsletterExportService.cs` |
| Registro de indicação | `backend/Viralt.Domain/Services/ReferralService.cs` |
| Regras que dependem da campanha (agenda sem fim, uma indicação por campanha) | `backend/Viralt.Domain/Services/CampaignEntryService.cs` |
| Respostas para o organizador | `backend/Viralt.Domain/Services/EntryAnswerService.cs` |
| Publicação | `backend/Viralt.Domain/Services/CampaignService.cs` |
| Upload privado e leitura do S3 (`UploadSubmissionAsync`, `OpenReadAsync`) | `backend/Viralt.Infra/AppServices/ImageAppService.cs` |
| Contagem de campanhas anteriores (fidelidade) | `backend/Viralt.Infra/Repository/ClientRepository.cs` |
| Confirmação de e-mail do participante e e-mails da inscrição | `backend/Viralt.Domain/Services/EmailConfirmationService.cs` |
| Convites por e-mail (tipo 51) e máscara do e-mail | `backend/Viralt.Domain/Services/EmailInviteService.cs`, `backend/Viralt.Domain/Utils/EmailMasker.cs` |
| Rate limits `entry`, `entry-upload` e `email` (`[EmailRateLimit]`) e `IMemoryCache` | `backend/Viralt.Application/Startup.cs`, `EmailRateLimitAttribute.cs` |
| Endpoints | `backend/Viralt.API/Controllers/PublicController.cs`, `ClientController.cs`, `CampaignEntryController.cs` |
| GraphQL (campos privados fora; `myParticipant`, `myInvites`) | `backend/Viralt.GraphQL/Types/CampaignEntryType.cs`, `ClientEntryType.cs`, `backend/Viralt.GraphQL/Public/PublicQuery.cs` |
| Migrations | `backend/Viralt.Infra/Migrations/20261206205712_AddEntryEventDates.cs`, `20261207012520_AddLevel3EntryMethods.cs`, `20261207042152_AddTransactionalEmails.cs`, `20261207173035_InstagramEntryMethods.cs` |
| Catálogo (frontend: `kind`, `ctaKey`, `onceOnly`, `moderated`, cores) | `frontend/src/Services/entryActionCatalog.ts` |
| Estados do cartão e visibilidade de link sem URL | `frontend/src/Services/entryMethodState.ts` |
| Evento de agenda (`.ics` e Google Agenda) | `frontend/src/Services/calendarLinks.ts` |
| Validação do construtor | `frontend/src/Services/entryMethodValidation.ts` |
| Cartão da tarefa e formulário de resposta | `frontend/src/Components/EntryMethodCard/index.tsx`, `AnswerForm.tsx` |
| Cartões de e-mail (50 e 51) | `frontend/src/Components/EntryMethodCard/ConfirmEmailCard.tsx`, `InviteFriendsForm.tsx` |
| Página de confirmação do participante | `frontend/src/Pages/ConfirmParticipantEmailPage` |
| Modal de respostas | `frontend/src/Pages/ParticipantListPage/AnswersModal.tsx` |
| Aba Envios (moderação) | `frontend/src/Pages/ParticipantListPage/SubmissionsPanel.tsx` |
| Especificações das features | `specs/005-campaign-entry-methods/`, `specs/008-simple-entry-methods/`, `specs/009-level3-entry-methods/`, `specs/010-transactional-emails/`, `specs/011-instagram-entry-methods/` |
| E-mails, modelos, links e limites | [`EMAILS.pt-BR.md`](EMAILS.pt-BR.md) |
