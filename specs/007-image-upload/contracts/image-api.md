# Contrato: API de imagens e campos de campanha (`dotnet-developer`)

## `POST /api/image/campaign`

- Requer autenticação (`[Authorize]`, usuário de `User.GetUserId()`) e passa pelo rate limit padrão.
- Corpo `multipart/form-data`, com o campo `file`. `RequestSizeLimit` de 5 MB + 64 KB.
- **200**:

  ```json
  { "sucesso": true, "key": "campaigns/42/3f2a9c…c1.webp", "url": "https://…/viralt/campaigns/42/3f2a9c…c1.webp" }
  ```

- **400**, com `{ sucesso: false, mensagem }` e uma destas mensagens:
  - `"Nenhum arquivo enviado"`;
  - `"A imagem deve ter no máximo 5 MB"`;
  - `"Formato de imagem não suportado (use JPG, PNG, GIF ou WEBP)"`. Vale para assinatura inválida,
    SVG e qualquer outro tipo.
- **401**: sem token.
- **502**: falha do armazenamento (`S3StorageException`), com mensagem genérica que não expõe a
  chave ou o bucket.

`POST /api/image/uploadImageUser` (avatar) continua com o mesmo contrato, mas passa a usar o serviço
evoluído e a validação por assinatura.

## `IImageAppService` (Infra.Interfaces), evoluído conforme a skill `dotnet-s3`

```csharp
public interface IImageAppService
{
    Task<ImageUploadResult> UploadAsync(Stream content, string subFolder, CancellationToken ct = default);
    Task DeleteAsync(string key, CancellationToken ct = default);   // idempotente
    string GetImageUrl(string keyOrLegacyUrl);                        // chave → URL; http(s) → ele mesmo; vazio → ""
    string UploadFile(Stream stream, string fileName);                // legado (avatar), reimplementado sobre UploadAsync
}
```

- `UploadAsync` detecta o tipo pela assinatura e devolve `{ Key, ContentType, Size }`, ou lança
  `InvalidImageException`.
- A chave nunca contém `..`, `\` ou barra inicial. Toda operação monta `Prefix + key` e confere que o
  resultado continua dentro do prefixo.

Helper de domínio `CampaignImageRules`:

- `IsPlatformKey(value)`;
- `IsOwnedBy(value, userId)`;
- `ValidateIncoming(newValue, currentValue, userId)` → ok ou erro (data-model §4).

## Campanha: escrita (`CampaignInsertInfo` / `CampaignUpdateInfo` e equivalentes)

- `LogoImage`, `TopImage` e `BgImage` aceitam o valor que segue as regras do data-model §4.
- Campos novos: `BgImageMode` (enum, padrão `Cover`) e `BgOverlay` (enum, padrão `Medium`). Valores
  fora do enum dão 400 (FluentValidation).
- `PrizeInfo.Image` segue as mesmas regras.
- Depois do `SaveChanges`, as chaves substituídas ou removidas são apagadas com `DeleteAsync`, em
  best-effort com log.

## Campanha: leitura (REST, GraphQL admin e público)

- A campanha ganha os campos calculados `logoImageUrl`, `topImageUrl` e `bgImageUrl`, mais
  `bgImageMode` e `bgOverlay`.
- O prêmio ganha `imageUrl`.
- No GraphQL, os campos vêm de type extensions (skill `dotnet-graphql`) que resolvem pelo
  `IImageAppService.GetImageUrl`, nos schemas Admin e Public.
- Os campos brutos (`logoImage` etc.) continuam expostos no schema Admin, que os usa ao reenviar. No
  Public, só os `*Url` são necessários.

## Configuração

| Chave .NET | Docker (`docker-compose.yml`) | Observação |
|---|---|---|
| `S3__AccessKey` | `${VIRALT_S3_ACCESS_KEY:-${S3_ACCESS_KEY}}` | secret, só em `.env` |
| `S3__SecretKey` | `${VIRALT_S3_SECRET_KEY:-${S3_SECRET_KEY}}` | secret, só em `.env` |

Bucket, prefixo, região, endpoint e base pública continuam com as chaves atuais. No `.env.example`,
as variáveis passam a se chamar `VIRALT_S3_ACCESS_KEY` e `VIRALT_S3_SECRET_KEY`.

## Testes (`qa-developer`, xUnit + Moq)

- **`ImageAppService`**:
  - detecção por assinatura: os 4 formatos aceitos, mais SVG, PDF e `.png` falso, recusados;
  - montagem da chave e da URL;
  - path traversal recusado;
  - `DeleteAsync` idempotente.
- **`CampaignImageRules`**: todas as linhas do data-model §4.
- **Serviços**: troca e remoção apagam a chave anterior, e o legado nunca é apagado.
- **`ImageController.Campaign`**: 200, os 3 casos de 400 e 401.
