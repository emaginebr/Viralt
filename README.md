<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/design/brand/viralt-logo@2x.png">
    <img src="docs/design/brand/viralt-logo-light@2x.png" alt="Viralt" width="240">
  </picture>
</p>

# Viralt - Plataforma de campanhas virais

![.NET](https://img.shields.io/badge/.NET-8-blue)
![React](https://img.shields.io/badge/React-18-blue)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-16-blue)

## Visão geral

**Viralt** é uma plataforma de campanhas virais para marcas, criadores de conteúdo e empresas: sorteios, concursos, ações de engajamento e widgets embarcáveis, inspirada no SweepWidget. O organizador escolhe um **plano** (Gratuito, Basic, Business ou Enterprise), cadastra suas **marcas** (logo, site, e-mail e perfis nas redes sociais), cria campanhas nelas, define os **métodos de pontuar** (tarefas que dão pontos ao participante), publica a página pública (`/c/:slug`) ou o widget (`/widget/:slug`), acompanha os participantes e sorteia os ganhadores.

### Fluxo de criação de campanha

```mermaid
flowchart LR
    m(["Marca<br/>(cadastrada antes)"]) --> s1
    s1["1. Informações básicas<br/>(escolha da marca)"] --> s2["2. Métodos de pontuar"]
    s2 --> s3["3. Prêmios"]
    s3 --> s4["4. Login<br/>(opcional)"]
    s4 --> s5["5. Aparência<br/>(opcional)"]
    s5 --> s6["6. Configurações<br/>(opcional)"]
    s6 --> s7["7. Revisar e publicar"]
```

Os passos opcionais podem ser pulados (valem os padrões). Em todos os passos, um preview mostra a página pública como o participante vai vê-la, sem gravar nada. A publicação exige marca, título, ao menos um método de pontuar válido e, em sorteios, ao menos um prêmio. Detalhes em [`docs/METODOS_DE_PONTUAR.pt-BR.md`](docs/METODOS_DE_PONTUAR.pt-BR.md) e [`docs/MARCAS.pt-BR.md`](docs/MARCAS.pt-BR.md).

O projeto tem uma API **.NET 8** (Clean Architecture, EF Core 9, PostgreSQL, GraphQL com HotChocolate) e um frontend **React 18 + TypeScript** (Vite 6, Tailwind CSS 4). A produção roda no cluster Kubernetes da emagine.

---

## 🚀 Funcionalidades

- 💳 **Planos e pagamento** - tabela de preços na página principal (seção "Planos") e página "Plano e pagamentos" (`/account/plan`). Quatro planos mensais: **Gratuito** (R$ 0: 1 campanha, 1 marca, sem time, Instagram só "visitar perfil", sem MCP, selo "Feito com Viralt"), **Basic** (R$ 49,90: 10 campanhas, 3 marcas, time ilimitado, todas as ações de rede social), **Business** (R$ 99,90, destaque: campanhas ilimitadas, 10 marcas, MCP) e **Enterprise** (R$ 199,90: tudo ilimitado, MCP). Pagamento no próprio site por PIX (QR Code e copia e cola), boleto (linha digitável e PDF) ou cartão de crédito, com cartão salvo opcional para as renovações. Upgrade na hora com crédito proporcional; downgrade e cancelamento valem no fim do período já pago. Renovação não paga mantém o plano por 7 dias de tolerância e depois a conta volta ao Gratuito, sem apagar nada. Acima do limite, a API responde `403` `PLAN_LIMIT_REACHED` e o painel oferece o upgrade. Veja [`docs/PLANOS.pt-BR.md`](docs/PLANOS.pt-BR.md)
- 🏢 **Marcas** - item "Marcas" no menu do painel. A marca guarda nome, logo, site, e-mail de contato (opcionalmente público) e um perfil por rede social (27 redes) mais até 10 links extras (App Store, avaliação…). Toda campanha pertence a uma marca e mostra os dados atuais dela na página pública e no widget; o número de marcas e de campanhas depende do plano da conta. Tarefas de perfil usam o perfil da marca e links de conteúdo precisam ser do site ou dos perfis dela (`URL_NOT_FROM_BRAND`), então uma marca não serve para várias empresas. A marca só troca em campanha não publicada e sem participantes; marca com campanhas não pode ser excluída. E-mails aos participantes saem como "{marca} via Viralt", com resposta para o e-mail da marca. As contas existentes ganharam uma marca na migração, sem mudar as páginas. Veja [`docs/MARCAS.pt-BR.md`](docs/MARCAS.pt-BR.md)
- 👥 **Times** - item "Time" no menu da conta (`/team`). Cada conta tem o próprio time e pode ser membro de times de outras contas. O dono convida por e-mail (7 dias, uso único, só aquele e-mail, até 30 por dia) ou por link (1 a 30 dias, limite de usos opcional, URL mostrada uma vez); quem aceita (`/invite/:token`, com e-mail confirmado) lê todas as marcas e campanhas do time, sem dados pessoais dos participantes. O dono libera gravação por membro e por marca (editar a marca e as campanhas dela, participantes, moderação e sorteio); excluir marca e gerenciar o time continuam só dele. O time faz parte dos planos pagos, sem limite de membros; se o dono volta ao Gratuito, os membros perdem o acesso até ele voltar a um plano pago (o vínculo fica guardado). Campanhas criadas por membros pertencem ao dono da marca. Listas mostram o selo "Time de {dono}". Veja [`docs/TIMES.pt-BR.md`](docs/TIMES.pt-BR.md)
- 🎯 **Construtor de campanhas em 7 passos** - Informações básicas (com a escolha da marca) → Métodos de pontuar → Prêmios → Login (opcional) → Aparência (opcional) → Configurações (opcional) → Revisar e publicar, com preview da página pública ao lado do formulário (ou em tela cheia no celular)
- ✅ **Métodos de pontuar** - o participante ganha pontos cumprindo tarefas; cada ponto é uma entrada no sorteio e soma no ranking. Cada tarefa tem rótulo, pontos, diária, obrigatória e desbloqueio após N pontos, com as regras garantidas pelo servidor. Das 57 ações do catálogo, 55 estão disponíveis: 35 de link (Visitar página, Facebook, YouTube, TikTok, Discord, Spotify e outras redes e plataformas, por sistema de honra), 5 com resposta (código secreto conferido no servidor, pergunta bônus, ação personalizada, carteira de criptomoedas e adicionar à agenda), 6 do nível 3 (indicar amigos com pontos automáticos e limite opcional, assinar a newsletter com consentimento, enviar arquivo e compra manual com moderação do organizador, pesquisa de até 10 perguntas e bônus de fidelidade) 2 de e-mail (confirmar e-mail por link e convidar amigos por e-mail, com pontos por convite enviado) e 7 do Instagram (seguir perfil, visitar perfil, curtir, comentar, marcar amigos, compartilhar e publicar post), cada uma com frequência coerente (seguir, curtir, comentar e marcar amigos só uma vez); o participante toca em "Abrir no Instagram", depois em "Já fiz", e os pontos entram na hora (sistema de honra). O Instagram não informa quem segue, curtiu ou compartilhou, então a verificação automática fica para o futuro. Só Shopify e WooCommerce continuam "Em breve". Publicar exige ao menos uma tarefa. Veja [`docs/METODOS_DE_PONTUAR.pt-BR.md`](docs/METODOS_DE_PONTUAR.pt-BR.md)
- 🖼️ **Upload de imagens** - logo (da marca), capa (também usada como `og:image`), imagem de fundo e imagem de cada prêmio são enviadas como arquivo (JPG, PNG, GIF ou WEBP, até 5 MB, tipo detectado pelo conteúdo), sem campo de link. O fundo tem modo (Cobrir, Repetir em mosaico, Fixa ao rolar) e camada (Nenhuma, Leve, Média, Forte), com o conteúdo sempre sobre superfícies sólidas. Arquivos trocados ou removidos são apagados do S3 ao salvar. Veja [`docs/IMAGENS.pt-BR.md`](docs/IMAGENS.pt-BR.md)
- 📱 **Página pública compacta** - `/c/:slug` em uma coluna abaixo de 896 px e em duas colunas a partir daí (escolhidas pela largura do contêiner da página): inscrição ou progresso e tarefas à esquerda; prêmios, ranking (ou ganhadores, com a campanha encerrada) e termos à direita. As tarefas são linhas compactas com o estado de cada uma (disponível, concluída, bloqueada, aguardando obrigatória, em análise, recusada); as que têm formulário abrem como acordeão, as concluídas são agrupadas e, no celular, uma barra fixa leva à inscrição ou à próxima tarefa. Uma página com 9 tarefas e 5 prêmios caiu de 5215 para 2149 px no celular e de 5031 para 1333 px no desktop. O ícone de olho no painel abre a página. Veja [`docs/design/campaign-page-layout.md`](docs/design/campaign-page-layout.md)
- 👥 **Participantes e indicação** - inscrição pela página pública, pontos por tarefa cumprida e link de indicação `?ref=` com o código público do participante (a indicação só pontua pela tarefa "Indicar amigos"; não há mais ponto fixo). Na lista de participantes, o organizador vê as respostas de cada um (pergunta bônus, código secreto, carteira e pesquisa) e exporta em CSV quem assinou a newsletter
- 🛡️ **Moderação** - aba Envios na lista de participantes: o organizador abre o arquivo ou comprovante (guardado com ACL privada e servido só por proxy autenticado), aprova ou recusa com motivo; os pontos entram só na aprovação e a recusa permite reenviar. Cada tarefa mostra quantos concluíram, estão pendentes ou foram recusados
- 🏆 **Sorteio de ganhadores** - seleção e notificação por e-mail (MailerSend)
- 🤖 **Servidor MCP e tokens de acesso** - o organizador opera a conta por assistentes de IA (Claude Code, Claude Desktop, Cursor, VS Code ou outro cliente MCP) com 59 ferramentas: marcas, time, campanhas, tarefas, campos, prêmios, imagens, participantes, moderação, sorteio, números, desempenho e consulta do plano e dos pagamentos. O MCP faz parte dos planos Business e Enterprise; nos demais, criar e usar tokens é recusado (`403` `PLAN_LIMIT_REACHED`). O acesso é por token pessoal (`vrt_pat_…`) criado em Conta > Tokens de acesso, com expiração de 1 hora a 366 dias, até 10 ativos, revogação imediata e aviso por e-mail 7 dias antes de expirar. A tela ensina a conectar cada assistente. O MCP roda em container próprio (`viralt-mcp`), sem banco e sem secrets, como cliente da API: mesmas regras, mesmos erros e só os dados que o dono do token pode ver (os dele e os dos times de que participa). Veja [`docs/MCP.pt-BR.md`](docs/MCP.pt-BR.md)
- ✉️ **E-mails transacionais** - 15 e-mails montados a partir de modelos versionados (`backend/Viralt.Infra/EmailTemplates/`, HTML + texto, pt/en/es): boas-vindas e confirmação da conta, redefinição de senha, aviso de senha alterada, confirmação de e-mail e boas-vindas do participante, convite de amigo, aviso ao ganhador, aviso de token de acesso perto de expirar, convite para o time e os 5 de plano e pagamento (pagamento confirmado, renovação disponível, pagamento em atraso, volta ao Gratuito e assinatura cancelada). A linha de divulgação do Viralt no rodapé dos e-mails aos participantes só aparece em campanhas de contas no Gratuito. Links de confirmação de 24 h e uso único (só o hash fica no banco). E-mails aos participantes de campanhas com marca saem como "{marca} via Viralt", com reply-to no e-mail de contato da marca. Sem o e-mail confirmado, o organizador não usa o sistema: toda a API do painel, o GraphQL admin e o MCP respondem `403` `EMAIL_NOT_CONFIRMED`, exceto ler e editar o próprio perfil, trocar a senha e confirmar/reenviar a confirmação; o painel mostra só a tela `/account/confirm-email` (reenviar, corrigir e-mail, sair), e as campanhas já publicadas continuam no ar. Trocar o e-mail volta a exigir a confirmação. A opção "Exigir confirmação de e-mail" da campanha recusa tarefas até o participante confirmar e adia a indicação até o amigo confirmar. Limites de envio por IP, por participante e por conta; falha do provedor nunca derruba cadastro, inscrição nem troca de senha. Pré-visualização dos modelos só em Development. Veja [`docs/EMAILS.pt-BR.md`](docs/EMAILS.pt-BR.md)
- 📊 **Painel e desempenho** - dashboard com métricas das campanhas; lista de campanhas com filtro por marca (combinado com busca e status, guardado na URL); página da campanha com a mesma prévia do construtor e dois gráficos: cadastros por dia (no fuso da campanha, dias zerados incluídos) e tarefas com mais retorno (conclusões aprovadas, pontos e participantes distintos; desqualificados e envios pendentes ou recusados não contam). Veja [`docs/DESEMPENHO.pt-BR.md`](docs/DESEMPENHO.pt-BR.md)
- 🔐 **Contas de organizador** - cadastro com confirmação de e-mail (exigida para usar o painel), login, edição de perfil, troca e recuperação de senha, com JWT Bearer. Cada organizador vê só as próprias marcas e campanhas e as dos times de que participa
- 🌐 **Idiomas** - português, inglês e espanhol (pt, en, es)
- ♿ **Acessibilidade** - painel auditado com axe (WCAG 2.1 AA), registro em [`specs/004-constitution-transition/a11y.md`](specs/004-constitution-transition/a11y.md)

---

## 🛠️ Tecnologias

### Backend
- **.NET 8** - API REST (`Viralt.API`) e worker (`Viralt.BackgroundService`)
- **EF Core 9 + Npgsql** - acesso ao PostgreSQL, migrations em `Viralt.Infra`
- **HotChocolate** - GraphQL (`Viralt.GraphQL`)
- **ModelContextProtocol.AspNetCore** - servidor MCP (`Viralt.Mcp`, Streamable HTTP em `/mcp`)
- **JWT Bearer (HS256)** - autenticação própria, senhas com hash PBKDF2

### Frontend
- **React 18 + TypeScript 5**, **Vite 6**, **Tailwind CSS 4** com o design system "Viralt — noite em ascensão", em tema escuro e derivado da logomarca (veja [Identidade visual](#-identidade-visual))
- **Radix UI**, **sonner**, **FontAwesome**, **i18next**
- **Fredoka** (títulos) e **Figtree** (texto), auto-hospedadas via `@fontsource-variable`

### Integrações
- **MailerSend** - e-mails transacionais (conta, senha, participante, convites e ganhadores), detalhados em [`docs/EMAILS.pt-BR.md`](docs/EMAILS.pt-BR.md)
- **S3** - armazenamento de imagens (bucket `emagine`, prefixo `viralt/`, chaves `campaigns/{userId}/{guid}.{ext}`), detalhado em [`docs/IMAGENS.pt-BR.md`](docs/IMAGENS.pt-BR.md)
- **Asaas** - pagamentos dos planos (PIX, boleto, cartão de crédito e assinatura mensal) pela API REST v3, Sandbox no ambiente local e Produção no cluster, detalhado em [`docs/PLANOS.pt-BR.md`](docs/PLANOS.pt-BR.md)

### Testes
- **xUnit + Moq** - `backend/Viralt.Tests`
- **Vitest + Testing Library** - `frontend/src/test`

### DevOps
- **Docker** (no WSL2) e **Docker Compose** para o ambiente local
- **Kubernetes** (DigitalOcean) com Kustomize, **GHCR** e **GitHub Actions**

---

## 🎨 Identidade visual

A identidade do Viralt nasce da logomarca ([`docs/viralt-logo.png`](docs/viralt-logo.png)) e vale para o site inteiro: home, autenticação, painel, construtor, modais, página pública e widget. Ela substituiu a direção "Bilhete Premiado" da feature 003.

- **Tema escuro único**, sem alternância: fundo noite violeta `#120B1F`, superfícies em degraus (`#1C1330`, `#271B40`, `#2E2249`) e texto claro `#F5F0FF`.
- **Paleta amostrada da logo**: magenta `#FF4F9A` para ação (`primary`), violeta `#7B2CF0` como contraponto (`secondary`) e âmbar `#FDB022` para pontos e conquistas (`accent`). O gradiente da logo (âmbar → laranja → magenta → violeta) é a assinatura em bordas, faixas e destaques.
- **Tipografia**: Fredoka nos títulos e Figtree no texto corrido.
- **Logo e variantes**: logo completa para fundo escuro (escrita branca), variante para fundo claro (escrita escura, só em exceções como o fundo claro escolhido pelo organizador), símbolo "V" isolado para espaços pequenos, favicon e ícones do manifest.
- **Acessibilidade**: todas as combinações de texto e fundo passam WCAG 2.1 AA e o foco do teclado é visível em todos os fundos.
- **Personalização por campanha**: a cor principal, a cor de fundo e a fonte do organizador continuam valendo na página pública, no widget e no preview, com contraste automático.
- **Construtor responsivo**: o layout dos 7 passos se reorganiza por container query (faixas `narrow`, `medium` e `wide`), sem rolagem horizontal de 320 a 1920 px.

No frontend, só existem as cores do tema (a paleta padrão do Tailwind está desligada). Telas novas usam os componentes de `frontend/src/Components/ui/` e os tokens (`bg-primary`, `text-foreground`, `bg-surface`...), nunca cores avulsas.

| Documento | Conteúdo |
|---|---|
| [`docs/design/README.md`](docs/design/README.md) | Visão geral do pacote de design e mockups |
| [`docs/design/tokens.md`](docs/design/tokens.md) | Paleta, papéis das cores, gradientes, tipografia, raios, sombras e tabela de contraste |
| [`docs/design/theme.css`](docs/design/theme.css) | `@theme` do Tailwind 4 (copiado para `frontend/src/styles/theme.css`) |
| [`docs/design/brand/README.md`](docs/design/brand/README.md) | Variantes da logo, ícones, área de respiro, tamanho mínimo e regras de uso |
| [`docs/design/components.md`](docs/design/components.md) | Componentes base no tema escuro, `BrandLogo` e stepper do construtor |
| [`docs/design/builder-layout.md`](docs/design/builder-layout.md) | Layout do construtor por container query |
| [`docs/design/archive/bilhete-premiado/`](docs/design/archive/bilhete-premiado/) | Direção anterior, arquivada como histórico |

---

## 📁 Estrutura do projeto

```
Viralt/
├── backend/                 # Solução .NET (Viralt.sln, Viralt.* e Dockerfile)
├── frontend/                # App React + Vite (Dockerfile e nginx.conf)
├── deploy/k8s/              # Manifestos Kubernetes (bootstrap/ e viralt/)
├── .github/workflows/       # Pipelines (deploy-prod.yml)
├── docs/                    # Documentação (design system e logo em docs/design/)
├── specs/                   # Especificações das features (Spec Kit)
├── SQL/                     # Backups do banco
├── iLanding/                # Template estático de landing page
├── docker-compose.yml       # Ambiente local (banco, API, web e MCP)
├── .env.example             # Modelo de variáveis do docker-compose.yml
└── README.md                # Este arquivo
```

---

## 🏗️ Arquitetura

```mermaid
flowchart LR
    user(["Organizador ou participante"])
    ai(["Assistente de IA<br/>(cliente MCP)"])

    subgraph Frontend
        web["viralt-web<br/>React + nginx"]
    end

    subgraph Backend
        api["viralt-api<br/>.NET 8 REST + GraphQL"]
        mcp["viralt-mcp<br/>servidor MCP"]
    end

    subgraph Dados
        db[("PostgreSQL")]
    end

    subgraph Externos
        mail["MailerSend"]
        s3["S3"]
        pay["Asaas<br/>(pagamentos)"]
    end

    user -->|HTTPS| web
    web -->|"/api e /graphql"| api
    ai -->|"/mcp + token vrt_pat_"| mcp
    mcp -->|"REST e /graphql<br/>(repassa o token)"| api
    api -->|EF Core| db
    api -->|HTTPS| mail
    api -->|HTTPS| s3
    api -->|HTTPS| pay
    pay -->|"webhook /api/webhooks/payments"| api
```

O frontend chama a API na mesma origem: no cluster, o Ingress envia `/api`, `/graphql` e `/health` para a API e o resto para o nginx do frontend. No ambiente local, o `nginx.conf` da imagem web faz o proxy de `/api/` e `/graphql` para o container `viralt-api`. O `/mcp` vai para o `viralt-mcp` (no cluster, por um Ingress próprio; no ambiente local, na porta 5100), que não tem banco nem secrets e chama a API com o token do assistente.

---

## 📖 Documentação adicional

| Documento | Descrição |
|---|---|
| [`frontend/README.md`](frontend/README.md) | Detalhes do frontend: scripts, variáveis, estrutura e build |
| [`docs/design/README.md`](docs/design/README.md) | Design system "Viralt — noite em ascensão" (tema escuro, paleta da logo, Fredoka + Figtree) |
| [`docs/METODOS_DE_PONTUAR.pt-BR.md`](docs/METODOS_DE_PONTUAR.pt-BR.md) | Métodos de pontuar: campos, ações de link, com resposta, do nível 3 (indicação, moderação de envios, pesquisa, newsletter e fidelidade) de e-mail (confirmar e-mail e convidar amigos) e do Instagram (sistema de honra com "Abrir no Instagram" + "Já fiz"), regras de cumprimento, mapa de complexidade do catálogo, respostas, envios e exportação para o organizador e fluxo de criação em 7 passos |
| [`docs/PLANOS.pt-BR.md`](docs/PLANOS.pt-BR.md) | Planos e pagamento: preços, limites por plano, contratação por PIX, boleto e cartão, cartão salvo, troca de plano e cancelamento, renovação, inadimplência e tolerância, webhook e conciliação, e-mails, MCP, endpoints, códigos de erro, configuração e cadastro do webhook |
| [`docs/MARCAS.pt-BR.md`](docs/MARCAS.pt-BR.md) | Marcas: conceito, limite do plano, dados, perfis por rede e links extras, perfil da marca × link de conteúdo nas tarefas, troca e exclusão, página pública, e-mails, migração, endpoints, códigos de erro e MCP |
| [`docs/TIMES.pt-BR.md`](docs/TIMES.pt-BR.md) | Times: convites por e-mail e por link, papéis (dono, gravação, leitura), matriz de acesso, e-mail confirmado obrigatório, time nos planos pagos, endpoints, códigos de erro, MCP e configuração |
| [`docs/MCP.pt-BR.md`](docs/MCP.pt-BR.md) | Servidor MCP e tokens de acesso: arquitetura, tokens, como conectar cada assistente, as 61 ferramentas, MCP nos planos Business e Enterprise, limites, erros, logs e regra de manutenção |
| [`docs/DESEMPENHO.pt-BR.md`](docs/DESEMPENHO.pt-BR.md) | Desempenho da campanha: cadastros por dia e tarefas com mais retorno, regras de contagem, fuso, período, endpoint, ferramenta MCP, página da campanha com prévia e filtro por marca |
| [`docs/E2E.pt-BR.md`](docs/E2E.pt-BR.md) | Teste E2E do fluxo completo: homologação × produção (`GET api/environment`), atalho de confirmação de e-mail só para testes e suas proteções, supressão de e-mails do domínio de testes, as 7 etapas, como rodar localmente e contra o cluster, secrets, relatório, dados deixados no ambiente, "Encerrar campanha" e checklist de promoção a produção |
| [`docs/EMAILS.pt-BR.md`](docs/EMAILS.pt-BR.md) | E-mails transacionais: os 15 modelos (inclui o convite para o time e os de plano e pagamento), linha "Viralt" no rodapé conforme o plano, bloqueio de conta não confirmada, pasta de modelos e como editar, links e validade, confirmação da conta e do participante, campanha que exige confirmação, convites por e-mail, limites de envio, falhas do provedor e configuração |
| [`docs/IMAGENS.pt-BR.md`](docs/IMAGENS.pt-BR.md) | Upload de imagens (logo da marca, capa, fundo, prêmio): formatos, endpoint, armazenamento no S3, regras ao salvar, limpeza, modo e camada do fundo |
| [`docs/ESPECIFICACAO_SWEEPWIDGET_CLONE.md`](docs/ESPECIFICACAO_SWEEPWIDGET_CLONE.md) | Especificação funcional da plataforma |
| [`deploy/k8s/README.md`](deploy/k8s/README.md) | Deploy e operação no cluster Kubernetes |
| [`specs/004-constitution-transition/a11y.md`](specs/004-constitution-transition/a11y.md) | Auditoria de acessibilidade do painel |

---

## ⚙️ Configuração

### Ambiente local com Docker Compose

```bash
cp .env.example .env
```

Preencha o `.env`. As principais variáveis são:

| Variável do `.env` | Vira na API | Descrição |
|---|---|---|
| `DB_NAME`, `DB_USER`, `DB_PASSWORD`, `DB_PORT` | `ConnectionStrings__ViraltContext` | Banco PostgreSQL do compose |
| `JWT_SECRET` | `Jwt__Secret` | Chave do JWT, com **32 bytes ou mais**. A API não sobe sem ela. Gere com `openssl rand -base64 48` |
| `FRONTEND_BASE_URL` | `Frontend__BaseUrl` | Base de todos os links dos e-mails (confirmação, redefinição de senha, indicação e convite) |
| `DB_MIGRATE_ON_STARTUP` | `Database__MigrateOnStartup` | `true` aplica as migrations pendentes ao subir a API |
| `MAILERSEND_*` | `MailerSend__*` | Envio de e-mail |
| `S3_BUCKET_NAME`, `S3_PREFIX`, `S3_REGION`, `S3_SERVICE_URL`, `S3_PUBLIC_BASE_URL` | `S3__BucketName`, `S3__Prefix`, `S3__Region`, `S3__ServiceUrl`, `S3__PublicBaseUrl` | Armazenamento de imagens no DigitalOcean Spaces. Os padrões já vêm preenchidos (bucket `emagine`, prefixo `viralt/`, região `nyc3`, endpoint `https://nyc3.digitaloceanspaces.com`, URL pública `https://emagine.nyc3.digitaloceanspaces.com`) |
| `VIRALT_S3_ACCESS_KEY`, `VIRALT_S3_SECRET_KEY` | `S3__AccessKey`, `S3__SecretKey` | Credenciais do S3 (secrets, só no `.env`). Não há S3 falso ou local: o ambiente local grava no bucket real, sob `viralt/`, então as chaves são necessárias para enviar imagens. Os nomes antigos `S3_ACCESS_KEY` / `S3_SECRET_KEY` ainda são aceitos como fallback. Veja [`docs/IMAGENS.pt-BR.md`](docs/IMAGENS.pt-BR.md#configuração) |
| `API_PORT`, `APP_PORT`, `VITE_API_URL` | — | Portas publicadas e URL da API usada no build do frontend |
| `MCP_PORT` | — | Porta publicada do servidor MCP (padrão `5100`) |
| `MCP_PUBLIC_URL` | `Mcp__PublicUrl` | Endereço do MCP mostrado na tela "Tokens de acesso" (padrão `http://localhost:5100/mcp`) |
| `TEAMS_EMAIL_INVITE_DAYS`, `TEAMS_MAX_EMAIL_INVITES_PER_DAY`, `TEAMS_LINK_INVITE_MAX_DAYS` | `Teams__EmailInviteDays`, `Teams__MaxEmailInvitesPerDay`, `Teams__LinkInviteMaxDays` | Limites dos convites do time (padrões `7`, `30`, `30`). Membros, marcas e campanhas vêm do plano. Veja [`docs/TIMES.pt-BR.md`](docs/TIMES.pt-BR.md#configuração) |
| `VIRALT_PAYMENT_API_KEY`, `VIRALT_PAYMENT_WEBHOOK_TOKEN`, `VIRALT_SECRET_ENCRYPTION_KEY` | `Asaas__ApiKey`, `Asaas__WebhookToken`, `Security__SecretEncryptionKey` | Pagamentos no **Sandbox** do Asaas (secrets, só no `.env`; o compose fixa `Asaas__Environment=Sandbox`). Sem a chave, os planos pagos ficam indisponíveis. Veja [`docs/PLANOS.pt-BR.md`](docs/PLANOS.pt-BR.md#configuração) |
| `PAYMENT_API_URL`, `PAYMENT_USER_AGENT`, `PAYMENT_TIMEOUT_SECONDS`, `PAYMENTS_*` | `Asaas__ApiUrl`, `Asaas__UserAgent`, `Asaas__TimeoutSeconds`, `Payments__*` | Opcionais: URL, User-Agent e timeout do provedor; regras de cobrança (validade do PIX `24` h, vencimento do boleto `3` dias, período `30` dias, tolerância `7` dias, 2º aviso `3` dias, cobrança mínima R$ `5,00`) |

### Configuração da API (`appsettings` ou variáveis de ambiente)

| Chave | Descrição |
|---|---|
| `ConnectionStrings__ViraltContext` | Connection string do PostgreSQL |
| `Jwt__Secret` | Obrigatória, com 32 bytes ou mais |
| `Jwt__ExpirationDays` | Validade do token, em dias (padrão `90`) |
| `Frontend__BaseUrl` | Origem do frontend, usada em todos os links dos e-mails. Sem ela, os e-mails falham (a ação principal segue) |
| `Cors__AllowedOrigins` | Lista de origens liberadas no CORS (`Cors__AllowedOrigins__0`, `__1`...) |
| `Database__MigrateOnStartup` | Aplica as migrations no startup (padrão `false`; `true` no cluster) |
| `Mcp__PublicUrl` | Endereço público do servidor MCP, devolvido por `GET api/AccessToken/settings` (produção: `https://viralt.site/mcp`) |
| `Teams__EmailInviteDays`, `Teams__MaxEmailInvitesPerDay`, `Teams__LinkInviteMaxDays` | Validade do convite por e-mail (`7` dias), convites por e-mail por dono por dia (`30`) e validade máxima do link de convite (`30` dias). Os limites de marcas, campanhas e membros vêm do plano (`PlanCatalog`); `Brands__MaxPerUser` e `Teams__MaxMembers` foram removidos |
| `Asaas__Environment`, `Asaas__ApiKey`, `Asaas__WebhookToken`, `Asaas__ApiUrl`, `Asaas__UserAgent`, `Asaas__TimeoutSeconds` | Provedor de pagamento. O ambiente (`Sandbox`/`Production`) precisa combinar com o prefixo da chave, senão a API não sobe. Sem a chave, o pagamento fica desligado (`payments.enabled = false`). Veja [`docs/PLANOS.pt-BR.md`](docs/PLANOS.pt-BR.md#configuração) |
| `Payments__*` | Regras de cobrança: `PixExpirationHours` (`24`), `BoletoDueDays` (`3`), `PlanPeriodDays` (`30`), `GraceDays` (`7`), `OverdueSecondNoticeDays` (`3`), `MinimumChargeBrl` (`5.00`) |
| `Security__SecretEncryptionKey` | Chave AES-GCM (base64 de 32 bytes) que cifra o cartão salvo. Trocá-la torna ilegíveis os cartões salvos |
| `MailerSend__ApiToken`, `MailerSend__FromEmail`, `MailerSend__FromName`, `MailerSend__ApiUrl` | E-mail. Sem o token, o envio falha no primeiro uso. Veja [`docs/EMAILS.pt-BR.md`](docs/EMAILS.pt-BR.md#configuração) |
| `S3__BucketName`, `S3__Prefix`, `S3__Region`, `S3__ServiceUrl`, `S3__PublicBaseUrl`, `S3__AccessKey`, `S3__SecretKey` | Armazenamento (bucket real do DigitalOcean Spaces em todos os ambientes; só as chaves variam). Sem as chaves, o upload falha no primeiro uso (`502`, causa no log) |

⚠️ **Importante**:
- Nunca versione o `.env` nem um `appsettings` com segredos reais. Só o `.env.example` é versionado.
- Os segredos de produção ficam nos secrets do environment `production` do GitHub (veja [`deploy/k8s/README.md`](deploy/k8s/README.md)).

---

## 🐳 Docker (ambiente local)

O Docker roda só dentro do WSL2. A partir do Windows, execute os comandos num terminal do WSL2.

```bash
docker compose up -d --build
docker compose ps
docker compose logs -f viralt-api
```

| Serviço | Endereço padrão |
|---|---|
| Frontend (`viralt-app`) | http://localhost:3000 |
| API (`viralt-api`) | http://localhost:5000 |
| Health da API | http://localhost:5000/health |
| Servidor MCP (`viralt-mcp`) | http://localhost:5100/mcp (health em http://localhost:5100/health) |
| PostgreSQL (`viralt-db`) | `localhost:5432` |

O `viralt-mcp` não tem banco nem secrets: só recebe `ViraltApi__BaseUrl=http://viralt-api:8080`. Para usar, crie um token em Conta > Tokens de acesso e siga [`docs/MCP.pt-BR.md`](docs/MCP.pt-BR.md#como-conectar).

| Ação | Comando |
|---|---|
| Parar | `docker compose stop` |
| Remover os containers | `docker compose down` |
| Remover os containers e o volume do banco (⚠️) | `docker compose down -v` |

---

## 🔧 Execução sem Docker

### Pré-requisitos
- .NET 8 SDK e a ferramenta `dotnet-ef`
- Node.js 20 ou mais recente
- PostgreSQL acessível, configurado em `ConnectionStrings:ViraltContext`

### Backend

```bash
cd backend
dotnet build Viralt.sln
dotnet ef database update --project Viralt.Infra --startup-project Viralt.API
dotnet run --project Viralt.API
dotnet run --project Viralt.Mcp   # opcional: servidor MCP (ViraltApi:BaseUrl aponta para a API)
```

Configure `Jwt:Secret` (32 bytes ou mais) no `appsettings.Development.json` local ou na variável de ambiente `Jwt__Secret` antes de subir a API.

### Seed de desenvolvimento

Com `ASPNETCORE_ENVIRONMENT=Development`, a API cria dados de exemplo: a conta `demo@viralt.local` (senha `Demo1234!`), uma marca ("Demo", com site e perfil de Instagram) e a campanha publicada `demo` nessa marca, com prêmios, métodos de pontuar "Visitar página", participantes, um envio e um ganhador.

```bash
cd backend
ASPNETCORE_ENVIRONMENT=Development dotnet run --project Viralt.API -- --seed        # roda o seed e continua servindo
ASPNETCORE_ENVIRONMENT=Development dotnet run --project Viralt.API -- --seed-only   # roda o seed e encerra
```

Fora de `Development`, o seed é recusado e o processo sai com código `1`.

### Frontend

```bash
cd frontend
npm install
npm run dev        # http://localhost:3000
```

Veja [`frontend/README.md`](frontend/README.md) para os scripts e as variáveis `VITE_*`.

---

## 🧪 Testes

```bash
cd backend
dotnet test Viralt.Tests     # xUnit + Moq; o teste de integração S3 é pulado sem S3__AccessKey

cd frontend
npm test                     # Vitest
```

---

## 📚 API

### Autenticação

A API usa **JWT Bearer**, com o header `Authorization: Bearer {token}`. O esquema `Basic` é recusado com `401`.

```mermaid
sequenceDiagram
    participant W as Frontend
    participant A as API
    participant D as PostgreSQL

    W->>A: POST /api/auth/login (email, password)
    A->>D: Busca o usuário e confere a senha
    D-->>A: Usuário
    A-->>W: token, expiresAt e user
    W->>W: Guarda a sessão em localStorage (viralt:auth)
    W->>A: Requisição com Authorization: Bearer token
    A-->>W: Recursos do próprio organizador
```

| Método | Rota | Descrição | Auth |
|---|---|---|---|
| POST | `/api/auth/register` | Cria a conta, já devolve o token e envia as boas-vindas com o link de confirmação | Não |
| POST | `/api/auth/login` | Login por e-mail e senha (`user.emailConfirmed`) | Não |
| GET | `/api/auth/me` | Dados do usuário logado, com `emailConfirmed` | Sim |
| PUT | `/api/auth/me` | Atualiza nome e e-mail. E-mail novo volta a ficar não confirmado e recebe um link | Sim |
| POST | `/api/auth/change-password` | Troca a senha e envia o aviso de senha alterada | Sim |
| POST | `/api/auth/forgot-password` | Envia o link de redefinição. A resposta é sempre a mesma | Não |
| POST | `/api/auth/reset-password` | Define a senha nova a partir do token do link e envia o aviso de senha alterada | Não |
| POST | `/api/auth/confirm-email` | Confirma o e-mail da conta com o código do link (`200` / `400`) | Não |
| POST | `/api/auth/resend-confirmation` | Reenvia o link de confirmação (1/min e 5/h por conta) | Sim |

As demais rotas autenticadas (marcas, campanhas, ações, campos, prêmios, ganhadores, participantes, envios e o GraphQL admin) só retornam recursos do organizador logado e dos times de que ele é membro. Um recurso fora disso responde `404`; um membro só leitura que tenta gravar recebe `403` `ACCESS_WRITE_REQUIRED`, e uma ação exclusiva do dono, `403` `ACCESS_OWNER_REQUIRED`. Conta com e-mail não confirmado recebe `403` `EMAIL_NOT_CONFIRMED` em todas, exceto `GET`/`PUT /api/auth/me`, `change-password`, `confirm-email` e `resend-confirmation`.

### Time

| Método | Rota | Descrição | Auth |
|---|---|---|---|
| GET | `/api/Team` | Membros, permissões, convites e marcas do próprio time | Sim |
| POST | `/api/Team/invite-email` | Convida um e-mail (`team-invite`, 7 dias; `ALREADY_MEMBER`, `TEAM_INVITE_LIMIT`, `PLAN_LIMIT_REACHED` no Gratuito) | Sim |
| POST | `/api/Team/invite-link` | Gera link de convite (1 a 30 dias, `maxUses` opcional); a URL aparece só nesta resposta | Sim |
| DELETE | `/api/Team/invite/{inviteId}` | Revoga um convite | Sim |
| DELETE | `/api/Team/member/{memberUserId}` | Remove um membro e as permissões dele | Sim |
| PUT | `/api/Team/member/{memberUserId}/permissions` | Define as marcas em que o membro pode gravar | Sim |
| GET | `/api/Team/memberships` | Times de que a conta é membro | Sim |
| POST | `/api/Team/leave/{ownerUserId}` | Sai de um time | Sim |
| GET | `/api/TeamInvite/{token}` | Prévia do convite (dono, tipo, situação) | Não |
| POST | `/api/TeamInvite/accept` | Aceita o convite (`INVITE_INVALID`, `INVITE_EMAIL_MISMATCH`, `CANNOT_JOIN_OWN_TEAM`) | Sessão do painel |
| GET | `/api/TeamInvite/pending` | Convites por e-mail pendentes para o e-mail da conta | Sim |
| POST | `/api/TeamInvite/accept-pending/{inviteId}` | Aceita um convite pendente (mesmas regras do `accept`; `404` `INVITE_INVALID` se não for do e-mail da conta) | Sessão do painel |

Detalhes e matriz de acesso em [`docs/TIMES.pt-BR.md`](docs/TIMES.pt-BR.md).

### Marcas

| Método | Rota | Descrição | Auth |
|---|---|---|---|
| GET | `/api/Brand/list` | Marcas do organizador, com `count` e `max` (limite do plano; `null` = ilimitado) | Sim |
| GET | `/api/Brand/get/{id}` | Uma marca | Sim |
| POST | `/api/Brand/insert` | Cria (`INVALID_BRAND_PROFILE`, `403 EMAIL_NOT_CONFIRMED`, `403 PLAN_LIMIT_REACHED`) | Sim |
| POST | `/api/Brand/update` | Salva a marca inteira (`409 BRAND_PROFILE_IN_USE` com as campanhas afetadas) | Sim |
| DELETE | `/api/Brand/delete/{id}` | Exclui marca sem campanhas (`409 BRAND_HAS_CAMPAIGNS`) | Sim |
| GET | `/api/Brand/networks` | Catálogo de redes: domínios, tipos de tarefa e se o link de conteúdo contém o perfil | Sim |

`POST /api/Campaign/insert` exige `brandId` (`BRAND_REQUIRED`); trocar a marca de campanha publicada ou com participantes responde `409` `BRAND_CHANGE_NOT_ALLOWED`. O logo da campanha é sempre o da marca (`logoImage` de campanha é ignorado; marca sem logo → campanha sem logo). Detalhes em [`docs/MARCAS.pt-BR.md`](docs/MARCAS.pt-BR.md).

### Desempenho da campanha

| Método | Rota | Descrição | Auth |
|---|---|---|---|
| GET | `/api/Campaign/performance/{campaignId}` | Cadastros por dia no fuso da campanha (com zeros, até 366 dias) e, por tarefa, conclusões aprovadas, pontos e participantes distintos. Só o dono (outro → `404`) | Sim |

Detalhes em [`docs/DESEMPENHO.pt-BR.md`](docs/DESEMPENHO.pt-BR.md).

### Planos e pagamento

Todas as rotas agem só sobre a conta de quem chama (pedido de outra conta → `404`). "Sessão do painel" = JWT do login; token de acesso pessoal recebe `403` `INTERACTIVE_SESSION_REQUIRED`. As rotas de escrita marcadas com **RL** têm rate limit `payment` (10 por minuto por IP).

| Método | Rota | Descrição | Auth |
|---|---|---|---|
| GET | `/api/Billing/plans` | Catálogo (preço e limites; `null` = ilimitado) e `payments { enabled, methods, minimumChargeBrl }` | Não |
| GET | `/api/Billing/subscription` | Plano efetivo, `planRenewsAt`, `status`, `billingCycle`, próxima cobrança, `paymentMethod`, `card`, `scheduledPlanKey`, `cancelAtPeriodEnd`, `overdue`, `pendingOrderId`, `usage` e `limits` | Sim |
| GET | `/api/Billing/plan/preview?planKey=` | Prévia da troca calculada no servidor (crédito proporcional, mínimo, total, próxima cobrança) | Sim |
| POST | `/api/Billing/subscription` | Contrata ou faz upgrade: `{ planKey, payment }` (`pix`, `boleto` ou `credit_card` com `creditCard` + `creditCardHolder`, `saveCard`, `useSavedCard`) → `201` com o pagamento. `400 billing_profile_required` no primeiro PIX/boleto sem CPF/CNPJ; `402 payment_refused`; `409 payment_pending` / `subscription_pending`; `503 payments_unavailable` | Sessão do painel, RL |
| PUT | `/api/Billing/plan` | `{ planKey }`: plano mais barato = downgrade no fim do período; `free` = cancelar no fim do período; o plano atual desfaz a troca ou o cancelamento; plano mais caro → `402 payment_required` | Sessão do painel, RL |
| DELETE | `/api/Billing/subscription` | Cancela; o plano vale até `planRenewsAt` | Sessão do painel, RL |
| PUT | `/api/Billing/subscription/card` | Troca o cartão das próximas cobranças | Sessão do painel, RL |
| GET / PUT | `/api/Billing/profile` | Nome e CPF/CNPJ do pagador (mascarado na leitura); trocar o CPF/CNPJ apaga o cartão salvo | Sessão do painel (PUT com RL) |
| GET / DELETE | `/api/Billing/saved-card` | Cartão salvo (`{ brand, last4, createdAt }` ou `null`) | Sessão do painel |
| GET | `/api/Billing/orders?skip&take` | Histórico de pagamentos | Sim |
| GET | `/api/Billing/orders/{orderId}/payment` | Situação do pedido e dados do PIX/boleto (polling) | Sim |
| GET | `/api/Billing/orders/{orderId}/boleto.pdf` | PDF do boleto servido pela própria API | Sim |
| POST | `/api/Billing/orders/{orderId}/cancel` | Cancela um pedido pendente (renovação → `400`) | Sessão do painel, RL |
| POST | `/api/webhooks/payments` | Avisos do provedor de pagamento, autenticados por header de token; idempotente | Token do webhook |

Acima de um limite do plano, as rotas do painel respondem `403` `PLAN_LIMIT_REACHED` com `limit` (`campaigns`, `brands`, `team`, `mcp`, `social`), `current`, `max` e `requiredPlan`. Detalhes em [`docs/PLANOS.pt-BR.md`](docs/PLANOS.pt-BR.md).

### Tokens de acesso pessoais (MCP)

Além do JWT do login, as rotas autenticadas e o `/graphql` aceitam `Authorization: Bearer vrt_pat_…`, um token pessoal criado pelo organizador para o servidor MCP. Ele gera as mesmas claims do JWT, então valem as mesmas regras de dono. Token inválido, expirado ou revogado → `401` `TOKEN_INVALID`; token de conta cujo plano não inclui o MCP (Gratuito ou Basic) → `403` `PLAN_LIMIT_REACHED` (`limit: "mcp"`). Algumas rotas exigem a sessão do painel e recusam token com `403` `INTERACTIVE_SESSION_REQUIRED`: `PUT api/auth/me`, `change-password`, `resend-confirmation`, `api/AccessToken/*` e as rotas de cobrança que pagam, trocam o plano ou mostram dados do pagador.

| Método | Rota | Descrição | Auth |
|---|---|---|---|
| GET | `/api/AccessToken/settings` | Endereço do MCP, prefixo e limites | Sessão do painel |
| GET | `/api/AccessToken/list` | Tokens do organizador (só o prefixo, nunca o valor) | Sessão do painel |
| POST | `/api/AccessToken/insert` | Cria um token (`name`, `expiresAt`); o valor aparece só nesta resposta | Sessão do painel |
| POST | `/api/AccessToken/revoke/{patId}` | Revoga um token na hora | Sessão do painel |

Detalhes em [`docs/MCP.pt-BR.md`](docs/MCP.pt-BR.md).

### Indicação

O link de indicação é `/c/{slug}?ref={código}`, em que o código é o **código público** do participante (`referralLink` na resposta de `POST /api/Public/register`). O token secreto do participante nunca aparece no link e não é aceito como código de indicação.

---

## 🔒 Segurança

- **Senhas** com hash PBKDF2.
- **Bloqueio de conta**: 5 falhas de login seguidas bloqueiam a conta por 15 minutos.
- **Rate limit**: 10 requisições por minuto por IP nas rotas anônimas de autenticação (register, login, forgot-password, reset-password e os dois confirm-email), 10 por minuto por IP somando as rotas que enviam e-mail a pedido (send-confirmation, invite-friends, resend-confirmation e forgot-password) 30 por minuto por IP no cumprimento de tarefas (`POST /api/Public/complete-entry`) e 10 por minuto por IP nas rotas de cobrança que falam com o provedor de pagamento (policy `payment`). Acima disso, a resposta é `429`.
- **Pagamentos**: dados do cartão nunca são gravados nem registrados em log; o cartão salvo é só um token do provedor, cifrado com AES-GCM (`Security__SecretEncryptionKey`). O plano só é liberado depois de reler a cobrança no provedor e conferir o valor; o webhook é autenticado por token (comparação em tempo constante) e idempotente. Nenhuma resposta, e-mail ou tela mostra o nome do provedor, ids de cobrança ou mensagens dele.
- **Links de e-mail**: códigos de confirmação e de redefinição com uso único e validade (24 h e 1 h); o banco guarda só o hash. Nenhum código, link, senha ou e-mail de convidado vai para o log.
- **Código secreto** das tarefas: conferido só no servidor e nunca enviado à página pública nem ao GraphQL. Após 5 erros seguidos, o participante espera 10 minutos.
- **Mensagens genéricas** no login e na recuperação de senha, sem revelar se o e-mail existe.
- **Isolamento por organizador e por time** em todas as rotas autenticadas: membros leem as marcas do time e só gravam onde o dono liberou; dados pessoais dos participantes exigem gravação. Convites de time usam token `vrt_inv_…` guardado só como SHA-256.
- **E-mail confirmado** obrigatório para usar o painel, a API e o MCP.
- **Tokens de acesso (MCP)**: o banco guarda só o hash SHA-256; o valor aparece uma única vez. O MCP limita 60 chamadas por minuto por token e bloqueia por 5 minutos o IP com 10 tokens inválidos em 1 minuto. Os logs registram só o prefixo do token.

---

## 🚀 Deploy

A produção roda no cluster Kubernetes da emagine (DigitalOcean), atrás da Cloudflare e de um Cloudflare Tunnel. Os manifestos ficam em [`deploy/k8s/`](deploy/k8s/), e o passo a passo completo (bootstrap, secrets, troca de DNS e operação) está em [`deploy/k8s/README.md`](deploy/k8s/README.md).

```mermaid
flowchart LR
    push["Execução manual<br/>(Actions, ref)"] --> test["test<br/>dotnet test e npm test"]
    push --> manifests["manifests<br/>kubectl kustomize"]
    test --> images["images<br/>build e push no GHCR"]
    images --> deploy["deploy<br/>kubectl apply -k e rollout status"]
    manifests --> deploy
    deploy -->|falha| undo["kubectl rollout undo"]
```

- **Imagens**: `ghcr.io/emaginebr/viralt-api`, `ghcr.io/emaginebr/viralt-web` e `ghcr.io/emaginebr/viralt-mcp`, com a tag `sha-<commit>`.
- **MCP**: `https://viralt.site/mcp`, por um Ingress próprio (`ingress-stream.yaml`, sem buffer e com timeouts longos). Sem secrets.
- **API**: porta 8080, health em `/health` (inclui o banco). Aplica as migrations no startup com `Database__MigrateOnStartup=true`.
- **Web**: nginx não root na porta 8080, health em `/healthz`. É construída com `VITE_API_URL` vazio (mesma origem).
- **Secrets**: criados pela pipeline a partir dos secrets `VIRALT_*` do environment `production` do GitHub. Nenhuma credencial é versionada.
- **Pagamentos**: secrets opcionais `VIRALT_PAYMENT_API_KEY`, `VIRALT_PAYMENT_WEBHOOK_TOKEN` e `VIRALT_SECRET_ENCRYPTION_KEY` (sem a chave, o pagamento fica desligado). A pipeline aceita chave de produção (`$aact_prod_…`) ou do Sandbox (`$aact_hmlg_…`, cobranças de teste) e define `Asaas__Environment` a partir dela, exige o token do webhook junto com a chave e confere que a chave de cifragem, quando existe, é base64 de 32 bytes (sem ela, só o cartão salvo fica indisponível). Depois do primeiro deploy com a chave, cadastre o webhook no painel do Asaas (passo manual em [`docs/PLANOS.pt-BR.md`](docs/PLANOS.pt-BR.md#passo-manual-cadastrar-o-webhook)).

Para rodar a pipeline manualmente: Actions → **Deploy Production**, ou `gh workflow run deploy-prod.yml --ref <branch> -f ref=<branch>`.

---

## 🤝 Contribuição

- Leia a constitution em [`.specify/memory/constitution.md`](.specify/memory/constitution.md) antes de planejar uma mudança.
- Commits usam o prefixo `fix:` por padrão (GitVersion). Outros prefixos (`feat:`, `major:`) só quando combinados.
- Rode `dotnet test` e `npm test` antes de abrir o PR.
