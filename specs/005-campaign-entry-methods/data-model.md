# Data Model: Métodos de pontuar

## 1. `campaign_entries` (`CampaignEntry`): alterações

| Coluna | Tipo | Mudança | Regra |
|---|---|---|---|
| `entry_type` | integer, default 1 | passa a ser `EntryActionType` (§3) | só tipos habilitados no insert/update |
| `title` | varchar(300), NOT NULL | sem mudança; é o **rótulo** exibido | 1–300 caracteres |
| `entries` | integer, default 0 | sem mudança; são os **pontos** | ≥ 1 |
| `daily` | boolean, default false | — | — |
| `mandatory` | boolean, default false | — | se `true`, `unlock_after_points` = 0 |
| `unlock_after_points` | integer NOT NULL **DEFAULT 0** | **nova** | ≥ 0; 0 = liberada desde o início |
| `sort_order` | integer, default 0 | — | definido pelo `reorder` |
| `target_url` | varchar(500) | — | VisitPage: obrigatória, absoluta, http/https |
| `icon` | varchar(80) | — | preenchido pelo tipo (`visit-page`) se vazio |

Navegação: `ClientEntry ClientEntry` passa a ser `ICollection<ClientEntry> ClientEntries`.

## 2. `client_entries` (`ClientEntry`): correção 1:N

| Coluna | Antes | Depois |
|---|---|---|
| `client_entry_id` | coluna comum | **PK** bigint identity (`client_entries_pkey`) |
| `entry_id` | PK, `ValueGeneratedNever` | FK `fk_campaign_entry_client_entry` (ClientSetNull), sem unicidade |
| `client_id` | FK | FK (sem mudança) |
| `completed_at` | timestamp without time zone, nullable | NOT NULL (UTC, gravado com `DbClock.UtcNow()`) |
| `entries_earned` | integer | pontos creditados naquele cumprimento (cópia de `entries` no momento) |

- Índice: `ix_client_entries_client_entry` em `(client_id, entry_id)`.
- Migration `ClientEntriesOneToMany`:
  1. remove a PK antiga;
  2. preenche `client_entry_id` nulo/duplicado com uma sequência;
  3. cria a identity e a nova PK;
  4. define `completed_at` nulo como `now()`;
  5. troca o `HasOne/WithOne` por `HasOne/WithMany`.
- `ClientEntryRepository` passa a buscar por `client_entry_id`.

## 3. `EntryActionType` (enum em `Viralt.DTO`, persistido como int)

Os valores são fixos e nunca reutilizados. Nesta entrega, só `VisitPage` está **habilitado**.

| Valor | Nome | Categoria (frontend) |
|---|---|---|
| 1 | VisitPage | Engajamento |
| 2 | InstagramFollow | Redes sociais |
| 3 | ReferAFriend | Engajamento |
| 4 | NewsletterSubscription | Engajamento |
| 5 | UploadFile | Engajamento |
| 6 | CreateYourOwn | Outros |
| 7 | BonusFormField | Engajamento |
| 8 | SecretCode | Engajamento |
| 9 | Facebook | Redes sociais |
| 10 | YouTube | Redes sociais |
| 11 | TikTok | Redes sociais |
| 12 | X | Redes sociais |
| 13 | Pinterest | Redes sociais |
| 14 | ShopifyPurchase | Compras |
| 15 | WooCommercePurchase | Compras |
| 16 | ManualPurchase | Compras |
| 17 | Threads | Redes sociais |
| 18 | Twitch | Redes sociais |
| 19 | LinkedIn | Redes sociais |
| 20 | Telegram | Redes sociais |
| 21 | BlogComment | Engajamento |
| 22 | CryptoWallet | Outros |
| 23 | Discord | Redes sociais |
| 24 | DownloadApp | Engajamento |
| 25 | LeaveReview | Engajamento |
| 26–45 | Bluesky, Kick, Reddit, Spotify, SoundCloud, Tumblr, Medium, Etsy, Eventbrite, Rss, Patreon, Steam, Snapchat, Ebay, Podcast, Bandcamp, Substack, Crowdfunding, ProductHunt, Vimeo | Redes sociais / Outros |
| 46 | Survey | Engajamento |
| 47 | LoyaltyBonus | Outros |
| 48 | Goodreads | Redes sociais |
| 49 | AddToCalendar | Engajamento |

- Os valores 2 e 3 coincidem com o seed antigo (Instagram, indicação). As tarefas do seed desses tipos continuam existindo, mas não podem ser criadas nem editadas até o tipo ser habilitado. O seed de dev passa a criar só `VisitPage`.
- O backend expõe `EntryActionTypes.Enabled` (conjunto) para validação.

## 4. Catálogo no frontend (`frontend/src/types/entryAction.ts` + `entryActionCatalog.ts`)

```ts
interface EntryActionDefinition {
  type: number;                 // EntryActionType
  key: string;                  // 'visitPage' → i18n entryActions.visitPage.*
  category: 'social' | 'engagement' | 'purchase' | 'other';
  icon: IconDefinition;
  available: boolean;           // só visitPage = true
  extraFields: ('targetUrl')[]; // campos próprios
}
```

## 5. Modelo do formulário (frontend, em memória)

```ts
interface EntryMethodFormItem {
  key: string;            // id local
  entryId?: number;       // quando já salvo
  entryType: number;
  title: string;
  entries: number;        // pontos
  daily: boolean;
  mandatory: boolean;
  unlockAfterPoints: number;
  targetUrl: string;
}
```

O `CampaignPreviewModel` (entrada do `CampaignPageView` em modo preview) é montado a partir do estado do construtor: campanha (título, descrição, imagem, datas, tema), `prizes[]` e `entryMethods[]` na ordem da lista.

## 6. Estados de uma tarefa para o participante (derivados)

Avaliados na ordem abaixo; o primeiro que se aplica vence:

| Estado | Condição |
|---|---|
| `closed` | campanha fora do período ou encerrada |
| `waitingMandatory` | a tarefa não é obrigatória e existe obrigatória não cumprida |
| `locked` | `totalPoints < unlockAfterPoints` (mostra "faltam N") |
| `doneToday` | diária com cumprimento no dia atual (fuso da campanha) |
| `done` | não diária com algum cumprimento |
| `available` | caso contrário |

O servidor aplica as mesmas regras (research R5). O frontend só as reflete.
