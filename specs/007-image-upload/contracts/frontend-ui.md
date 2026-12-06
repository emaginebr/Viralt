# Contrato: frontend (`react-developer`)

## `Services/imageService.ts`

```ts
uploadCampaignImage(file: File, opts?: { onProgress?: (pct: number) => void; signal?: AbortSignal })
  : Promise<{ key: string; url: string }>
```

- Usa `XMLHttpRequest`, para ter `upload.onprogress`, com o header `Authorization` de
  `getHeaders(true)`.
- Um 401 segue o fluxo de sessão expirada de `apiHelpers`.
- A mensagem da API (`mensagem`) vira o erro exibido.
- Antes de enviar, valida tamanho (até 5 MB) e tipo (`image/jpeg|png|gif|webp`) no cliente, para
  recusar na hora. O servidor continua sendo a fonte da verdade.

## `Components/ui/ImageUpload`

Segue a especificação do `ux-designer` (`docs/design/components.md`, seção nova).

```ts
interface ImageUploadProps {
  id: string;
  label: string;
  hint?: string;                          // formatos e limite (i18n)
  value: { key: string; url: string | null } | null;
  onChange(value: { key: string; url: string } | null): void;
  onUploadingChange?(uploading: boolean): void;
  aspect?: 'logo' | 'cover' | 'background' | 'square';
}
```

- **Estados**:
  - vazio: dropzone com botão;
  - enviando: progresso com `role="progressbar"` e opção de cancelar;
  - com imagem: miniatura, nome, "Trocar" e "Remover";
  - erro: `Alert` e o valor anterior mantido.
- Usa só tokens do tema e é operável por teclado.
- Anuncia início, sucesso e erro em `aria-live="polite"`.
- Não há campo de texto para URL.

## Construtor

- **`AppearanceStep`**:
  - `ImageUpload` para o logo (substitui o input `type="url"`);
  - campo novo para a capa;
  - campo novo para o fundo;
  - com fundo definido, `RadioGroup`/`Select` para o **modo** ("Cobrir", "Repetir em mosaico",
    "Fixa ao rolar") e para a **camada** ("Nenhuma", "Leve", "Média", "Forte").
- **`PrizesStep`**: `ImageUpload` em cada prêmio (substitui o input `type="url"`).
- **`formState`**: os campos de imagem guardam `{ key, url }`. Ao carregar uma campanha, `key` vem
  do campo bruto e `url` do `*Url`. Ao salvar, envia só a `key`, ou `''`.
- **`index.tsx`**: conta os envios em andamento (via `onUploadingChange`) e desabilita
  "Salvar"/"Publicar"/"Próximo para revisão" enquanto houver algum. Mostra uma dica do motivo.
- **`ReviewStep`**: mostra miniaturas (logo, capa, fundo e prêmios) em vez do texto do link.
- **Preview** (`campaignPreviewModel`): usa as `url` do formulário.

## Página da campanha (`CampaignPageView`, `PublicCampaignPage`, `WidgetPage`)

- **Fundo**: camada de fundo atrás do conteúdo da campanha, conforme `bgImageMode` e `bgOverlay`
  (research R8 e especificação do designer):
  - a cor de fundo continua por baixo;
  - a camada usa a cor de fundo do tom ativo;
  - conteúdo sempre sobre superfícies sólidas;
  - sem rolagem horizontal.
- **Capa e logo**: usam `topImageUrl` e `logoImageUrl`. O `og:image` vem do `topImageUrl`.
- **Prêmios**: `PrizeCard` usa `imageUrl`.

## i18n (pt, en, es)

Chaves novas em `campaignBuilder.appearance.*` e `imageUpload.*`:
- rótulos;
- dicas de formato;
- estados;
- erros;
- modos;
- camadas;
- anúncios.

## Testes Vitest

- **`imageService`**: progresso, erro da API e 401.
- **`ImageUpload`**: estados, teclado, `aria-live` e remover.
- **`AppearanceStep` / `PrizesStep`**: não há `input[type=url]` de imagem; mudar modo e camada.
- **Construtor**: botão salvar desabilitado durante o envio.
- **`CampaignPageView`**: classes de fundo por modo e camada; legado `http` exibido.
