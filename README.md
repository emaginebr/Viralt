# Viralt - Plataforma de campanhas virais

![.NET](https://img.shields.io/badge/.NET-8-blue)
![React](https://img.shields.io/badge/React-18-blue)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-16-blue)

## Visão geral

**Viralt** é uma plataforma de campanhas virais para marcas, criadores de conteúdo e empresas: sorteios, concursos, ações de engajamento e widgets embarcáveis, inspirada no SweepWidget. O organizador cria a campanha no painel, publica a página pública (`/c/:slug`) ou o widget (`/widget/:slug`), acompanha os participantes e sorteia os ganhadores.

O projeto tem uma API **.NET 8** (Clean Architecture, EF Core 9, PostgreSQL, GraphQL com HotChocolate) e um frontend **React 18 + TypeScript** (Vite 6, Tailwind CSS 4). A produção roda no cluster Kubernetes da emagine.

---

## 🚀 Funcionalidades

- 🎯 **Construtor de campanhas** - prêmios, ações de entrada, campos personalizados, página pública e widget embarcável
- 👥 **Participantes e indicação** - inscrição pela página pública, pontos por ação e link de indicação `?ref=` com o código público do participante
- 🛡️ **Moderação** - aprovação dos envios dos participantes
- 🏆 **Sorteio de ganhadores** - seleção e notificação por e-mail (MailerSend)
- 📊 **Painel** - dashboard com métricas das campanhas
- 🔐 **Contas de organizador** - cadastro, login, edição de perfil, troca e recuperação de senha, com JWT Bearer. Cada organizador vê só as próprias campanhas
- 🌐 **Idiomas** - português, inglês e espanhol (pt, en, es)
- ♿ **Acessibilidade** - painel auditado com axe (WCAG 2.1 AA), registro em [`specs/004-constitution-transition/a11y.md`](specs/004-constitution-transition/a11y.md)

---

## 🛠️ Tecnologias

### Backend
- **.NET 8** - API REST (`Viralt.API`) e worker (`Viralt.BackgroundService`)
- **EF Core 9 + Npgsql** - acesso ao PostgreSQL, migrations em `Viralt.Infra`
- **HotChocolate** - GraphQL (`Viralt.GraphQL`)
- **JWT Bearer (HS256)** - autenticação própria, senhas com hash PBKDF2

### Frontend
- **React 18 + TypeScript 5**, **Vite 6**, **Tailwind CSS 4** com o design system "Bilhete Premiado" ([`docs/design/README.md`](docs/design/README.md))
- **Radix UI**, **sonner**, **FontAwesome**, **i18next**

### Integrações
- **MailerSend** - e-mail (ganhadores e redefinição de senha)
- **S3** - armazenamento de imagens (bucket `emagine`, prefixo `viralt/`)

### Testes
- **xUnit + Moq** - `backend/Viralt.Tests`
- **Vitest + Testing Library** - `frontend/src/test`

### DevOps
- **Docker** (no WSL2) e **Docker Compose** para o ambiente local
- **Kubernetes** (DigitalOcean) com Kustomize, **GHCR** e **GitHub Actions**

---

## 📁 Estrutura do projeto

```
Viralt/
├── backend/                 # Solução .NET (Viralt.sln, Viralt.* e Dockerfile)
├── frontend/                # App React + Vite (Dockerfile e nginx.conf)
├── deploy/k8s/              # Manifestos Kubernetes (bootstrap/ e viralt/)
├── .github/workflows/       # Pipelines (deploy-prod.yml)
├── docs/                    # Documentação (design system em docs/design/)
├── specs/                   # Especificações das features (Spec Kit)
├── SQL/                     # Backups do banco
├── iLanding/                # Template estático de landing page
├── docker-compose.yml       # Ambiente local (banco, API e web)
├── .env.example             # Modelo de variáveis do docker-compose.yml
└── README.md                # Este arquivo
```

---

## 🏗️ Arquitetura

```mermaid
flowchart LR
    user(["Organizador ou participante"])

    subgraph Frontend
        web["viralt-web<br/>React + nginx"]
    end

    subgraph Backend
        api["viralt-api<br/>.NET 8 REST + GraphQL"]
    end

    subgraph Dados
        db[("PostgreSQL")]
    end

    subgraph Externos
        mail["MailerSend"]
        s3["S3"]
    end

    user -->|HTTPS| web
    web -->|"/api e /graphql"| api
    api -->|EF Core| db
    api -->|HTTPS| mail
    api -->|HTTPS| s3
```

O frontend chama a API na mesma origem: no cluster, o Ingress envia `/api`, `/graphql` e `/health` para a API e o resto para o nginx do frontend. No ambiente local, o `nginx.conf` da imagem web faz o proxy de `/api/` e `/graphql` para o container `viralt-api`.

---

## 📖 Documentação adicional

| Documento | Descrição |
|---|---|
| [`frontend/README.md`](frontend/README.md) | Detalhes do frontend: scripts, variáveis, estrutura e build |
| [`docs/design/README.md`](docs/design/README.md) | Design system "Bilhete Premiado" |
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
| `FRONTEND_BASE_URL` | `Frontend__BaseUrl` | Base do link de redefinição de senha enviado por e-mail |
| `DB_MIGRATE_ON_STARTUP` | `Database__MigrateOnStartup` | `true` aplica as migrations pendentes ao subir a API |
| `MAILERSEND_*` | `MailerSend__*` | Envio de e-mail |
| `S3_*` | `S3__*` | Armazenamento de imagens |
| `API_PORT`, `APP_PORT`, `VITE_API_URL` | — | Portas publicadas e URL da API usada no build do frontend |

### Configuração da API (`appsettings` ou variáveis de ambiente)

| Chave | Descrição |
|---|---|
| `ConnectionStrings__ViraltContext` | Connection string do PostgreSQL |
| `Jwt__Secret` | Obrigatória, com 32 bytes ou mais |
| `Jwt__ExpirationDays` | Validade do token, em dias (padrão `90`) |
| `Frontend__BaseUrl` | Origem do frontend, usada no link de redefinição de senha |
| `Cors__AllowedOrigins` | Lista de origens liberadas no CORS (`Cors__AllowedOrigins__0`, `__1`...) |
| `Database__MigrateOnStartup` | Aplica as migrations no startup (padrão `false`; `true` no cluster) |
| `MailerSend__ApiToken`, `MailerSend__FromEmail`, `MailerSend__FromName` | E-mail. Sem o token, o envio falha no primeiro uso |
| `S3__BucketName`, `S3__Prefix`, `S3__Region`, `S3__ServiceUrl`, `S3__PublicBaseUrl`, `S3__AccessKey`, `S3__SecretKey` | Armazenamento. Sem as chaves, o upload falha no primeiro uso |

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
| PostgreSQL (`viralt-db`) | `localhost:5432` |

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
```

Configure `Jwt:Secret` (32 bytes ou mais) no `appsettings.Development.json` local ou na variável de ambiente `Jwt__Secret` antes de subir a API.

### Seed de desenvolvimento

Com `ASPNETCORE_ENVIRONMENT=Development`, a API cria dados de exemplo: a conta `demo@viralt.local` (senha `Demo1234!`) e a campanha publicada `demo`, com prêmios, ações, participantes, um envio e um ganhador.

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
| POST | `/api/auth/register` | Cria a conta e já devolve o token | Não |
| POST | `/api/auth/login` | Login por e-mail e senha | Não |
| GET | `/api/auth/me` | Dados do usuário logado | Sim |
| PUT | `/api/auth/me` | Atualiza nome e e-mail | Sim |
| POST | `/api/auth/change-password` | Troca a senha | Sim |
| POST | `/api/auth/forgot-password` | Envia o link de redefinição. A resposta é sempre a mesma | Não |
| POST | `/api/auth/reset-password` | Define a senha nova a partir do token do link | Não |

As demais rotas autenticadas (campanhas, ações, campos, prêmios, ganhadores, participantes, envios e o GraphQL admin) só retornam recursos do organizador logado. Um recurso de outro dono responde `404`.

### Indicação

O link de indicação é `/c/{slug}?ref={código}`, em que o código é o **código público** do participante (`referralLink` na resposta de `POST /api/Public/register`). O token secreto do participante nunca aparece no link e não é aceito como código de indicação.

---

## 🔒 Segurança

- **Senhas** com hash PBKDF2.
- **Bloqueio de conta**: 5 falhas de login seguidas bloqueiam a conta por 15 minutos.
- **Rate limit**: 10 requisições por minuto por IP nas rotas anônimas de autenticação (register, login, forgot-password e reset-password). Acima disso, a resposta é `429`.
- **Mensagens genéricas** no login e na recuperação de senha, sem revelar se o e-mail existe.
- **Isolamento por organizador** em todas as rotas autenticadas.

---

## 🚀 Deploy

A produção roda no cluster Kubernetes da emagine (DigitalOcean), atrás da Cloudflare e de um Cloudflare Tunnel. Os manifestos ficam em [`deploy/k8s/`](deploy/k8s/), e o passo a passo completo (bootstrap, secrets, troca de DNS e operação) está em [`deploy/k8s/README.md`](deploy/k8s/README.md).

```mermaid
flowchart LR
    push["Push em main<br/>ou execução manual"] --> test["test<br/>dotnet test e npm test"]
    push --> manifests["manifests<br/>kubectl kustomize"]
    test --> images["images<br/>build e push no GHCR"]
    images --> deploy["deploy<br/>kubectl apply -k e rollout status"]
    manifests --> deploy
    deploy -->|falha| undo["kubectl rollout undo"]
```

- **Imagens**: `ghcr.io/emaginebr/viralt-api` e `ghcr.io/emaginebr/viralt-web`, com a tag `sha-<commit>`.
- **API**: porta 8080, health em `/health` (inclui o banco). Aplica as migrations no startup com `Database__MigrateOnStartup=true`.
- **Web**: nginx não root na porta 8080, health em `/healthz`. É construída com `VITE_API_URL` vazio (mesma origem).
- **Secrets**: criados pela pipeline a partir dos secrets `VIRALT_*` do environment `production` do GitHub. Nenhuma credencial é versionada.

Para rodar a pipeline manualmente: Actions → **Deploy Production**, ou `gh workflow run deploy-prod.yml --ref <branch> -f ref=<branch>`.

---

## 🤝 Contribuição

- Leia a constitution em [`.specify/memory/constitution.md`](.specify/memory/constitution.md) antes de planejar uma mudança.
- Commits usam o prefixo `fix:` por padrão (GitVersion). Outros prefixos (`feat:`, `major:`) só quando combinados.
- Rode `dotnet test` e `npm test` antes de abrir o PR.
