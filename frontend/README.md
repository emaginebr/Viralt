# Viralt Frontend

Cliente web do **Viralt** (pacote npm `viralt`): o painel do organizador (campanhas, participantes, moderação, ganhadores e dashboard), as telas de conta, a página pública da campanha e o widget embarcável.

---

## Tecnologias

- **React 18** + **TypeScript 5**
- **Vite 6** (dev server, build e preview) com `@vitejs/plugin-react`
- **Tailwind CSS 4** via `@tailwindcss/vite`, com os tokens do design system "Bilhete Premiado"
- **Radix UI** para modais, diálogos de confirmação, menus e abas
- **sonner** para toasts
- **FontAwesome** para ícones
- **@fontsource-variable** para as fontes self-hosted (Bricolage Grotesque, Figtree e JetBrains Mono)
- **react-router-dom 6** para as rotas
- **i18next** / **react-i18next** para os idiomas pt, en e es
- **Vitest** + **Testing Library** + **jsdom** para os testes

---

## Requisitos

- **Node.js 20 ou mais recente.** A imagem Docker usa `node:22-alpine`.
- npm (vem com o Node)

---

## Primeiros passos

```bash
cd frontend
npm install
npm run dev
```

O dev server sobe em [http://localhost:3000](http://localhost:3000). O `npm install` não precisa de `--legacy-peer-deps`.

Para ter dados de exemplo, suba a API com o seed de desenvolvimento (veja o [`README.md`](../README.md#seed-de-desenvolvimento) da raiz) e entre com a conta `demo@viralt.local` / `Demo1234!`.

---

## Scripts

| Script | Comando | Descrição |
|---|---|---|
| `npm run dev` | `vite` | Sobe o dev server na porta 3000 |
| `npm start` | `vite` | Alias de `npm run dev` |
| `npm run build` | `tsc --noEmit && vite build` | Confere os tipos e gera o build de produção em `build/` |
| `npm run preview` | `vite preview --port 3000` | Serve o build de produção na porta 3000 |
| `npm test` | `vitest run` | Roda os testes uma vez |

---

## Variáveis de ambiente

O Vite só expõe variáveis com o prefixo `VITE_`, lidas de `.env`, `.env.[mode]` e `.env.local` na pasta `frontend/`. No código, use `import.meta.env`. Variáveis `REACT_APP_*` e `process.env` **não são usadas**.

| Variável | Descrição | Exemplo |
|---|---|---|
| `VITE_API_URL` | URL base da API. Vazia, o app chama a API na mesma origem. No dev, quando preenchida, o Vite também faz o proxy de `/api` e `/graphql` para ela | `http://localhost:5000` |
| `VITE_SITE_BASENAME` | Base das rotas, usada também como `base` do Vite | `/` |
| `VITE_PROJECT_NAME` | Nome do projeto exibido no header e no footer | `Viralt` |
| `VITE_WEBSITE_NAME` | Nome do site usado no `<title>` do `index.html` | `Viralt` |

> Os valores `VITE_*` são embutidos no build. Mudar um deles exige um build novo.

---

## Autenticação

O organizador se autentica na API própria (`/api/auth`), com **JWT Bearer**.

| Rota | Tela |
|---|---|
| `/account/new-account` | Cadastro |
| `/account/login` | Login |
| `/account/recovery-password` | Pedido do link de redefinição de senha |
| `/account/reset-password` | Nova senha, a partir do link recebido por e-mail |
| `/account/edit-account` | Edição de nome e e-mail (logado) |
| `/account/change-password` | Troca de senha (logado) |

- A sessão (`{ token, expiresAt, user }`) fica em `localStorage`, na chave `viralt:auth`. Uma sessão expirada ou malformada é descartada.
- `getHeaders(true)` (`src/Services/apiHelpers.ts`) envia `Authorization: Bearer {token}`.
- Um `401` da API limpa a sessão e leva ao login. As rotas do painel ficam atrás do `RequireAuth`.
- O token do participante de uma campanha é separado e fica em `viralt:participant:{slug}`.

### Indicação

O link de indicação mostrado ao participante é `/c/{slug}?ref={código}`, com o **código público** do participante (`referralLink` da resposta da inscrição). O token secreto do participante nunca entra no link.

---

## Idiomas

Os arquivos de tradução ficam em `public/locales/{pt,en,es}/translation.json`. O idioma padrão é `pt`. Um idioma salvo que não é suportado (por exemplo, um valor antigo em `localStorage.i18nextLng`) cai em `pt`.

---

## Estrutura do projeto

```
frontend/
├── index.html              → HTML de entrada do Vite (<title> usa %VITE_WEBSITE_NAME%)
├── vite.config.ts          → Vite, Tailwind, proxy de dev e Vitest
├── nginx.conf              → Template do nginx usado pela imagem Docker
├── public/
│   └── locales/            → Traduções (pt, en, es)/translation.json
└── src/
    ├── index.tsx           → Ponto de entrada
    ├── App.tsx             → Rotas (code-split com lazy) e cadeia de providers
    ├── i18n.tsx            → Configuração do i18next
    ├── styles/
    │   ├── index.css       → Estilos globais (importa o Tailwind e o tema)
    │   └── theme.css       → Tokens (cópia de docs/design/theme.css)
    ├── Components/
    │   ├── ui/             → Componentes base (Button, Input, Field, Select, Modal, ConfirmModal,
    │   │                     DropdownMenu, Tabs, Table, Pagination, Toaster, ...)
    │   └── ...             → Componentes do app (Layout, Header, RequireAuth, CampaignWidget, ...)
    ├── Pages/              → Páginas das rotas (uma pasta por página, com index.tsx)
    ├── Contexts/           → Context + Provider por entidade
    ├── Services/           → Serviços da API (fetch), graphqlClient.ts e apiHelpers.ts
    ├── hooks/              → Hooks (useAuth, useCampaign, useClient, usePrize, useWinner, ...)
    ├── types/              → Tipos TypeScript (auth, campaign, client, prize, winner, ...)
    └── test/               → Setup do Vitest e testes
```

Cadeia de providers em `App.tsx`: `AuthProvider → ImageProvider → CampaignProvider → ClientProvider → PrizeProvider → WinnerProvider → PublicCampaignProvider`.

Entidades novas seguem a skill `react-arch`: **Types → Service → Context → Hook → Provider**.

---

## Design system

A interface segue o design system **"Bilhete Premiado"**, documentado em [`docs/design/README.md`](../docs/design/README.md): tokens, especificação dos componentes e mockups HTML.

- **Tokens:** `src/styles/theme.css` é uma cópia de [`docs/design/theme.css`](../docs/design/theme.css). Se os tokens mudarem, altere o arquivo em `docs/design/` e copie de novo. Não edite só a cópia do frontend.
- **Paleta:** a paleta padrão do Tailwind está **desligada**. Use só os tokens semânticos do tema, e não classes como `bg-blue-500`.
- **Componentes base:** importe de `src/Components/ui/` e não os reestilize em cada página.
- **Fontes:** self-hosted via `@fontsource-variable`, sem CDN.
- **Modais e menus:** Radix UI, encapsulado em `Modal`, `ConfirmModal` e `DropdownMenu`.
- **Toasts:** sonner, via `Toaster`.
- **Ícones:** FontAwesome (`@fortawesome/react-fontawesome`).

### Acessibilidade

O painel foi auditado com axe (regras WCAG 2.1 A e AA) a 375 px e a 1280 px. O resultado está em [`specs/004-constitution-transition/a11y.md`](../specs/004-constitution-transition/a11y.md). Telas novas devem manter o foco visível, a navegação por teclado e zero violações A/AA.

---

## Testes

```bash
npm test
```

O Vitest roda em ambiente `jsdom`, com as APIs globais ligadas. O setup fica em `src/test/setup.ts`, e os testes ficam em `src/test/`.

---

## Build Docker

O `Dockerfile` tem dois estágios:

1. **build** (`node:22-alpine`): roda `npm ci` e `npm run build`.
2. **final** (`nginxinc/nginx-unprivileged:alpine`): serve `build/` com nginx **não root** (UID 101) na porta **8080**. O `nginx.conf` é um template: o entrypoint da imagem gera a configuração final com o resolver DNS do container.

`VITE_API_URL` e `VITE_SITE_BASENAME` entram como build args, porque são embutidos no build:

```bash
docker build \
  --build-arg VITE_API_URL= \
  --build-arg VITE_SITE_BASENAME=/ \
  -t viralt-web ./frontend
```

O nginx da imagem:

- responde `200` em `/healthz` (readiness e liveness no Kubernetes);
- devolve `index.html` para as rotas do SPA;
- faz o proxy de `/api/` e `/graphql` para `viralt-api:8080`. Esse proxy só é usado no `docker-compose.yml` local; no cluster, o Ingress envia essas rotas direto para a API.

Deixe `VITE_API_URL` vazio quando a API estiver na mesma origem, como no cluster. No ambiente local, o `docker-compose.yml` da raiz constrói a imagem e publica a porta 8080 do container em `APP_PORT` (padrão 3000). O deploy de produção está descrito em [`deploy/k8s/README.md`](../deploy/k8s/README.md).

---

## Maiúsculas e minúsculas nas pastas

A caixa dos nomes das pastas importa nos builds Docker e Linux. Os imports precisam bater exatamente com o disco:

| Pasta | Caixa |
|---|---|
| `src/Contexts/` | **C** maiúsculo |
| `src/Services/` | **S** maiúsculo |
| `src/hooks/` | minúsculas |
| `src/types/` | minúsculas |

Um import como `../contexts/AuthContext` funciona no Windows, mas quebra no build Linux.
