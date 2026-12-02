# Estudo: aba de rede social (feed / linha do tempo)

Status: estudo, sem implementação. Depende das melhorias de perfil descritas em `2026-12-02-configuracoes-perfil.md`.

## 1. Objetivo

Uma aba "Comunidade" onde usuários do GameLife publicam mensagens curtas e imagens de jogos, seguem outros jogadores e acompanham uma linha do tempo. O diferencial em relação a uma rede genérica é a ligação com a biblioteca: um post pode citar um jogo, um zeramento, uma conquista ou um item da lista de desejos.

## 2. A restrição principal: o GameLife hoje é 100% local

Isso define toda a arquitetura:

- A API roda dentro do executável, em `127.0.0.1` com porta aleatória (`MainWindow.xaml.cs`).
- Os dados ficam só em `data/gamelife.db`, sem conta, login ou servidor.
- Usuários em computadores diferentes não têm como se ver.

Uma rede social exige obrigatoriamente **um servidor central** (ou uma rede federada), com identidade, autenticação, armazenamento de imagens e moderação. Isso é um segundo produto, com custo mensal e responsabilidade legal, e não uma tela a mais.

Princípios para não quebrar o que existe:

1. O desktop continua abrindo e funcionando 100% offline. A aba Comunidade mostra "Conecte-se para participar" quando não há conta ou internet.
2. O SQLite local continua sendo a fonte da biblioteca. Nada é sincronizado automaticamente; só vai para o servidor o que o usuário publicar de forma explícita.
3. Nenhuma credencial, chave ou URL de servidor de produção vai para o Git (regra do `AGENTS.md`). Configuração em `appsettings.Local.json` ou variável de ambiente.

## 3. Opções de arquitetura do servidor

| Opção | Como seria | Prós | Contras |
| --- | --- | --- | --- |
| **A. Backend próprio .NET** | ASP.NET Core + PostgreSQL + armazenamento de objetos (S3, R2 ou Azure Blob) + SignalR para tempo real, hospedado em um VPS ou PaaS. | Mesma linguagem do projeto; controle total; reaproveita contratos e o planejamento original (`/api/v1/auth/login`). | Você opera tudo: autenticação, e-mail de verificação, backups, segurança, escala. Mais tempo até o primeiro post. |
| **B. BaaS (Supabase)** | Postgres gerenciado + Auth + Storage + Realtime + regras de acesso por linha (RLS). O frontend React fala direto com o Supabase. | Muito mais rápido para um MVP; auth com e-mail/OTP pronto; plano gratuito para validar. | Regras de segurança ficam em SQL/RLS e precisam de muito cuidado; dependência de fornecedor. |
| **C. Federação (ActivityPub ou AT Protocol)** | Cada usuário em uma rede aberta (Mastodon, Bluesky). | Sem servidor central próprio. | Complexo; experiência confusa para quem só quer usar o app; pouco controle sobre o formato de posts de jogos. |

**Recomendação:** opção B para o MVP, com todo acesso passando por uma camada `src/GameLife.Web/src/api/social/` (interface única: `listarFeed`, `publicar`, `curtir`, etc.). Se a comunidade crescer ou o custo/controle pesar, a implementação troca para a opção A sem reescrever as telas. Valores de planos do Supabase (gratuito com limites de banco e storage; pago a partir de cerca de US$ 25/mês) devem ser conferidos na hora da decisão.

Se a prioridade for manter tudo em C#, a opção A é viável, mas o esforço inicial é bem maior (estimativa na seção 11).

## 4. Funcionalidades

### 4.1 MVP

| Recurso | Detalhes |
| --- | --- |
| Conta | Cadastro por e-mail com código de verificação (OTP). Nickname único, nome, foto e bio vêm das Configurações. Idade mínima declarada (sugestão: 13 anos, conferir termos e LGPD). |
| Post de texto | Até 500 caracteres. Quebra de linha, links clicáveis, sem formatação rica. |
| Imagens | Até 4 por post. Compressão no cliente para no máximo 1920 px no maior lado, WebP/JPEG, até cerca de 1 MB cada. Remover metadados EXIF (inclusive GPS). Texto alternativo opcional. |
| Jogo marcado | Post pode citar um jogo da biblioteca local. Vai para o servidor só título, plataforma e capa pública, nunca dados de compra ou preço. |
| Spoiler | Marcação "contém spoiler": texto e imagens ficam borrados até o clique. Recurso essencial para conteúdo de jogos. |
| Feed | Duas abas: **Seguindo** (cronológico, só de quem você segue) e **Explorar** (cronológico, todos os posts públicos). Sem algoritmo de recomendação no MVP. |
| Interações | Curtir, comentar (um nível, sem respostas aninhadas), seguir/deixar de seguir. |
| Perfil público | Foto, capa, nome, @nickname, bio, contadores (posts, seguidores, seguindo), lista de posts. Estatísticas da biblioteca só se o usuário permitir. |
| Segurança básica | Excluir o próprio post e comentário, bloquear usuário, denunciar post. |

### 4.2 Diferencial: posts gerados a partir da biblioteca

Eventos locais que viram sugestões de post, sempre com confirmação e edição antes de publicar (nunca automático por padrão):

- "Zerei *Jogo X* em 42 h" (a partir de Jogos concluídos).
- "Adicionei *Jogo Y* à lista de desejos" ou "*Jogo Y* atingiu o menor preço".
- "Desbloqueei a conquista *Z*".
- Retrospectiva do ano como card de imagem compartilhável.

Esses posts têm um layout de card próprio (capa do jogo, plataforma, tempo), o que dá identidade visual ao feed.

### 4.3 Fases seguintes

- Fase 2: notificações (curtidas, comentários, novos seguidores), menções `@nickname`, hashtags, busca de usuários e jogos, feed por jogo ("tudo sobre *Elden Ring*"), importar capturas das pastas de screenshots da Steam/Xbox.
- Fase 3: repostar, enquetes, listas e coleções públicas, perfil privado (seguidor precisa ser aprovado).
- Fora do horizonte próximo: mensagens diretas e grupos. Exigem muito mais moderação e privacidade, e são onde abuso costuma se concentrar.

## 5. Modelo de dados do servidor

```
perfis          id (uuid, = id do auth), nickname (único, citext), nome, bio,
                foto_url, capa_url, privado, criado_em
posts           id, autor_id, texto, spoiler, jogo_titulo, jogo_plataforma,
                jogo_capa_url, tipo (livre | zeramento | conquista | desejo),
                criado_em, editado_em, excluido_em
post_imagens    id, post_id, url, largura, altura, texto_alternativo, ordem
seguidores      seguidor_id, seguido_id, criado_em   (PK composta)
curtidas        usuario_id, post_id, criado_em       (PK composta)
comentarios     id, post_id, autor_id, texto, criado_em, excluido_em
bloqueios       bloqueador_id, bloqueado_id
denuncias       id, denunciante_id, post_id | comentario_id | perfil_id,
                motivo, status, criado_em
notificacoes    id, destinatario_id, tipo, ator_id, post_id, lida, criado_em
```

Índices essenciais: `posts(autor_id, criado_em desc)`, `posts(criado_em desc)`, `seguidores(seguidor_id)`, `comentarios(post_id, criado_em)`.

Contadores (curtidas, comentários, seguidores) podem ser calculados por consulta no MVP e virar colunas desnormalizadas quando o volume justificar.

## 6. Montagem do feed

- **Seguindo**: `posts` onde `autor_id` está em quem eu sigo (mais eu), excluindo bloqueados e excluídos, ordenado por `criado_em desc, id desc`.
- Paginação por cursor (`criado_em`, `id` do último item), nunca por `OFFSET`. Rolagem infinita com 20 posts por página.
- Essa abordagem (montar na leitura) atende bem até dezenas de milhares de usuários ativos. Distribuir posts para feeds pré-montados só vale a pena muito depois.
- Novos posts: consulta a cada 30 a 60 segundos ou canal de tempo real, mostrando um aviso "3 novos posts" no topo em vez de empurrar o conteúdo enquanto o usuário lê.

## 7. Interface proposta

```
┌──────────┬───────────────────────────────────┬──────────────────┐
│ Menu     │ [Seguindo] [Explorar]             │ Jogando agora    │
│ lateral  │ ┌───────────────────────────────┐ │ (amigos)         │
│ atual    │ │ Foto  O que você está jogando?│ │                  │
│ + item   │ │ [Imagem] [Jogo] [Spoiler] Post│ │ Sugestões para   │
│ "Comuni- │ └───────────────────────────────┘ │ seguir           │
│  dade"   │ ┌───────────────────────────────┐ │                  │
│          │ │ Foto Nome @nick · 2 h         │ │ Jogos em alta    │
│          │ │ Texto do post...              │ │ na comunidade    │
│          │ │ [imagens em grade]            │ │                  │
│          │ │ 🎮 Jogo X · PS5               │ │                  │
│          │ │ ♥ 12   💬 3   ⋯               │ │                  │
│          │ └───────────────────────────────┘ │                  │
└──────────┴───────────────────────────────────┴──────────────────┘
```

Em janelas estreitas, a coluna da direita some. Clique na imagem abre visualizador em tela cheia. Clique no post abre a página do post com comentários.

## 8. Particularidades do desktop (WebView2)

- **Login**: a interface roda em `http://127.0.0.1:<porta aleatória>`, o que complica fluxos OAuth com redirecionamento ("Entrar com Google/Steam"). Para o MVP, usar e-mail com código de 6 dígitos digitado no app, que não depende de redirecionamento. Login social fica para depois, abrindo o navegador do sistema com retorno por porta local (padrão OAuth para apps nativos, com PKCE).
- **Token de sessão**: não guardar só em `localStorage` do WebView. Preferir o host WPF guardando o refresh token protegido com DPAPI (Windows Credential Manager ou arquivo cifrado em `data/`, fora do Git) e entregando ao frontend por uma rota da API local.
- **Política de conteúdo (CSP)**: liberar apenas o domínio do servidor social e do storage de imagens.
- **Upload**: a compressão e a remoção de EXIF acontecem no cliente antes do envio; o servidor valida tipo e tamanho de novo.

## 9. Segurança, privacidade e moderação

Itens obrigatórios antes de abrir para outras pessoas:

- **Termos de uso e política de privacidade** em português, aceitos no cadastro.
- **LGPD**: finalidade clara dos dados, exportação dos próprios dados e exclusão definitiva da conta (posts, imagens e perfil).
- **Moderação**: fila de denúncias com painel de administração, remoção de conteúdo, suspensão de conta. Filtro básico de palavras. O Marco Civil (art. 19) e decisões recentes do STF ampliaram a responsabilidade de plataformas sobre conteúdo de terceiros; vale uma consulta jurídica antes do lançamento público.
- **Limites de uso**: máximo de posts, comentários e uploads por minuto e por dia, contra spam.
- **Imagens**: validar tipo real do arquivo no servidor, limite de tamanho, URLs não adivinháveis. Avaliar serviço de detecção de conteúdo impróprio quando houver volume.
- **Regras de acesso** (RLS no Supabase ou autorização no backend): só o autor edita/exclui; bloqueados não veem nem interagem; perfis privados só para seguidores aprovados.

## 10. Testes

Seguindo as regras do repositório:

- A camada `api/social` é testada com um cliente falso; nenhum teste automatizado acessa o servidor real.
- Teste de regressão: o app abre e todas as abas atuais funcionam sem conta e sem rede.
- Testes de interface: composer (limite de caracteres, até 4 imagens, spoiler), feed paginado, estado vazio, estado offline, curtir/descurtir otimista com reversão em caso de erro.
- Testes das regras de acesso no servidor (usuário A não apaga post de B, bloqueado não vê posts).
- Compressão de imagem remove EXIF e respeita tamanho máximo.

## 11. Esforço estimado (uma pessoa)

| Etapa | Opção B (Supabase) | Opção A (.NET próprio) |
| --- | --- | --- |
| Pré-requisito: perfil com nickname/e-mail (estudo de Configurações, fase 2) | 1 semana | 1 semana |
| Conta, login por código, perfil público | 1 semana | 2 a 3 semanas |
| Posts de texto e imagem, feed, curtir, comentar, seguir | 2 a 3 semanas | 3 a 4 semanas |
| Spoiler, posts a partir da biblioteca | 1 semana | 1 semana |
| Bloqueio, denúncia, painel de moderação, termos | 1 a 2 semanas | 2 semanas |
| Infraestrutura, deploy, backups, monitoramento | poucos dias | 1 a 2 semanas |
| **Total MVP** | **6 a 9 semanas** | **10 a 14 semanas** |

## 12. Riscos

| Risco | Mitigação |
| --- | --- |
| Rede vazia no início (poucos usuários, feed sem conteúdo). | Explorar mostra todos os posts; posts sugeridos a partir da biblioteca facilitam publicar; convite por link. |
| Abuso e conteúdo ilegal. | Moderação e denúncia já no MVP; não lançar sem isso. |
| Custo de storage de imagens. | Compressão no cliente, limite de 4 imagens, limpeza de imagens de posts excluídos. |
| Quebrar o uso local. | Aba isolada, camada de API separada, teste de abertura offline. |
| Vazamento de credenciais no repositório público. | Configuração fora do Git, revisão no `repository-safety.Tests.ps1`. |

## 13. Decisões em aberto

1. Opção A (.NET próprio) ou B (Supabase) para o servidor?
2. A rede é para um grupo fechado (amigos, por convite) ou aberta ao público? Grupo fechado reduz muito o peso de moderação e legal e é um bom primeiro passo.
3. Nome da aba: "Comunidade", "Feed" ou "Social"?
4. Estatísticas da biblioteca (total de jogos, zerados no ano) aparecem no perfil público por padrão ou só com opt-in? Recomendação: opt-in.
