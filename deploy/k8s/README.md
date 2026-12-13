# viralt no Kubernetes (DigitalOcean)

Cluster DOKS `do-nyc2-emagine-k8s`, namespace `viralt`. Tráfego: **Cloudflare** (TLS público,
proxy) → **Cloudflare Tunnel compartilhado** `emagine-k8s` (pods `cloudflared` no namespace
`cloudflared`, conexão de saída, sem IP público nem Load Balancer) → **ingress-nginx compartilhado**
(interno, Service ClusterIP, HTTP) → Services `viralt-api` (8080), `viralt-mcp` (8080, servidor MCP
da feature 013) e `viralt-web` (80 → container
8080, nginx não root). O banco PostgreSQL é externo ao cluster (gerenciado da DigitalOcean ou
instância existente) e é pré-requisito operacional: a connection string vem do secret.

Gerado a partir da skill `k8s-deploy` com `APP=viralt`, `PREFIX=VIRALT`, `OWNER=emaginebr`,
`BACKEND=backend`, `FRONTEND=frontend` e `DOMAIN=viralt.site` (apex; o `www.viralt.site` é só um
redirect 301 da Cloudflare). Para trocar o domínio, ajuste o host de `viralt/ingress.yaml` e
`viralt/ingress-stream.yaml`, `Frontend__BaseUrl`/`Cors__AllowedOrigins__0`/`Mcp__PublicUrl` em
`viralt/api-configmap.yaml` e a URL do environment e do resumo em `.github/workflows/deploy-prod.yml`.

> **A confirmar pelo usuário antes do bootstrap**
>
> - O remote atual do repositório (`origin`) aponta para **`landim32/Viralt`**, enquanto as imagens
>   seguem o padrão da skill: `ghcr.io/emaginebr/viralt-api` e `ghcr.io/emaginebr/viralt-web`.
>   O `GITHUB_TOKEN` de um workflow em `landim32/Viralt` não publica pacotes no owner `emaginebr`.
>   Confirme o **owner do GHCR**: ou o repositório passa para a organização `emaginebr` (como os
>   PRs anteriores, `emaginebr/...`, sugerem), ou o owner das imagens muda para `landim32`
>   (`env.API_IMAGE`/`env.WEB_IMAGE` da pipeline e `images` de `viralt/kustomization.yaml`), e o
>   `GHCR_PULL_TOKEN` precisa ler os pacotes desse owner.
> - Confirme o **environment** `production` no repositório que vai rodar a pipeline (é nele que
>   ficam `KUBECONFIG` e os secrets `VIRALT_*`; os `GHCR_PULL_*` podem vir da organização
>   `emaginebr` só se o repositório estiver nela).

| Pasta | Conteúdo | Quem aplica |
|---|---|---|
| [`bootstrap/`](bootstrap/) | namespace `viralt` e a credencial restrita da pipeline (ServiceAccount `viralt-deployer`) | admin do cluster, uma vez |
| [`viralt/`](viralt/) | recursos do projeto (Deployments, Services, Ingress, ConfigMap) via Kustomize | pipeline **Deploy Production** (`kubectl apply -k`) |

A entrada compartilhada (ingress-nginx e cloudflared) é infra do **cluster** e já existe; não é
mantida neste repositório.

Nenhum arquivo daqui contém credenciais. Os Secrets `viralt-api-secrets` e `ghcr-pull` são
criados pela pipeline a partir dos secrets do environment `production` do GitHub; o job
`manifests` da pipeline confere a cada execução que nenhum Secret com dados foi versionado. O token
do túnel (Secret `cloudflared-token`, namespace `cloudflared`) é credencial do cluster e não vai
para o GitHub do projeto.

## Arquitetura

```
cliente → Cloudflare (HTTPS, Always Use HTTPS, Redirect Rule do www)
        → túnel emagine-k8s → pods cloudflared
        → http://ingress-nginx-controller.ingress-nginx.svc.cluster.local:80
        → Ingress viralt (/api, /graphql e /health → viralt-api:8080; / → viralt-web:80)
        → Ingress viralt-stream (/mcp → viralt-mcp:8080, sem buffer)
```

- `ingress-stream.yaml` (Ingress `viralt-stream`): só `/mcp` → `viralt-mcp`, com `proxy-buffering`
  desligado e timeouts longos (o Streamable HTTP do MCP pode responder em SSE). O MCP não tem banco
  nem secrets (ConfigMap `viralt-mcp-env`: `ViraltApi__BaseUrl=http://viralt-api:8080`) e chama a
  API pelo Service interno; o `/health` dele é só da probe, não é publicado.
- O frontend é construído com `VITE_API_URL` vazio (mesma origem): o próprio Ingress envia `/api` e
  `/graphql` para a API. Os proxies `/api/` e `/graphql` do `frontend/nginx.conf` só servem ao
  `docker-compose.yml` local.
- Health: API em `/health` (readiness, inclui o banco); nginx em `/healthz`.
- A API aplica as migrations no startup (`Database__MigrateOnStartup=true` no ConfigMap); a
  `startupProbe` dá até 5 min para isso.

- Sem TLS no Ingress: o HTTPS termina na Cloudflare.
- A API recebe o IP real em `X-Forwarded-For` e `X-Forwarded-Proto: https`, e confia nesses
  headers (o Service é ClusterIP: só o ingress fala com ela).
- A Cloudflare corta requisições sem resposta por mais de ~100 s (erro 524).

## Secrets

| Nome no GitHub | Onde | Uso |
|---|---|---|
| `KUBECONFIG` | environment `production` | kubeconfig da ServiceAccount `viralt-deployer` (gerado no bootstrap) |
| `GHCR_PULL_USER` (variable) / `GHCR_PULL_TOKEN` | organização ou environment `production` | Secret `ghcr-pull` (PAT classic só com `read:packages`) |
| `VIRALT_CONNECTION_STRING` (obrigatório) | environment `production` | chave `ConnectionStrings__ViraltContext` do Secret `viralt-api-secrets` |
| `VIRALT_JWT_SECRET` (obrigatório, ≥ 32 bytes) | environment `production` | chave `Jwt__Secret` (a API não sobe sem ele) |
| `VIRALT_MAILERSEND_API_TOKEN` | environment `production` | chave `MailerSend__ApiToken` (sem ele, o envio de e-mail falha no primeiro uso; a pipeline avisa) |
| `VIRALT_S3_ACCESS_KEY` / `VIRALT_S3_SECRET_KEY` | environment `production` | chaves `S3__AccessKey` / `S3__SecretKey` (sem elas, o upload falha no primeiro uso; a pipeline avisa) |
| `VIRALT_BAZZUCAMEDIA_API_KEY` (opcional) | environment `production` | chave `BazzucaMedia__ApiKey` (header `X-BazzucaMedia-Key` do `ExternalController`) |
| `VIRALT_PAYMENT_API_KEY` (opcional) | environment `production` | chave `Asaas__ApiKey`; de produção (`$aact_prod_...`) ou do Sandbox (`$aact_hmlg_...`, cobranças de teste); a pipeline grava `Asaas__Environment` no Secret conforme a chave. Sem ela, pagamento desligado |
| `VIRALT_PAYMENT_WEBHOOK_TOKEN` (obrigatório com a chave) | environment `production` | chave `Asaas__WebhookToken` (`openssl rand -hex 32`; o mesmo do webhook `https://viralt.site/api/webhooks/payments`) |
| `VIRALT_SECRET_ENCRYPTION_KEY` (base64 de 32 bytes) | environment `production` | chave `Security__SecretEncryptionKey` (`openssl rand -base64 32`; cifra o cartão salvo; não troque depois de em uso) |

A configuração não secreta (Jwt, Frontend, Database, Cors, MailerSend from, S3 bucket/prefixo/região,
`Asaas__UserAgent`, `Asaas__TimeoutSeconds`, `Payments__*`)
fica em [`viralt/api-configmap.yaml`](viralt/api-configmap.yaml). O S3 já vem preenchido com o
bucket real, o mesmo usado em todos os ambientes (DigitalOcean Spaces): `S3__Region=nyc3`,
`S3__ServiceUrl=https://nyc3.digitaloceanspaces.com`,
`S3__PublicBaseUrl=https://emagine.nyc3.digitaloceanspaces.com` (origem do Spaces, sem CDN),
bucket `emagine`, prefixo `viralt/`. Só as chaves de acesso vêm dos secrets acima.

Os secrets do deploy SSH antigo (`PROD_HOST`, `PROD_USER`, `PROD_SSH_KEY`, `PROD_APP_DIR`) deixam
de ser usados e podem ser removidos do GitHub depois da troca validada.

## Bootstrap (admin, uma vez)

Requer `kubectl` na máquina do admin, com o kubeconfig **de admin** do cluster. Esse kubeconfig
nunca vai para o GitHub nem para o repositório.

O bootstrap altera o cluster compartilhado de produção: só é executado com o ok explícito do
usuário. Use o kubeconfig de admin explicitamente em cada sessão:

```bash
export KUBECONFIG="$HOME/.kube/do-nyc2-emagine-k8s.kubeconfig"
```

1. **Pré-requisitos**:
   - confirmar o owner do GHCR e o environment `production` (quadro no início deste arquivo);
   - banco PostgreSQL de produção criado e acessível a partir do cluster;
   - liberar o cluster no firewall do banco (Managed DB: *Trusted sources*), se for o caso;
   - zona `viralt.site` ativa na Cloudflare (seção "Domínio viralt.site na Cloudflare");
   - conferir a infra compartilhada: `kubectl -n ingress-nginx get deploy` e
     `kubectl -n cloudflared get pods` (2/2 Running).
2. **Namespace e credencial da pipeline** (gere o kubeconfig num diretório temporário fora do
   repositório):

   ```bash
   kubectl apply -f deploy/k8s/bootstrap/namespace.yaml
   kubectl apply -f deploy/k8s/bootstrap/deployer-rbac.yaml
   umask 077
   deploy/k8s/bootstrap/make-kubeconfig.sh > "$TMP/viralt-deployer.kubeconfig"
   KUBECONFIG="$TMP/viralt-deployer.kubeconfig" kubectl auth can-i create deployments -n viralt   # yes
   KUBECONFIG="$TMP/viralt-deployer.kubeconfig" kubectl auth can-i get pods -n kube-system          # no
   gh secret set KUBECONFIG --env production < "$TMP/viralt-deployer.kubeconfig"
   rm -f "$TMP/viralt-deployer.kubeconfig"
   ```

   Cadastrar também os demais secrets (tabela acima).

## Deploy

Só manual (um push em `main` não publica): Actions → **Deploy Production** → `ref` = `main` (ou
uma tag). A pipeline roda os testes (`dotnet test` em `backend/`, `npm ci && npm test && npm run
build` em `frontend/`), publica as imagens `ghcr.io/emaginebr/viralt-api`, `viralt-web` e `viralt-mcp` com as
tags `sha-<commit>`, `<ref>` e, em `main`, `latest`, cria os Secrets do cluster, aplica
`deploy/k8s/viralt` e espera o rollout. Se o rollout falhar, a pipeline imprime o diagnóstico
(describe e logs) e faz `kubectl rollout undo` para a revisão de antes do deploy em cada
Deployment que mudou. Conferir com `kubectl -n viralt get deploy,pods,ingress`.

Pela linha de comando (inclusive de um branch ainda não mergeado):

```bash
gh workflow run deploy-prod.yml --ref <branch> -f ref=<branch>
```

## Domínio viralt.site na Cloudflare

Produção atende só no apex `viralt.site`. O `www.viralt.site` é um redirect 301 da Cloudflare
(nunca no túnel nem no Ingress; não use `from-to-www-redirect`). O domínio antigo
foi aposentado: sem host de transição, sem redirect e sem origem CORS extra.
Os passos no painel da Cloudflare são feitos pelo usuário.

1. **Validar por dentro** antes de publicar a rota, depois do deploy com o host novo, com um pod
   temporário (sem `--rm`, que perde linhas da saída):

   ```bash
   kubectl -n viralt run routecheck --restart=Never --image=curlimages/curl:8.17.0 --command -- sh -c \
     "curl -s -H Host:viralt.site -H X-Forwarded-Proto:https http://ingress-nginx-controller.ingress-nginx.svc.cluster.local/healthz"
   kubectl -n viralt wait --for=jsonpath='{.status.phase}'=Succeeded pod/routecheck --timeout=90s
   kubectl -n viralt logs routecheck
   kubectl -n viralt delete pod routecheck
   ```

2. **Zona**: Cloudflare → Add a domain → `viralt.site` (plano Free basta). No registrador do
   domínio, trocar os nameservers pelos dois indicados pela Cloudflare e esperar a zona ficar
   **Active**.
3. **SSL/TLS** da zona `viralt.site`: modo de criptografia **Full**; SSL/TLS → Edge Certificates →
   **Always Use HTTPS** ligado.
4. **Rota no túnel**: Zero Trust → Networks → Tunnels → `emagine-k8s` → **Add route → Published
   application**: subdomínio **vazio**, domínio `viralt.site`, Service `HTTP`
   `ingress-nginx-controller.ingress-nginx.svc.cluster.local:80`.
   - Conferir no DNS da zona o CNAME `viralt.site` (apex) →
     `83e57102-a794-4d31-aa28-1852f8820ffc.cfargotunnel.com`, **proxied**. Se o painel não o criar,
     criar à mão (a Cloudflare achata o CNAME do apex).
5. **www**: DNS da zona → registro `www` **proxied** (ex.: CNAME `www` → `viralt.site`); Rules →
   Redirect Rules → regra com Request URL `https://www.viralt.site/*` → `https://viralt.site/${1}`,
   status **301**, preservando a query string.
6. **Confirmar que o tráfego chega ao cluster**: o log do ingress deve mostrar o IP público real
   dos clientes (`kubectl -n ingress-nginx logs deploy/ingress-nginx-controller --since=2m | grep viralt.site`).
   Resposta com `server: cloudflare` não prova nada. Se a API registrar um IP `10.109.x.x` (pod do
   cloudflared), o real-ip do ingress não está valendo. Conferir também
   `https://www.viralt.site/x?y=1` → 301 para `https://viralt.site/x?y=1`.
7. Rodar o roteiro de validação funcional do projeto (login, link de redefinição de senha, MCP em
   `https://viralt.site/mcp`, fluxos principais).
8. **Remover o domínio antigo**: Zero Trust → Networks → Tunnels → `emagine-k8s` → apagar a rota
   publicada `viralt.emagine.com.br`; DNS da zona `emagine.com.br` → apagar o registro
   `viralt.emagine.com.br` (CNAME para o túnel). Depois disso o host antigo deixa de responder.

**Reverter** (antes do passo 8): remover a rota `viralt.site` do túnel. Como o Ingress só aceita
`viralt.site`, voltar ao domínio antigo exige também reaplicar os manifestos da versão anterior
(Deploy Production com a ref anterior).

## Desligar o ambiente antigo

Só depois da troca validada: parar os containers antigos, retirar encaminhamentos do projeto em
proxies de outros servidores e remover do GitHub os secrets do deploy antigo (ex.: SSH).

## Operação

| Ação | Como |
|---|---|
| Deploy | manual: Actions → Deploy Production (`ref`) |
| Atenção no rollback | as migrations rodam no startup e não são desfeitas: voltar a uma imagem anterior a uma migration só é seguro se o schema novo for compatível com ela |
| Rollback rápido | Deploy Production com a tag anterior e `skip_tests=true` (a imagem já existe, o build é pulado) |
| Rollback de emergência | `kubectl -n viralt rollout undo deployment/viralt-api` (e `viralt-web`, `viralt-mcp`) |
| Logs | `kubectl -n viralt logs deploy/viralt-api --tail=200 -f` |
| Status | `kubectl -n viralt get deploy,pods,ingress -o wide` / `kubectl -n viralt describe pod <pod>` |
| Túnel | `kubectl -n cloudflared logs deploy/cloudflared --tail=50` (erro 1033 na Cloudflare = túnel sem conector) |
| Rotacionar a credencial da pipeline | apagar o Secret `viralt-deployer-token`, reaplicar `bootstrap/deployer-rbac.yaml`, gerar outro kubeconfig e atualizar o secret `KUBECONFIG` |
