# Research: feature 007 (upload de imagens)

## R1. Evoluir o `ImageAppService` em vez de criar um `S3AppService`

- **Decision**: manter os nomes `IImageAppService` / `ImageAppService`, que estão na constitution
  (tabela de integrações). Por dentro, a implementação passa a seguir a skill `dotnet-s3`:
  - métodos assíncronos com `CancellationToken`;
  - subpasta por uso e nome único `{guid}.{ext}`;
  - `DeleteAsync` idempotente;
  - proteção contra path traversal (a chave nunca sai do prefixo do projeto);
  - `Content-Type` correto e erros mapeados em `S3StorageException`;
  - cliente com `RequestChecksumCalculation` e `ResponseChecksumValidation` em `WHEN_REQUIRED`.
- **Rationale**: a skill manda evoluir o armazenamento que já existe em vez de duplicá-lo. Renomear
  o serviço exigiria emendar a constitution sem ganho funcional.
- **Configuração**:
  - As chaves continuam as da constitution: `S3__BucketName`, `S3__Prefix` (= `Folder` na skill),
    `S3__Region`, `S3__ServiceUrl` e `S3__PublicBaseUrl` (= `PublicUrl` na skill).
  - A validação da skill (`Validate()`) roda no primeiro uso, não na subida, para manter a regra da
    constitution: "S3 ausente falha no primeiro uso".
- **Alternatives**: `IS3AppService` novo ao lado do atual (descartado: duplicação); renomear e emendar
  a constitution (descartado: sem ganho).

## R2. O banco guarda a chave relativa, não a URL

- **Decision**: os campos `logo_image`, `top_image` e `bg_image` de `campaigns` e o `image` de
  `prizes` passam a guardar a **chave relativa ao prefixo** das imagens enviadas (ex.:
  `campaigns/42/3f2a…c1.webp`). Esta é a regra 3 da skill.
  - Valores legados que começam com `http://` ou `https://` (links externos) continuam válidos e são
    exibidos como estão.
- **Rationale**:
  - A URL muda por ambiente (bucket, CDN).
  - As colunas têm `varchar(80)`: uma chave cabe (cerca de 60 caracteres), uma URL completa
    frequentemente não.
- **Alternatives**: guardar a URL completa (descartado: viola a skill e estoura 80 caracteres);
  ampliar as colunas (desnecessário).

## R3. Contrato: chave na escrita, URL resolvida na leitura

- **Decision**:
  - DTOs de escrita: `LogoImage`, `TopImage`, `BgImage` e `Prize.Image` recebem a **chave**, ou o
    valor legado inalterado, ou vazio.
  - DTOs e tipos GraphQL de leitura ganham campos calculados `LogoImageUrl`, `TopImageUrl`,
    `BgImageUrl` e `ImageUrl`:
    - chave → URL pública (`S3__PublicBaseUrl` ou padrão AWS);
    - legado `http(s)` → o próprio valor;
    - vazio → `null`.
  - O frontend exibe sempre o `*Url` e devolve a chave ao salvar.
- **Rationale**: o frontend nunca monta URL de bucket, e a troca de CDN não exige migração.

## R4. Dono da imagem e validação ao salvar

- **Decision**:
  - O upload grava em `campaigns/{userId}/{guid}.{ext}`.
  - Ao salvar uma campanha ou um prêmio, cada campo de imagem só é aceito se for:
    - vazio;
    - igual ao valor já salvo (inclui o legado);
    - uma chave que começa com `campaigns/{userIdAtual}/` e tem formato válido.

    Fora disso a resposta é `400`.
  - Novos links `http(s)` digitados são recusados (clarificação 1: só envio de arquivo), salvo se
    forem iguais ao valor já salvo.
- **Rationale**: impede que um organizador aponte para o arquivo de outro e cumpre o "só envio" no
  backend, não só na UI.

## R5. Upload pela API (multipart), não por URL pré-assinada

- **Decision**: `POST /api/image/campaign` (multipart, campo `file`), autenticado, devolve
  `{ sucesso, key, url }`.
  - No frontend, o envio usa `XMLHttpRequest` para ter progresso (`upload.onprogress`), com o mesmo
    `Authorization` do `getHeaders(true)` e o mesmo tratamento de 401.
- **Rationale**:
  - O servidor valida o conteúdo (R6) antes de gravar.
  - Não exige CORS no bucket.
  - 5 MB é pequeno para passar pela API.
- **Alternatives**: PUT pré-assinado direto no bucket (descartado: sem validação de conteúdo e com
  CORS por provedor).

## R6. Validação do arquivo

- **Decision**:
  - Até 5 MB (`RequestSizeLimit` mais checagem).
  - Tipo detectado pela **assinatura do arquivo** (magic bytes): JPEG `FF D8 FF`, PNG `89 50 4E 47`,
    GIF `GIF87a`/`GIF89a`, WEBP `RIFF....WEBP`. Extensão e `Content-Type` gravados vêm do tipo
    detectado, não do nome enviado.
  - SVG e qualquer outro formato são recusados com mensagem que diz o motivo e o limite.
- **Rationale**: a extensão e o `Content-Type` do cliente não são confiáveis. SVG permite script.

## R7. Remoção do arquivo anterior

- **Decision**: depois de salvar com sucesso, apagar do armazenamento, em modo best-effort (falha só
  gera log, sem erro para o usuário):
  - a chave anterior de cada campo trocado ou removido, se for uma chave da plataforma;
  - as chaves dos prêmios removidos.

  Links legados nunca são apagados. Arquivos órfãos de uploads não salvos ficam no bucket; não há
  limpeza automática nesta feature.
- **Rationale**: cumpre o FR-007 sem transação distribuída.

## R8. Fundo: modo e camada

- **Decision**: dois campos novos em `campaigns`:
  - `bg_image_mode` (smallint): 1 = Cover (padrão), 2 = Tile, 3 = Fixed;
  - `bg_overlay` (smallint): 0 = None, 1 = Light, 2 = Medium (padrão), 3 = Strong.

  Em C# e TS são enums com valores fixos. A legibilidade não depende da camada: o conteúdo da
  campanha fica sobre superfícies sólidas (`bg-surface`), e a camada só ajusta o visual (FR-009).
  - **Opacidades da camada**: o `ux-designer` define. Ponto de partida: 0, 0,35, 0,55 e 0,75.
  - **Cor da camada**: `--color-background` do tom ativo (`data-tone`).
  - **Fixed**: `background-attachment: fixed`, com queda para `scroll` em dispositivos de toque, onde
    o fixo falha (iOS).
  - **Cover**: `background-size: cover`.
  - **Tile**: `repeat`, no tamanho natural.
- **Rationale**: atende à clarificação 2 sem abrir mão do AA.

## R9. Capa

- **Decision**:
  - O campo `top_image` passa a ser editável no passo Aparência.
  - Aparece no topo da página pública, do widget e do preview, como já é renderizado hoje, mas usando
    o `TopImageUrl`.
  - A página pública e o widget passam a preencher o `og:image` com a URL resolvida.
- **Rationale**: clarificação 3.

## R10. Nomes das variáveis de ambiente das chaves

- **Decision**: seguir a regra da skill de usar `VIRALT_S3_ACCESS_KEY` e `VIRALT_S3_SECRET_KEY`.
  - No `docker-compose.yml`: `S3__AccessKey: ${VIRALT_S3_ACCESS_KEY:-${S3_ACCESS_KEY}}`, mantendo o
    nome antigo como fallback para não quebrar `.env` existentes.
  - O `.env.example` passa a usar o nome novo.
  - O cluster e o GitHub já usam `VIRALT_S3_*`.
- **Rationale**: alinha o local com o cluster sem exigir edição imediata do `.env` do usuário.

## R11. Componente de envio

- **Decision**: um componente novo `Components/ui/ImageUpload`, especificado pelo `ux-designer` e
  feito sobre o `FileInput` existente. Ele cobre:
  - dropzone e botão (teclado);
  - progresso (`role="progressbar"`);
  - miniatura com `alt` e nome do arquivo;
  - ações "Trocar" e "Remover";
  - erros em `Alert` e anúncios em `aria-live`;
  - proporções sugeridas por uso (logo, capa, fundo, prêmio).

  O construtor bloqueia "Salvar"/"Publicar" enquanto houver envio em andamento (FR-014).
- **Rationale**: um único componente para os quatro usos, consistente com o design system.

## R12. Fora do escopo confirmado

- `brands.logo_image`: sem UI hoje.
- Avatar do organizador: já usa `uploadImageUser`, cujo comportamento é mantido sobre o serviço
  evoluído.
- Envios de concurso.
- Ícones das ações de pontuar.
- Links que não são imagem.
