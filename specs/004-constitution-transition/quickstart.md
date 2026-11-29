# Quickstart: validar a feature 004

O Docker só roda no WSL2. A partir do PowerShell, use `wsl.exe -d Ubuntu -- bash <script>`.

## 1. Ambiente local com dados

1. Suba o banco e a API: `docker compose up -d` no WSL2. Também dá para usar `dotnet run --project
   Viralt.API` com o PostgreSQL local.
2. Configure `Jwt__Secret` com pelo menos 32 bytes no `appsettings.Development.json`, que não é
   versionado com o valor, ou em variável de ambiente.
3. **Opcional, antes da migration `AddUsers`**: reatribua as campanhas de teste a uma conta nova
   em vez de deixar a migration apagá-las.
   1. Crie a conta pelo `POST api/auth/register`. Para isso, a migration precisa estar aplicada;
      então, alternativamente, insira o usuário manualmente.
   2. Rode:
      ```sql
      UPDATE campaigns SET user_id = <novo_user_id> WHERE user_id NOT IN (SELECT user_id FROM users);
      ```
      Repita para `brands` e `webhooks`.
4. Aplique as migrations: `dotnet ef database update --project Viralt.Infra --startup-project
   Viralt.API`, ou suba com `Database__MigrateOnStartup=true`.
5. Frontend: `cd frontend && npm run dev`, com `VITE_API_URL=http://localhost:5000`.

## 2. Autenticação (US1)

| Passo | Esperado |
|---|---|
| Cadastrar a conta A em `/account/new-account` | logado, no painel |
| Sair, entrar com a senha errada 5 vezes e depois com a certa | mensagem genérica. Na 6ª tentativa continua bloqueado por 15 min |
| `/account/recovery-password` com o e-mail de A | mensagem genérica e e-mail com o link (em dev, conferir no log do MailerSend ou num token de teste) |
| Abrir o link e definir uma senha nova | entra com a senha nova. O link reaberto dá "inválido ou expirado" |
| Cadastrar a conta B e criar uma campanha com B | a conta A não vê a campanha de B em lista, detalhe, edição, participantes, ganhadores nem GraphQL |
| `curl -H "Authorization: Basic x" /api/Campaign/...` | `401` |
| `grep -ri nauth backend frontend --exclude-dir=node_modules --exclude-dir=bin --exclude-dir=obj` | vazio |
| `grep -r "login-with-metamask" frontend/src` | vazio |

## 3. Indicação (US2)

1. Publique uma campanha. O participante P1 se inscreve em `/c/:slug`.
2. O link de indicação mostrado é `?ref=<código>`, que **não** é igual ao token de P1 em
   `localStorage` (`viralt:participant:{slug}`).
3. Em outra janela anônima, abra o link e inscreva P2. A indicação deve ser creditada a P1.
4. `POST api/Public/complete-entry` com `{ token: <código público de P1> }` deve falhar, e
   `myEntries(token: <código>)` deve vir vazio.

## 4. Desvios menores (US5)

- O seletor de idioma mostra 3 opções.
- Com `localStorage.i18nextLng = 'fr'`, a página recarrega em pt.
- `grep -ri monexup frontend --exclude-dir=node_modules --exclude-dir=build` vem vazio.
- `frontend/package.json` tem `"name": "viralt"`.
- As rotas `/admin/products|orders|invoices|network|teams|team-structure` e `/network/*` levam
  ao 404.

## 5. Acessibilidade (US4)

1. Rode o seed de dados (conta, campanha publicada com prêmios e ações, 3 participantes, 1 envio e 1
   ganhador).
2. Rode `npm run build && npm run preview` e o harness axe da 003 (puppeteer-core + axe-core) com
   login, em cada tela do painel (R11), a 375 px e a 1280 px. Registre o resultado em
   `specs/004-constitution-transition/a11y.md`. O esperado é **0 violações A/AA**.
3. Roteiro só por teclado: criar a campanha, adicionar 2 prêmios, publicar, moderar o envio e
   sortear o ganhador, tudo sem mouse e com o foco sempre visível.

## 6. Deploy (US3), validação offline

```bash
kubectl kustomize deploy/k8s/viralt > /dev/null && echo ok
bash -n deploy/k8s/bootstrap/make-kubeconfig.sh && echo ok
grep -rn '__[A-Z_]*__' deploy/k8s .github/workflows/deploy-prod.yml || echo "sem placeholders"
```

Teste também as imagens localmente, no WSL2:
1. `docker build -t viralt-api backend`
2. `docker build --build-arg VITE_API_URL= -t viralt-web frontend`
3. Suba a API com o banco vazio e `Database__MigrateOnStartup=true`. `GET /health` deve responder
   `200`.
4. No nginx, `GET /healthz` deve responder `200`.

## 7. Deploy (US3) no cluster: só com o ok do usuário

Esta etapa altera o cluster compartilhado.

1. **Pré-requisitos**:
   - o banco PostgreSQL acessível pelo cluster;
   - os secrets `VIRALT_*`, `GHCR_PULL_*` e `KUBECONFIG` no environment `production` do GitHub.
2. **Bootstrap**, conforme `deploy/k8s/README.md`: namespace, RBAC e kubeconfig da SA.
3. **Primeiro deploy**: faça um push em `main` ou rode o workflow manualmente. O rollout deve ficar
   OK, e `https://viralt.emagine.com.br/health` deve responder `200`, desde que o DNS e o túnel
   estejam configurados.
4. **Rollback**: `kubectl -n viralt rollout undo deploy/viralt-api` deve voltar à revisão anterior.
