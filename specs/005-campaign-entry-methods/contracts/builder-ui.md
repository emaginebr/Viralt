# Contrato de UI: construtor, preview e página pública

## 1. Passos do construtor (`CampaignBuilderPage`)

| # | id | Rótulo (pt) | Opcional | Conteúdo |
|---|---|---|---|---|
| 1 | `basic` | Informações básicas | não | título, slug, descrição, imagem, tipo da campanha, datas e fuso, senha |
| 2 | `entries` | Métodos de pontuar | não | lista de tarefas (abaixo) |
| 3 | `prizes` | Prêmios | não | lista atual de prêmios |
| 4 | `login` | Login | sim | nome, e-mail e telefone obrigatórios; verificação de e-mail. Padrão: nome e e-mail obrigatórios, sem verificação |
| 5 | `appearance` | Aparência | sim | campos atuais de aparência |
| 6 | `settings` | Configurações | sim | rastreamento, e-mail de boas-vindas, proteção (VPN e países), termos, redirecionamento |
| 7 | `review` | Revisar e publicar | — | resumo por passo com "Editar", pendências e botão Publicar |

- Os passos opcionais exibem o selo "Opcional", e "Próximo" nunca é bloqueado por eles.
- As pendências que bloqueiam a publicação são: título vazio, nenhuma tarefa, tarefa inválida e
  nenhum prêmio (se o tipo for sorteio). Cada pendência é um link que leva ao passo.

### Passo "Métodos de pontuar"

- Estado vazio: texto explicando que o participante ganha pontos cumprindo tarefas, e o botão
  **Adicionar método de pontuar**.
- O botão abre um **modal "Escolher ação"** com as ações agrupadas por categoria (Redes sociais,
  Engajamento, Compras, Outros), cada uma com ícone e nome. Só "Visitar página" é selecionável; as
  demais ficam `aria-disabled` com o selo "Em breve".
- Escolher uma ação adiciona um item (`<fieldset>`) à lista com:
  - **Rótulo** (`title`), pré-preenchido com "Visite nosso site";
  - **Pontos** (`entries`), número ≥ 1, padrão 1;
  - **URL** (só VisitPage), `type="url"`;
  - **Diária**, checkbox, "Pode ser feita uma vez por dia";
  - **Obrigatória**, checkbox, "O participante precisa cumprir esta antes das outras";
  - **Liberar após N pontos**, número ≥ 0, padrão 0, desabilitado se Obrigatória estiver marcada.
- Ações por item: Subir, Descer (botões com `aria-label`) e Remover (com confirmação se a tarefa já
  estiver salva).
- Avisos inline (`aria-describedby`):
  - URL inválida;
  - pontos < 1;
  - desbloqueio maior que a soma dos pontos das demais tarefas ("esta tarefa nunca será liberada"),
    só como aviso.

## 2. Preview

- O componente `CampaignPageView` em `mode="preview"`: os botões das tarefas e da inscrição ficam
  inertes, sem chamadas à API, e o preview inteiro é marcado como somente leitura.
- Em ≥ 1280 px, o preview fica numa coluna à direita do formulário, dentro de uma moldura de celular
  de 375 px de largura, `position: sticky`, com o título "Preview" e a região
  `aria-label="Preview da página da campanha"`.
- Abaixo de 1280 px, o botão **Ver preview** (fixo no rodapé do passo) abre um `Modal` em tela
  cheia. O modal fecha com `Esc` ou com o botão Fechar, e o foco volta ao botão.
- O preview reflete todos os campos dos passos 1 a 6 que aparecem na página pública.

## 3. Página pública (`/c/:slug`) e `CampaignPageView`

- Coluna única `max-w-xl` centralizada em todas as larguras.
- Ordem das seções:
  1. hero (imagem e título);
  2. status e contador;
  3. inscrição, ou progresso ("Você tem N pontos");
  4. **Tarefas**;
  5. prêmios;
  6. ranking;
  7. termos.
- Cartão de tarefa (`EntryMethodCard`): ícone, rótulo, "+N pontos", selos (Obrigatória, Diária) e um
  botão de ação de largura total, com ≥ 44 px de altura.

| Estado | Botão | Texto de apoio |
|---|---|---|
| `available` | "Visitar página" (habilitado) | — |
| `done` | desabilitado, ícone ✓ "Concluída" | — |
| `doneToday` | desabilitado, "Concluída hoje" | "Disponível de novo amanhã" |
| `locked` | desabilitado, ícone de cadeado | "Faltam N pontos para liberar" |
| `waitingMandatory` | desabilitado | "Conclua as tarefas obrigatórias primeiro" |
| `closed` | desabilitado | "Campanha encerrada" |

- Visitante não inscrito: o botão leva o foco ao formulário de inscrição e mostra a dica "Inscreva-se
  para ganhar pontos".
- Clique em "Visitar página": abre `targetUrl` em nova aba no próprio clique, depois credita, e anuncia
  "+N pontos" via `aria-live`.

## 4. Lista de campanhas

O ícone de olho abre `/c/{slug}` em nova aba, com `aria-label` "Abrir página pública de {título} (abre
em nova aba)".

## 5. i18n

Todas as chaves novas existem em pt, en e es:

| Grupo | Chaves |
|---|---|
| `campaignBuilder.steps` | `entries`, `login`, `settings` |
| `campaignBuilder.entries` | todas |
| `campaignBuilder.login` | todas |
| `campaignBuilder.preview` | todas |
| `entryActions.<key>` | `name` e `defaultLabel` |
| `entryActions.categories` | todas |
| `entryMethod.state` | todas |
| `entryMethod.errors.<code>` | todas |
