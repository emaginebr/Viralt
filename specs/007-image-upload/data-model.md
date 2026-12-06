# Data model: feature 007

## 1. `campaigns` (alterada)

| Coluna | Tipo | Mudança | Conteúdo |
|---|---|---|---|
| `logo_image` | varchar(80) null | semântica | chave relativa (`campaigns/{userId}/{guid}.{ext}`) **ou** link legado `http(s)` **ou** vazio |
| `top_image` | varchar(80) null | semântica + editável | idem (capa) |
| `bg_image` | varchar(80) null | semântica + editável | idem (fundo) |
| `bg_image_mode` | smallint not null default 1 | **nova** | `BgImageMode`: 1 Cover, 2 Tile, 3 Fixed |
| `bg_overlay` | smallint not null default 2 | **nova** | `BgOverlay`: 0 None, 1 Light, 2 Medium, 3 Strong |

A migration EF Core `AddCampaignBackgroundOptions` adiciona as duas colunas com valores padrão.
Nenhum dado existente é convertido: os links legados continuam como estão.

## 2. `prizes` (alterada só na semântica)

| Coluna | Tipo | Conteúdo |
|---|---|---|
| `image` | varchar(80) null | chave relativa, link legado ou vazio |

## 3. Enums (DTO, valores fixos)

```csharp
public enum BgImageMode { Cover = 1, Tile = 2, Fixed = 3 }
public enum BgOverlay { None = 0, Light = 1, Medium = 2, Strong = 3 }
```

O frontend tem espelhos em `types/campaign.ts`.

## 4. Valor de imagem: regras

| Entrada no salvar | Resultado |
|---|---|
| `""` ou `null` | limpa o campo; apaga a chave anterior, se for da plataforma (R7) |
| igual ao valor salvo | mantém |
| chave `campaigns/{userIdAtual}/{32 hex}.{jpg\|png\|gif\|webp}` | aceita; apaga a chave anterior, se for da plataforma |
| qualquer outra chave ou link `http(s)` novo | **400**, `"Imagem inválida: envie um arquivo"` |

**Resolução para leitura** (`*Url`):

| Valor salvo | URL devolvida |
|---|---|
| chave | `{PublicBaseUrl ou base AWS}/{Prefix}{chave}` |
| `http(s)://…` | o próprio valor |
| vazio | `null` |

## 5. Objeto no armazenamento

- Caminho: `{S3__Prefix}campaigns/{userId}/{guid:N}.{ext}`, com `ext` vindo do tipo detectado.
- `Content-Type` correto e leitura pública pela política do bucket, como hoje.
- Ciclo de vida:

  ```text
  enviado (órfão) ─salvar campanha─▶ referenciado ─trocar/remover e salvar─▶ apagado
  ```

  O órfão nunca salvo permanece.
