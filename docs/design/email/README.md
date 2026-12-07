# Modelos de e-mail do Viralt (feature 010, D1)

> Feature `specs/010-transactional-emails` (T003, contrato `contracts/frontend-ui.md` §Design D1).
> Fonte: `spec.md` (US1–US7, FR-001 a FR-016), `data-model.md` §"Modelos de e-mail" e `research.md`
> R1, R2, R5, R6, R9, R11 e R12. **Estes arquivos são os modelos finais**: o `dotnet-developer`
> copia as pastas `pt/`, `en/` e `es/` como estão para `backend/Viralt.Infra/EmailTemplates/`
> (recurso embutido). Para mudar um texto, mude aqui e copie de novo. **Status: aguardando o gate
> T011.**

Direção: **"Viralt claro de caixa de entrada"**. A marca é escura no site, mas o e-mail é sempre
claro (`color-scheme: light only`): fundo lavanda `#F4F0FA`, cartão branco de 600 px com borda
`#DCD2EA` e raio 16 px, faixa de 6 px no gradiente da logo no topo, logo da variante clara
(`viralt-logo-light@2x.png`, exibida a 160×48), títulos em Fredoka (Trebuchet/Segoe/Arial como
reserva, porque a maioria dos clientes não carrega fonte web), texto em Figtree (Segoe UI/Roboto/
Helvetica/Arial). Magenta no botão e nos links, violeta na faixa das notas de validade, âmbar nos
blocos de destaque (prêmio, "Não foi você?", confirmação dentro das boas-vindas).

## 1. Arquivos

```
docs/design/email/
├── README.md                       ← este arquivo (não vai para o backend)
├── pt/  _layout.html  _layout.txt   + os 8 modelos (.html + .txt)
├── en/  _layout.html  _layout.txt   + os 4 modelos do participante
└── es/  _layout.html  _layout.txt   + os 4 modelos do participante
```

| Id | Destinatário | Idiomas | Campos | Botão (CTA) | Validade escrita |
|---|---|---|---|---|---|
| `account-welcome` | organizador | pt | `name`, `confirmLink` | Confirmar meu e-mail → `confirmLink` | 24 horas, uso único |
| `account-confirm-email` | organizador | pt | `name`, `confirmLink` | Confirmar meu e-mail → `confirmLink` | 24 horas, uso único, só o mais recente vale |
| `password-reset` | organizador | pt | `name`, `resetLink` | Criar nova senha → `resetLink` | 1 hora, uso único |
| `password-changed` | organizador | pt | `name`, `changedAt`, `forgotLink` | **nenhum** (só o link de texto "Abrir “Esqueci minha senha”") | — |
| `participant-confirm-email` | participante | pt, en, es | `name`, `campaignTitle`, `confirmLink` | Confirmar meu e-mail / Confirm my email / Confirmar mi correo | 24 horas, uso único |
| `participant-welcome` | participante | pt, en, es | `name`, `campaignTitle`, `subject`, `body`, `bodyText`, `referralLink`, bloco opcional `confirmLink` | só dentro do bloco `confirmLink` | 24 horas (no bloco) |
| `friend-invite` | amigo convidado | pt, en, es | `inviterName`, `campaignTitle`, `campaignLink` | Ver a campanha / See the campaign / Ver la campaña → `campaignLink` | — |
| `winner-notification` | ganhador | pt, en, es | `name`, `campaignTitle`, `prizeTitle` | nenhum | — |

Os modelos do organizador só existem em `pt` (o motor cai para `pt` quando o idioma não tem o
modelo, R2).

## 2. Anatomia de cada arquivo

**`{id}.html`** (só o miolo; o layout envolve):

```html
<title>Assunto do e-mail com {{campos}}</title>
<meta name="preheader" content="Texto do pré-cabeçalho (aparece ao lado do assunto na caixa de entrada)">
<meta name="reason" content="Você recebeu este e-mail porque…">
<h1 …>…</h1>
<p …>…</p>
… (tabelas com CSS inline; nada de <style> no miolo)
```

**`{id}.txt`**: a versão texto do mesmo miolo (sem assunto, sem rodapé). Links sempre sozinhos na
linha, por inteiro.

**`_layout.html`**: documento completo (`<!DOCTYPE html>`, `lang` do idioma, tabelas
`role="presentation"`, largura máxima 600 px com tabela fantasma de 600 px no Outlook, pré-cabeçalho
oculto, faixa em gradiente com cor sólida de reserva `#EC1680`, logo com `alt="Viralt"`, rodapé
com o motivo do envio e o link "Acessar o Viralt"). **`_layout.txt`**: miolo + `--` + motivo +
assinatura + endereço do site.

## 3. Contrato do motor (`EmailTemplateService`, R2 + o que estes modelos usam)

1. **Blocos primeiro**, sobre o texto do modelo (nunca sobre valores):
   - `{{#campo}}…{{/campo}}` aparece só se o campo veio **preenchido** (existe e não é vazio);
   - `{{^campo}}…{{/campo}}` (**bloco invertido**, novo em relação a R2) aparece só se o campo **não**
     veio ou veio vazio. Usado para "Olá, {{name}}!" × "Olá!", para o assunto padrão das boas-vindas
     e para o convite sem nome de quem convidou;
   - campo de bloco ausente **não** é erro; os campos usados **dentro** de um bloco removido também
     não são exigidos. Blocos não se aninham com o mesmo nome.
2. **Campos numa passada só** (o valor inserido nunca é reprocessado, então um nome com `{{` não vira
   campo):
   - `{{campo}}` no `.html` → `WebUtility.HtmlEncode(valor)` (vale também dentro de atributos e do
     `<title>`); no `.txt` → valor puro;
   - `{{{campo}}}` → valor cru. Só para `content` (layout) e `body` (boas-vindas);
   - campo usado e ausente → `EmailTemplateException`.
3. **Extração** no HTML renderizado do miolo: o texto de `<title>`, `<meta name="preheader">` e
   `<meta name="reason">` são retirados do miolo e passam por `WebUtility.HtmlDecode` →
   `subject`, `preheader` e `reason` (texto puro). `RenderedEmail.Subject` = `subject`.
4. **Layout**: renderiza `_layout.html` do mesmo idioma do modelo usado, com os campos reservados
   `content` (miolo HTML sem title/metas), `subject`, `preheader`, `reason` e `siteUrl`; e
   `_layout.txt` com `content` = texto do `.txt` renderizado (três ou mais quebras de linha seguidas
   viram duas), `reason` e `siteUrl`. Os campos reservados vêm do motor, não do chamador.
5. `siteUrl` = `Frontend__BaseUrl` sem a barra final (a logo é
   `{{siteUrl}}/assets/brand/viralt-logo-light@2x.png`, que já existe em `frontend/public/`).
6. Nenhum `{{` pode sobrar no assunto, no HTML ou no texto (o teste de R12 confere).

Uma implementação de referência (JS, ~40 linhas) foi usada para gerar as pré-visualizações e rodar o
axe; o `EmailTemplateService` deve dar o mesmo resultado para os dados do §5.

## 4. Regras de conteúdo (o que o chamador precisa mandar)

| Modelo | Regra |
|---|---|
| todos | `name`/`inviterName` podem vir vazios (participante sem nome): o modelo troca a saudação. Limite sugerido: cortar em 80 caracteres |
| `account-*`, `participant-confirm-email` | Link de 24 h, uso único; pedir outro invalida o anterior (o texto diz "só o mais recente funciona") |
| `password-reset` | Link de 1 h, uso único (regras atuais, FR-006). Rota atual: `/account/reset-password?token=…` |
| `password-changed` | **Sem link de acesso direto.** `forgotLink` = `{siteUrl}/account/recovery-password` (página "Esqueci minha senha"), nunca um link de redefinição pronto. `changedAt` já formatado em pt: `dd/MM/yyyy 'às' HH:mm` no fuso `America/Sao_Paulo` + ` (horário de Brasília)` |
| `participant-welcome` | `subject` = assunto do organizador; **sempre enviar a chave** (vazio → o modelo usa o assunto padrão do idioma). `body` = texto do organizador **já escapado** (`HtmlEncode`) com cada quebra de linha trocada por `<br>`, usado como `{{{body}}}`. `bodyText` = o mesmo texto **puro** (só `\r\n` → `\n`), usado no `.txt`. `confirmLink` só quando a campanha exige verificação (R11): o bloco de confirmação aparece acima da mensagem do organizador; sem ele o e-mail não tem botão |
| `friend-invite` | Nenhum texto livre do participante (só `inviterName`, escapado). O motivo no rodapé diz quem convidou e que o convite é enviado uma vez por campanha. `campaignLink` = link de indicação de quem convidou (`/c/{slug}?ref={referral_token}`) |
| `winner-notification` | Sem link. Texto de segurança: ninguém pede pagamento, senha ou código para liberar prêmio |
| idioma | participante: `clients.language` → `campaigns.language` → `pt` (R7). en/es usam os mesmos campos |

## 5. Dados de exemplo (pré-visualização, R12, e teste "não sobra `{{`")

`siteUrl` = `https://viralt.emagine.com.br`. O título com `&` testa o escape: no assunto sai
`Kit Verão & Praia`; no HTML, `Kit Verão &amp; Praia`.

| Modelo | Dados (pt) |
|---|---|
| `account-welcome`, `account-confirm-email` | `name` "Marina Costa"; `confirmLink` `https://viralt.emagine.com.br/account/confirm-email?code=Hk3pV9sQ1xL7bT2mW5zR8cN4dF6gJ0aYuE1iO3qP9tS` |
| `password-reset` | `name` "Marina Costa"; `resetLink` `https://viralt.emagine.com.br/account/reset-password?token=Zr8tB2nM6vC1xL4kJ7hG0fD3sA9pQ5wE2rT8yU1iO6` |
| `password-changed` | `name` "Marina Costa"; `changedAt` "07/12/2026 às 14:32 (horário de Brasília)"; `forgotLink` `https://viralt.emagine.com.br/account/recovery-password` |
| `participant-confirm-email` | `name` "Ana Souza"; `campaignTitle` "Kit Verão & Praia"; `confirmLink` `https://viralt.emagine.com.br/c/kit-verao/confirm-email?code=q9X2mB7rTz4Kc1VwH8nL0pYd3sEa6fGj5uRi2oQ7xZk` |
| `participant-welcome` | `name` "Ana Souza"; `campaignTitle` "Kit Verão & Praia"; `subject` "" (vazio → padrão); `bodyText` "Oi! Que bom ter você com a gente.⏎O sorteio será no dia 20/12, ao vivo no nosso Instagram.⏎Boa sorte & até lá!"; `body` = o mesmo escapado com `<br>`; `referralLink` `https://viralt.emagine.com.br/c/kit-verao?ref=K7P2QX`; `confirmLink` (o mesmo do modelo anterior; testar também sem) |
| `friend-invite` | `inviterName` "Ana Souza" (testar também vazio); `campaignTitle` "Kit Verão & Praia"; `campaignLink` `https://viralt.emagine.com.br/c/kit-verao?ref=K7P2QX` |
| `winner-notification` | `name` "Ana Souza"; `campaignTitle` "Kit Verão & Praia"; `prizeTitle` "Kit Verão completo (cadeira, guarda-sol e bolsa térmica)" |

en/es: os mesmos valores, com `bodyText` en "Hi! Great to have you with us.⏎The draw is on Dec 20,
live on our Instagram.⏎Good luck & see you there!" e es "¡Hola! Qué bueno tenerte con
nosotros.⏎El sorteo será el 20/12, en vivo en nuestro Instagram.⏎¡Buena suerte & hasta pronto!".

Assuntos esperados com esses dados (pt): "Boas-vindas ao Viralt! Confirme seu e-mail" · "Confirme
seu e-mail no Viralt" · "Redefina sua senha do Viralt" · "Sua senha do Viralt foi alterada" ·
"Confirme seu e-mail na campanha Kit Verão & Praia" · "Inscrição feita na campanha Kit Verão &
Praia" · "Ana Souza convidou você para Kit Verão & Praia" · "Você ganhou na campanha Kit Verão &
Praia!". en: "Confirm your email for…", "You are in: …", "Ana Souza invited you to…", "You won
in…!"; es: "Confirma tu correo en la campaña…", "Inscripción hecha en la campaña…", "Ana Souza te
invitó a…", "¡Ganaste en la campaña…!".

## 6. Compatibilidade e acessibilidade (checados no gate T011)

- **Clientes**: só tabelas e CSS inline (o `<style>` do layout é só melhoria: foco, padding menor
  abaixo de 620 px). Botão "bulletproof": `<a>` com padding sobre `<td bgcolor>` e, no Outlook para
  Windows, `v:roundrect` (VML) com o mesmo link. Gradiente com cor sólida de reserva. Sem imagem de
  fundo, sem SVG, sem JavaScript, sem formulário.
- **Legível sem imagens**: a única imagem é a logo; bloqueada, aparece o `alt` "Viralt" em magenta
  Fredoka. Nenhum texto depende de imagem.
- **Link em texto**: todo botão tem o endereço completo logo abaixo ("Se o botão não funcionar,
  copie e cole este endereço no navegador:"), com `word-break: break-all`.
- **Contraste AA** (fundo → texto): branco → `#1A1030` 18,1:1 e `#554A6B` 8,2:1; branco →
  link `#B30D5E` 6,7:1; botão `#C70F5E` → branco 5,7:1; `#FFF1C7` (âmbar claro) → `#1A1030` e
  `#554A6B` ≥ 7,2:1 (link 6,0:1); `#F6F2FB` → `#1A1030` 16,4:1 (link 6,1:1); rodapé `#F4F0FA` → `#554A6B` 7,3:1 (link 6,0:1). Âmbar `#FDB022` e
  violeta `#7B2CF0` só em bordas decorativas.
- **Semântica**: `lang` no `<html>` e no `role="article"` (com `aria-label` = assunto), um `h1` por
  e-mail, `h2` nas seções, tabelas de layout com `role="presentation"`, `color-scheme: light only`
  (evita inversão parcial do modo escuro do Gmail/Outlook).
- **axe-core** (`wcag2a`, `wcag2aa`, `wcag21a`, `wcag21aa`) nos 8 e-mails pt renderizados com os
  dados do §5, a 375 e 1280 px: **0 violações, 0 rolagem horizontal**.
