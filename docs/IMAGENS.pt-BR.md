# Imagens da campanha

> Como funciona o upload de imagens (logo da marca, capa, fundo e prêmio): formatos, endpoint, armazenamento no S3, regras ao salvar, limpeza, opções do fundo e configuração.

**Created:** 2026-12-06
**Last Updated:** 2026-12-11

---

## Sumário

1. [Onde há imagem](#onde-há-imagem)
2. [Só envio de arquivo](#só-envio-de-arquivo)
3. [Endpoint de upload](#endpoint-de-upload)
4. [Armazenamento](#armazenamento)
5. [Regras ao salvar](#regras-ao-salvar)
6. [Limpeza dos arquivos](#limpeza-dos-arquivos)
7. [Imagem de fundo: modo e camada](#imagem-de-fundo-modo-e-camada)
8. [Configuração](#configuração)
9. [Referência para desenvolvimento](#referência-para-desenvolvimento)

---

## Onde há imagem

| Imagem | Onde o organizador define | Onde aparece | Campo salvo | Campo de leitura |
|---|---|---|---|---|
| **Logo da marca** | Cadastro da marca (`/brands/new`, `/brands/:brandId`, seção Identidade) | Header da página pública, widget, preview e confirmação de e-mail de todas as campanhas da marca, cartão "Quem promove" e lista de marcas | `brands.logo_image` | `logoImageUrl` (da marca e, igual, da campanha) |
| **Capa** | Passo Aparência | Topo da página pública, do widget e do preview. Também é o `og:image` (imagem exibida ao compartilhar o link) | `campaigns.top_image` | `topImageUrl` |
| **Fundo** | Passo Aparência | Atrás do conteúdo da página pública, do widget e do preview | `campaigns.bg_image` | `bgImageUrl` |
| **Prêmio** | Passo Prêmios (um por prêmio) | Cartão do prêmio (`PrizeCard`) | `prizes.image` | `imageUrl` |

Na tela de revisão do construtor, cada imagem aparece como miniatura (ou "Não definida"), e o fundo mostra também o modo e a camada (por exemplo, "Cobrir · camada Média").

### Logo da marca

O logo é **sempre o da marca** (feature 014; regra fechada na feature 015, veja [`MARCAS.pt-BR.md`](MARCAS.pt-BR.md#logo)):

- O organizador envia o logo no cadastro da marca, pelo mesmo `ImageUpload` (`aspect="logo"`) e o mesmo `POST /api/image/campaign`. A chave segue a mesma regra (`campaigns/{userId}/{guid}.{ext}`) e passa por `CampaignImageRules.ValidateIncoming` ao salvar a marca.
- **Leitura**: o `logoImageUrl` da campanha é o **logo da marca**, ou `null` quando a marca não tem logo (o logo da marca é opcional; o header mostra só o nome da marca). O `logoImage` da campanha sai sempre `null`.
- **Escrita**: `insert`, `update` e `duplicate` ignoram o `logoImage` da entrada e gravam `campaigns.logo_image = null`.
- **Logo legado descartado**: a migration `DiscardCampaignLegacyLogo` (feature 015) zerou `campaigns.logo_image` em todas as campanhas, que passaram a mostrar o logo da marca na hora. O legado não foi copiado para a marca, e a coluna ficou só por compatibilidade. Os arquivos no S3 não foram apagados pela migration (veja [Limpeza dos arquivos](#limpeza-dos-arquivos)).
- No passo Aparência e na revisão, o lugar do logo mostra o logo da marca (ou a inicial) com o botão "Editar marca", que abre a marca em nova aba.

Ficam fora desta feature: a foto de perfil do organizador (que já tinha upload próprio, `POST /api/image/uploadImageUser`), os envios de participantes em concursos, os ícones das ações de pontuar e os links que não são imagem (termos, redirecionamento, URL das tarefas, vídeo).

---

## Só envio de arquivo

- Os campos de imagem usam o componente `ImageUpload` (`frontend/src/Components/ui/ImageUpload.tsx`): seletor de arquivo ou arrastar e soltar, com progresso, miniatura e as ações **Trocar** e **Remover**. **Não existe campo para colar link.**
- **Formatos aceitos:** JPG, PNG, GIF e WEBP, até **5 MB**, um arquivo por vez.
- **O tipo é detectado pelo conteúdo** (assinatura do arquivo, os *magic bytes*), não pela extensão nem pelo `Content-Type` enviado pelo navegador:

| Formato | Assinatura | Extensão gravada | `Content-Type` gravado |
|---|---|---|---|
| JPEG | `FF D8 FF` | `jpg` | `image/jpeg` |
| PNG | `89 50 4E 47 0D 0A 1A 0A` | `png` | `image/png` |
| GIF | `GIF87a` ou `GIF89a` | `gif` | `image/gif` |
| WEBP | `RIFF....WEBP` | `webp` | `image/webp` |

- SVG (que pode conter script), PDF, um `.png` que não é PNG e qualquer outro conteúdo são recusados.
- O frontend valida tamanho e tipo antes de enviar, para recusar na hora. O servidor continua sendo a fonte da verdade.
- Não há redimensionamento nem compressão no servidor. Imagens grandes em dimensões são exibidas ajustadas pelo navegador.
- Enquanto houver um envio em andamento, "Salvar", "Publicar" e "Próximo: Revisar" ficam desabilitados, com a dica "Aguarde o envio das imagens terminar para salvar."
- **Links antigos** (`http`/`https` salvos antes desta feature) continuam exibidos. No construtor, aparecem como "Imagem atual" / "Imagem por link (antiga)", e só podem ser trocados por um arquivo enviado ou removidos.

---

## Endpoint de upload

### `POST /api/image/campaign`

- **Autenticação:** obrigatória (JWT Bearer). O dono é o usuário do token (`User.GetUserId()`).
- **Corpo:** `multipart/form-data` com o campo `file`.
- **Limite da requisição:** 5 MB + 64 KB (`RequestSizeLimit`). O arquivo em si é limitado a 5 MB.

```bash
curl -X POST https://<host>/api/image/campaign \
  -H "Authorization: Bearer <token>" \
  -F "file=@logo.png"
```

### Respostas

**200**: imagem gravada. O cliente guarda a `key` no formulário e exibe a `url`.

```json
{ "sucesso": true, "key": "campaigns/42/3f2a9c0d8e7b4a6f9c1d2e3f4a5b6c7d.png", "url": "https://<base pública>/viralt/campaigns/42/3f2a9c0d8e7b4a6f9c1d2e3f4a5b6c7d.png" }
```

| Status | Quando | Corpo |
|---|---|---|
| `400` | Nenhum arquivo, ou arquivo vazio | `{ "sucesso": false, "mensagem": "Nenhum arquivo enviado" }` |
| `400` | Arquivo maior que 5 MB | `{ "sucesso": false, "mensagem": "A imagem deve ter no máximo 5 MB" }` |
| `400` | Conteúdo que não é JPG, PNG, GIF nem WEBP (inclui SVG) | `{ "sucesso": false, "mensagem": "Formato de imagem não suportado (use JPG, PNG, GIF ou WEBP)" }` |
| `401` | Sem token ou token inválido | — |
| `413` | Requisição acima de 5 MB + 64 KB, recusada pelo servidor antes de chegar ao controller | Resposta do servidor (sem o JSON da API) |
| `502` | Falha do armazenamento (S3) | `{ "sucesso": false, "mensagem": "Não foi possível salvar a imagem agora. Tente novamente em instantes." }` |

A mensagem do `502` é genérica: não expõe chave, bucket nem credenciais. A causa real (por exemplo, `NoSuchBucket`, `InvalidAccessKeyId`, `AccessDenied`) vai só para o log da API.

No frontend, `Services/imageService.ts` (`uploadCampaignImage`) envia com `XMLHttpRequest` para ter o progresso, usa o mesmo `Authorization` de `getHeaders(true)`, segue o fluxo de sessão expirada em `401` e exibe a `mensagem` da API como erro.

---

## Armazenamento

- **Bucket e prefixo:** bucket `emagine`, prefixo `viralt/` (`S3__BucketName`, `S3__Prefix`). Nenhum serviço intermediário: a API grava direto no S3 (ou compatível) por `IImageAppService` / `ImageAppService`, em `Viralt.Infra/AppServices`.
- **Chave:** `campaigns/{userId}/{guid}.{ext}`, relativa ao prefixo. O `guid` tem 32 caracteres hexadecimais minúsculos e a `ext` vem do tipo detectado. No bucket, o objeto fica em `viralt/campaigns/{userId}/{guid}.{ext}`.
- **Proteção de caminho:** a chave nunca contém `..`, `\`, barra inicial nem esquema de URL, e toda operação confere que `Prefix + chave` continua dentro do prefixo.
- **Leitura pública pela ACL do objeto:** cada imagem é gravada com a ACL `public-read` (`S3CannedACL.PublicRead`). O bucket `emagine` não tem bucket policy, e a chave do Spaces usada pelo Viralt não tem permissão para definir uma (a tentativa responde `403`), mas pode definir a ACL de cada objeto. Sem bucket policy e sem ACL pública, a URL pública da imagem responde `403 AccessDenied`.
- **Arquivos de participantes continuam privados:** os envios da feature 009 (`viralt/submissions/`) são gravados com ACL `private` e não são afetados por esta regra (veja [Privacidade dos arquivos](METODOS_DE_PONTUAR.pt-BR.md#privacidade-dos-arquivos)). Por isso, **não** se deve criar uma bucket policy de leitura pública que cubra todo o prefixo `viralt/`: ela tornaria públicos também os comprovantes.

### Imagens enviadas antes da ACL pública

As imagens gravadas antes desta mudança ficaram sem ACL pública e respondem `403` pela URL pública. Cada uma precisa ter a ACL ajustada para `public-read` **uma única vez** (por exemplo, pelo painel do DigitalOcean Spaces ou por um cliente S3 com a chave do Viralt). As 8 imagens das campanhas de exemplo 52 e 53 já foram corrigidas em 2026-12-10. Imagens enviadas depois da mudança já nascem públicas e não exigem nenhuma ação.

### O banco guarda a chave, a leitura expõe a URL

O banco guarda a **chave relativa**, nunca a URL completa (a URL muda por ambiente, bucket ou CDN, e as colunas têm `varchar(80)`). Na leitura (REST, GraphQL Admin e GraphQL Public), a API calcula os campos `*Url`:

| Valor salvo | URL devolvida em `logoImageUrl`, `topImageUrl`, `bgImageUrl`, `imageUrl` |
|---|---|
| Chave da plataforma | `{S3__PublicBaseUrl}/{S3__Prefix}{chave}`. Sem `PublicBaseUrl`: `{S3__ServiceUrl}/{bucket}/...` ou, na AWS, `https://{bucket}.s3.{região}.amazonaws.com/...` |
| Link legado `http(s)://...` | O próprio link |
| Vazio | `null` |

O frontend sempre **exibe** o `*Url` e **devolve a chave** ao salvar. Os campos brutos (`logoImage`, `topImage`, `bgImage`, `image`) continuam no schema Admin, que os reenvia ao salvar.

---

## Regras ao salvar

Ao salvar uma campanha (`insert`/`update`), um prêmio ou uma marca (`api/Brand/insert`/`update`, campo `logoImage`), cada campo de imagem passa por `CampaignImageRules.ValidateIncoming` (`backend/Viralt.Domain/Services/CampaignImageRules.cs`):

| Valor enviado | Resultado |
|---|---|
| `""` ou `null` | Aceito: limpa o campo |
| Igual ao valor já salvo (inclui link legado) | Aceito: mantém |
| Chave `campaigns/{id do usuário logado}/{32 hex}.{jpg\|png\|gif\|webp}` | Aceito |
| Chave de outro organizador, chave em formato inválido ou **link `http(s)` novo** | **400** `"Imagem inválida: envie um arquivo"` |

- A regra garante, no backend, que o organizador só aponta para arquivos que **ele mesmo** enviou e que nenhum link novo é aceito (não só na interface).
- Campanha ou prêmio de outro organizador continua respondendo `404`, como nas demais rotas do painel.
- `bgImageMode` e `bgOverlay` fora dos valores do enum respondem `400` (FluentValidation).

---

## Limpeza dos arquivos

Depois que a alteração é gravada no banco, o `CampaignImageCleanupService` apaga do armazenamento as chaves que deixaram de ser usadas:

- **Quando:** ao trocar ou remover uma imagem e salvar (campanha, prêmio ou logo da marca), ao excluir um prêmio, uma campanha ou uma marca.
- **Só chaves da plataforma:** links legados `http(s)` nunca são apagados.
- **Só se ninguém mais usa:** antes de apagar, `ICampaignRepository.IsImageReferenced` confere se alguma campanha (`logo_image`, capa, fundo), prêmio ou **marca** (`brands.logo_image`) ainda referencia a chave. Se sim, o arquivo fica. Isso protege, por exemplo, uma chave usada ao mesmo tempo como capa de uma campanha e como logo da marca.
- **Logos legados:** os arquivos dos logos próprios de campanha descartados pela migration `DiscardCampaignLegacyLogo` ficam no bucket (exclusão irreversível, fora do escopo). Se uma campanha ainda tiver um logo legado gravado ao ser salva, o `update` o descarta e a limpeza libera o arquivo quando nada mais o referencia.
- **Duplicar campanha compartilha os arquivos:** a cópia aponta para as mesmas chaves da original. Trocar a imagem numa delas não apaga o arquivo enquanto a outra ainda o usa.
- **Best-effort:** uma falha do S3 ou da consulta só gera log de aviso. O salvamento já concluído não é desfeito e o usuário não vê erro; o arquivo fica órfão no bucket.
- **Órfãos de envios não salvos permanecem:** uma imagem enviada e descartada (o organizador trocou de novo antes de salvar, removeu ou saiu sem salvar) fica no bucket. Não há limpeza automática nesta feature. "Remover" no construtor não apaga nada antes de salvar.

### Fluxo envio → salvar → limpeza

```mermaid
flowchart TD
    pick(["Organizador escolhe o arquivo"]) --> client{"Frontend: até 5 MB e tipo de imagem?"}
    client -- não --> errc["Erro no campo, valor anterior mantido"]
    client -- sim --> up["POST /api/image/campaign"]
    up --> sig{"Assinatura JPG/PNG/GIF/WEBP e até 5 MB?"}
    sig -- não --> e400["400 com o motivo"]
    sig -- sim --> s3["Grava viralt/campaigns/{userId}/{guid}.{ext} no S3<br/>com ACL public-read"]
    s3 -- falha --> e502["502 genérico"]
    s3 --> resp["200: key + url"]
    resp --> form["Formulário guarda key e exibe url no preview"]
    form --> save["Salvar campanha ou prêmio"]
    save --> rule{"CampaignImageRules: vazio, igual ao salvo<br/>ou chave do próprio usuário?"}
    rule -- não --> e400b["400 Imagem inválida: envie um arquivo"]
    rule -- sim --> db["Grava a chave no banco"]
    db --> changed{"Chave anterior trocada ou removida?"}
    changed -- não --> fim(["Fim"])
    changed -- sim --> legacy{"Chave da plataforma<br/>e sem outra referência?"}
    legacy -- não --> keep["Mantém o arquivo<br/>(link legado ou compartilhado)"]
    legacy -- sim --> del["DeleteAsync da chave anterior<br/>(best-effort, falha só gera log)"]
```

---

## Imagem de fundo: modo e camada

Com imagem de fundo definida, o passo Aparência mostra duas opções. Os valores são fixos (enums em `backend/Viralt.DTO/Campaign/`, espelhados em `frontend/src/types/campaign.ts`) e gravados como `smallint`.

### Modo (`BgImageMode`, coluna `bg_image_mode`)

| Valor | Enum | Rótulo | Comportamento |
|---|---|---|---|
| 1 | `Cover` (**padrão**) | Cobrir | Cobre a área da campanha sem distorcer e rola com a página |
| 2 | `Tile` | Repetir em mosaico | Repete a imagem no tamanho natural, a partir do canto superior esquerdo. Bom para texturas |
| 3 | `Fixed` | Fixa ao rolar | A imagem fica parada enquanto o conteúdo rola. Em dispositivos de toque (`hover: none` ou `pointer: coarse`) cai para rolagem normal e fica igual a Cobrir |

"Fixa ao rolar" é exibida como **Cobrir no preview do construtor e no widget**. No preview aparece a nota "No preview o fundo rola junto. Na página publicada ele fica parado ao rolar (exceto em celulares)."

### Camada (`BgOverlay`, coluna `bg_overlay`)

Uma camada na cor de fundo do tom ativo da campanha (`--color-background`) fica sobre a imagem: clareia no tom claro e escurece no tom escuro.

| Valor | Enum | Rótulo | Opacidade (tom claro) | Opacidade (tom escuro) |
|---|---|---|---|---|
| 0 | `None` | Nenhuma | 0 (camada não renderizada) | 0 |
| 1 | `Light` | Leve | 0,35 | 0,45 |
| 2 | `Medium` (**padrão**) | Média | 0,55 | 0,65 |
| 3 | `Strong` | Forte | 0,75 | 0,80 |

Os valores vêm dos tokens `--overlay-none`, `--overlay-light`, `--overlay-medium` e `--overlay-strong` (`docs/design/theme.css`).

### Legibilidade

- **O conteúdo fica sempre em superfície sólida.** Com imagem de fundo, header, rodapé e as seções Tarefas, Prêmios e Ranking ganham painéis `bg-surface`. A camada é só um ajuste visual, não a garantia de contraste: textos e controles mantêm AA (WCAG 2.1) com qualquer imagem, modo e camada.
- A **cor de fundo** da campanha (escolhida ou padrão) fica por baixo e aparece enquanto a imagem carrega ou se ela falhar.
- Em nenhum modo há rolagem horizontal entre 320 e 1920 px.

Detalhes visuais (camadas, classes, tabela de contraste) em [`docs/design/components.md`](design/components.md) §23 a §26 e em [`docs/design/tokens.md`](design/tokens.md) §8.4.

---

## Configuração

### API (`appsettings` ou variáveis de ambiente)

| Chave | Padrão | Descrição |
|---|---|---|
| `S3__BucketName` | `emagine` | Bucket do DigitalOcean Spaces |
| `S3__Prefix` | `viralt/` | Pasta do projeto no bucket |
| `S3__Region` | `nyc3` | Região do bucket |
| `S3__ServiceUrl` | `https://nyc3.digitaloceanspaces.com` | Endpoint do DigitalOcean Spaces |
| `S3__PublicBaseUrl` | `https://emagine.nyc3.digitaloceanspaces.com` | Base pública das URLs (origem do Spaces, sem CDN) |
| `S3__AccessKey`, `S3__SecretKey` | — | **Secrets.** Credenciais do bucket. Únicos valores que cada ambiente precisa fornecer |

Os valores não secretos acima já são o padrão em `appsettings`, `docker-compose.yml`, `.env.example` e no configmap do cluster (`deploy/k8s/`), iguais em todos os ambientes (Development, Docker local e Production).

A configuração é validada no **primeiro uso** (upload ou exclusão), não na subida da API: sem ela, o envio falha com `502` e a causa vai para o log.

> **Não existe S3 falso ou local.** O Viralt usa o bucket real em todos os ambientes; não há MinIO, s3mock nem outro emulador. Rodando localmente (`dotnet run` ou Docker Compose), os uploads vão para o bucket `emagine` de verdade, sob o prefixo `viralt/`. Por isso, para enviar imagens localmente é preciso preencher `VIRALT_S3_ACCESS_KEY` / `VIRALT_S3_SECRET_KEY` no `.env`; no cluster, elas vêm dos secrets do environment `production` do GitHub. Os arquivos enviados pelos participantes (comprovantes e uploads, feature 009) ficam no mesmo bucket, em `viralt/submissions/`, com **ACL privada**, enquanto as imagens de campanha usam ACL `public-read` (veja [Privacidade dos arquivos](METODOS_DE_PONTUAR.pt-BR.md#privacidade-dos-arquivos)).

### Docker Compose (`.env`)

| Variável do `.env` | Vira na API |
|---|---|
| `S3_BUCKET_NAME` (padrão `emagine`) | `S3__BucketName` |
| `S3_PREFIX` (padrão `viralt/`) | `S3__Prefix` |
| `S3_REGION` (padrão `nyc3`) | `S3__Region` |
| `S3_SERVICE_URL` (padrão `https://nyc3.digitaloceanspaces.com`) | `S3__ServiceUrl` |
| `S3_PUBLIC_BASE_URL` (padrão `https://emagine.nyc3.digitaloceanspaces.com`) | `S3__PublicBaseUrl` |
| `VIRALT_S3_ACCESS_KEY` | `S3__AccessKey` |
| `VIRALT_S3_SECRET_KEY` | `S3__SecretKey` |

- Os nomes antigos `S3_ACCESS_KEY` e `S3_SECRET_KEY` ainda são aceitos no `docker-compose.yml` como fallback (`${VIRALT_S3_ACCESS_KEY:-${S3_ACCESS_KEY}}`), para não quebrar `.env` existentes. Prefira os nomes novos, que são os mesmos do cluster e dos secrets do GitHub.
- **Secrets nunca são versionados:** preencha as chaves só no `.env` local (o `.env.example` traz os nomes vazios) e, em produção, nos secrets `VIRALT_*` do environment `production` do GitHub.
- O teste de integração do S3 em `Viralt.Tests` é pulado sem `S3__AccessKey`.

---

## Referência para desenvolvimento

### Dados

| Tabela | Coluna | Tipo | Conteúdo |
|---|---|---|---|
| `campaigns` | `logo_image`, `top_image`, `bg_image` | `varchar(80)` null | Chave relativa, link legado ou vazio (`logo_image` sempre `null` desde a feature 015; coluna mantida por compatibilidade) |
| `brands` | `logo_image` | `varchar(80)` null | Logo da marca: chave relativa ou vazio |
| `campaigns` | `bg_image_mode` | `smallint` not null, padrão `1` | `BgImageMode` |
| `campaigns` | `bg_overlay` | `smallint` not null, padrão `2` | `BgOverlay` |
| `prizes` | `image` | `varchar(80)` null | Chave relativa, link legado ou vazio |

A migration `AddCampaignBackgroundOptions` adiciona as duas colunas novas. Nenhum dado existente é convertido.

### Ciclo de vida do arquivo

```text
enviado (órfão) ─salvar campanha─▶ referenciado ─trocar/remover e salvar─▶ apagado
```

### Arquivos principais

| Camada | Arquivo |
|---|---|
| Endpoint | `backend/Viralt.API/Controllers/ImageController.cs` |
| Tratamento de erros (400/502) | `backend/Viralt.API/Controllers/ViraltControllerBase.cs` |
| Armazenamento S3 | `backend/Viralt.Infra/AppServices/ImageAppService.cs` |
| Contrato | `backend/Viralt.Infra.Interfaces/AppServices/IImageAppService.cs` |
| Regras ao salvar | `backend/Viralt.Domain/Services/CampaignImageRules.cs` |
| Limpeza | `backend/Viralt.Domain/Services/CampaignImageCleanupService.cs` |
| Enums do fundo | `backend/Viralt.DTO/Campaign/BgImageMode.cs`, `backend/Viralt.DTO/Campaign/BgOverlay.cs` |
| Upload (frontend) | `frontend/src/Services/imageService.ts` |
| Componente de envio | `frontend/src/Components/ui/ImageUpload.tsx` |
| Página da campanha | `frontend/src/Components/CampaignPageView/index.tsx` |
| `og:image` | `frontend/src/Services/metaTags.ts` |
| Logo da marca (serviço e formulário) | `backend/Viralt.Domain/Services/BrandService.cs`, `frontend/src/Pages/BrandFormPage/` |
| Especificação da feature | `specs/007-image-upload/`; logo da marca em `specs/014-brands/` (research R5) e `specs/015-campaign-insights/` (research R7) |
