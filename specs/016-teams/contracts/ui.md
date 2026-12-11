# Contrato de UI

Design detalhado: `docs/design/teams.md` (ux-designer). Componentes de `Components/ui/`, tokens,
i18n pt/en/es, WCAG AA.

## Navegação

- `PANEL_NAV` (grupo conta): "Time" → `/team`.
- Seletor/selos: listas de marcas e campanhas mostram selo "Time de {dono}" nos itens de outros
  donos; lista de campanhas ganha filtro "Time" (Meu time + times de que participa) quando houver
  algum.

## `/team` (dono)

- Cabeçalho com contagem `{n}/{max}` membros; ações "Convidar por e-mail" (modal com e-mail) e
  "Gerar link de convite" (modal: validade 1–30 dias, limite de usos opcional; resultado mostra a
  URL com "Copiar" e aviso "só será mostrada agora").
- Tabela Membros: nome, e-mail, entrada, permissões (botão "Permissões" abre grade de marcas com
  `Checkbox` "Pode editar"; salvar por membro), ação "Remover" (confirmação).
- Tabela Convites: tipo, e-mail ou prefixo do link, situação, expira em, usos, ação "Revogar".
- Seção "Times de que você participa": dono, desde, marcas com edição, "Sair do time".

## `/invite/:token` (pública)

- Mostra "{dono} convidou você para o time" e o estado (válido/expirado/revogado).
- Sem sessão: "Entrar" / "Criar conta" (e-mail preenchido no convite por e-mail) com retorno à
  página; com sessão e e-mail confirmado: "Aceitar convite"; com sessão sem confirmação: aviso e
  reenviar confirmação; erros (`INVITE_EMAIL_MISMATCH` etc.) com texto claro.

## `/account/confirm-email` (rota existente: com `?token=` confirma; sem token e sessão não confirmada, tela de bloqueio)

- Única página do painel para conta não confirmada (além de editar conta): explica, "Reenviar
  e-mail", "Corrigir e-mail" (→ editar conta), "Sair". `RequireAuth` redireciona para cá; após
  confirmar (outra aba), botão "Já confirmei" recarrega o perfil.

## Permissões na UI

- Marca/campanha com `access.canWrite = false`: botões de editar, publicar, excluir, duplicar,
  tarefas, prêmios, sortear e moderar ocultos; página de detalhe e prévia/desempenho visíveis;
  aviso discreto "Você tem acesso de leitura nesta marca".
- `canViewPersonalData = false`: lista de participantes sem colunas de e-mail/telefone, sem
  exportar, sem respostas/envios.
- Formulário de marca de outro dono: sem excluir; com `canWrite` edita.
- Construtor: seletor de marca lista marcas próprias + marcas com gravação, agrupadas por dono;
  upload de imagem envia `brandId`.
