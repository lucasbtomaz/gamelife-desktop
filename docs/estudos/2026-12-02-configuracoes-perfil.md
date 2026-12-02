# Estudo: melhorias na aba Configurações

Status: estudo, sem implementação. Nenhuma mudança de API, SQLite ou publicação foi feita.

## 1. Situação atual

O que existe hoje, conforme o código:

| Item | Onde | Observação |
| --- | --- | --- |
| Nome de usuário (até 100 caracteres) | `PerfilLocal.Nome` | Único campo de identidade. |
| Foto do perfil | `PerfilLocal.FotoDataUrl` | Data URL salva inteira no SQLite, até 2 MB, sem redimensionamento. |
| Exibir jogos recentes no início | `PerfilLocal.ExibirJogosRecentes` | Único toggle de preferência. |
| Data de entrada | `PerfilLocal.DataEntrada` | Fixa em 29/09/2020, sem edição na tela. |
| Minhas Assinaturas | `MinhasAssinaturas.jsx` | Renderizada no fim da tela de Configurações. |

Pontos técnicos relevantes:

- O perfil é único (`Id = 1`), o que é coerente com um app local de um usuário só.
- A tela inteira está numa única linha JSX em `src/GameLife.Web/src/App.jsx` (linha 324), junto com o estado do perfil no componente raiz. Isso dificulta crescer a tela e testar cada parte.
- O `PUT /api/perfil` substitui todos os campos. Se novos campos forem adicionados ao mesmo endpoint, um cliente que não os envie vai apagá-los (gravar `null`). Isso precisa ser tratado antes de crescer o perfil.
- A foto de 2 MB volta em todo `GET /api/perfil` e também dentro do `GET /api/dashboard`, ou seja, a cada abertura da tela Início.

## 2. Referência: o que apps do gênero oferecem

Comparando com Steam, Xbox, PlayStation App, Backloggd, Discord e HowLongToBeat, a área de configurações costuma ser dividida em seções com navegação lateral:

1. **Perfil público**: nome de exibição, @nickname, foto, capa/banner, bio, jogo favorito, plataforma principal, links para outras contas.
2. **Conta**: e-mail, senha (quando há login), data de nascimento (só quando há exigência de idade), exclusão da conta.
3. **Privacidade**: quem vê perfil, biblioteca, atividade.
4. **Preferências**: tema, idioma, moeda, formato de data, tela inicial.
5. **Notificações**.
6. **Dados**: exportar, backup, importar.
7. **Sobre**: versão, licenças.

Para o GameLife, faz sentido adotar essa estrutura já agora, mesmo com o app sendo local, porque ela é pré-requisito para a rede social (ver estudo `2026-12-02-rede-social.md`): o nickname, o e-mail e a foto definidos aqui viram a identidade pública.

## 3. Proposta de estrutura da tela

```
Configurações
├── Perfil            (nome, @nickname, foto, capa, bio, favoritos)
├── Conta             (e-mail, contas de plataformas)
├── Preferências      (tema, tela inicial, jogos recentes, moeda, data)
├── Assinaturas       (MinhasAssinaturas atual, sem alteração de comportamento)
├── Dados e backup    (local do banco, backup manual, exportação, integridade)
└── Sobre             (versão do app e do banco)
```

Layout: coluna lateral com as seções em telas largas; em telas estreitas, a lista vira abas horizontais roláveis. Cada seção tem seu próprio botão "Salvar" e aviso de alterações não salvas ao trocar de seção.

Um cartão de pré-visualização no topo da seção Perfil mostra como o perfil aparece (foto, nome, @nickname, bio, jogo favorito), reaproveitando o bloco de perfil que já existe na barra lateral.

## 4. Campos propostos

### 4.1 Perfil

| Campo | Tipo | Regras | Prioridade |
| --- | --- | --- | --- |
| Nome de exibição | texto | obrigatório, 1 a 50 caracteres, sem espaços nas pontas. O limite atual é 100; reduzir só na validação de tela, sem truncar dados existentes. | Já existe |
| @nickname | texto | 3 a 20 caracteres, `^[a-z0-9_.]+$`, sempre minúsculo, sem começar/terminar com ponto. Lista de nomes reservados (`admin`, `gamelife`, `suporte`, etc.). Unicidade só é garantida quando houver servidor; localmente é apenas validado. | Alta |
| Foto | imagem | Redimensionar no cliente para 512×512 (recorte quadrado) em WebP/JPEG antes de enviar. Resultado típico: 30 a 80 KB em vez de até 2 MB. | Já existe, melhorar |
| Capa/banner | imagem | 1500×500, mesmo tratamento de compressão. | Média |
| Bio | texto | até 160 caracteres, com contador. | Alta |
| Pronomes | texto curto | opcional, até 30 caracteres. | Baixa |
| Jogo favorito | referência | escolhido da biblioteca (`JogoId`), nulo se o jogo for removido. | Média |
| Plataforma principal | lista | PC, PlayStation, Xbox, Nintendo, Mobile, outra. | Média |
| Jogando desde | data | Hoje `DataEntrada` é fixa e invisível. Permitir edição. | Baixa |
| País/região | lista | opcional; útil para moeda e, no futuro, para a rede social. | Baixa |

### 4.2 Conta

| Campo | Regras | Observação |
| --- | --- | --- |
| E-mail | opcional enquanto o app for só local; até 254 caracteres; validação de formato simples (`algo@dominio.tld`). | Localmente não há como verificar posse do e-mail. Mostrar como "não verificado" até existir servidor. |
| Contas de plataformas | lista de pares (plataforma, identificador, visível sim/não): Steam ID ou URL, PSN ID, Gamertag Xbox, Código de amigo Nintendo (`SW-XXXX-XXXX-XXXX`), Discord, Twitch, Epic. | Tabela própria para não inchar o perfil. Cada item com validação de formato específica. |
| Senha | não se aplica agora. | Só faz sentido com login remoto. |
| Data de nascimento | não coletar agora. | Pela LGPD, coletar só quando houver finalidade (ex.: idade mínima na rede social). |

### 4.3 Preferências

| Preferência | Valores | Observação |
| --- | --- | --- |
| Tema | Sistema, Claro, Escuro | Exige tokens de cor no CSS; avaliar o esforço no `index.css` atual. |
| Tela inicial | Início, Biblioteca, Lista de Desejos, Jogos concluídos | Hoje é sempre `inicio`. |
| Exibir jogos recentes | sim/não | Já existe, só muda de seção. |
| Moeda | BRL (padrão), USD, EUR | Afeta só a formatação; não converte valores já salvos. |
| Formato de data | dd/mm/aaaa (padrão), aaaa-mm-dd | Baixa prioridade. |
| Confirmar antes de excluir | sim/não | Útil, simples. |

### 4.4 Dados e backup

Esta seção conversa diretamente com as regras do `AGENTS.md` e precisa ser feita com cuidado:

- Exibir o local do banco (`data/gamelife.db`), só leitura, com botão "Abrir pasta".
- Exibir quantidade de registros por tabela e resultado de `PRAGMA integrity_check`.
- **Backup manual**: usar a API de backup online do SQLite (`SqliteConnection.BackupDatabase`) para gerar `data/backups/gamelife-AAAAMMDD-HHMMSS.db`. Nunca mover nem substituir o banco original. A pasta `data/` já está no `.gitignore`.
- Mostrar a data do último backup.
- **Exportar** biblioteca, lista de desejos e acompanhamentos em JSON (CSV opcional). A exportação só lê.
- **Restaurar** fica fora desta fase: envolve substituir o banco com o app aberto, o que conflita com a regra de nunca substituir o banco. Manter a orientação manual que já está no README.

### 4.5 Sobre

Versão do app (assembly), última migração aplicada do EF Core, link para o repositório e licença.

## 5. Modelo de dados

Todas as mudanças são aditivas, com colunas anuláveis ou com valor padrão, para que nenhum dado existente seja alterado.

```
PerfilLocal (existente, novas colunas)
  Nickname            TEXT NULL  (máx. 20)
  Email               TEXT NULL  (máx. 254)
  Bio                 TEXT NULL  (máx. 160)
  Pronomes            TEXT NULL  (máx. 30)
  FotoMiniaturaDataUrl TEXT NULL (96x96, usada na barra lateral e no dashboard)
  CapaDataUrl         TEXT NULL
  JogoFavoritoId      INTEGER NULL  FK Jogo ON DELETE SET NULL
  PlataformaPrincipal TEXT NULL
  Pais                TEXT NULL
  AtualizadoEm        TEXT NOT NULL

PerfilContaExterna (nova)
  Id, Plataforma, Identificador, Visivel, Ordem

PreferenciasLocais (nova, linha única Id = 1, colunas tipadas)
  Tema, TelaInicial, Moeda, FormatoData, ConfirmarExclusao
```

Por que colunas tipadas e não chave/valor: o projeto já usa EF Core com migrações e contratos tipados; chave/valor perderia validação e deixaria os testes mais frágeis.

`ExibirJogosRecentes` pode continuar em `PerfilLocal` para não mexer em dados existentes. Mover para `PreferenciasLocais` exigiria migração de dados sem ganho real.

Procedimento obrigatório antes da migração (regra do `AGENTS.md`): backup recuperável do banco, contagem por tabela antes e depois, `integrity_check`, e o ciclo real abrir, conferir, fechar e abrir novamente.

## 6. API

Separar por responsabilidade em vez de crescer o `PUT /api/perfil`:

| Método e rota | Uso |
| --- | --- |
| `GET /api/perfil` | Perfil completo, **sem** a foto grande (retorna `fotoUrl` apontando para a rota abaixo). |
| `PATCH /api/perfil` | Atualização parcial: só os campos enviados mudam. Resolve o risco de apagar campos novos. |
| `PUT /api/perfil` | Mantido com o comportamento atual por compatibilidade; deixa de ser usado pelo frontend. |
| `GET/PUT /api/perfil/foto` e `/api/perfil/capa` | Imagem servida com `Content-Type` e cache, em vez de data URL dentro do JSON. |
| `GET/PUT /api/perfil/contas` | Lista de contas externas. |
| `GET/PUT /api/preferencias` | Preferências locais. |
| `GET /api/dados/resumo` | Contagens por tabela, integridade, data do último backup. |
| `POST /api/dados/backup` | Gera o backup. |
| `GET /api/dados/exportacao` | Arquivo JSON. |

O `DashboardResponse` passa a incluir só a miniatura, reduzindo o peso da tela Início.

## 7. Frontend

- Extrair a tela para `src/screens/SettingsScreen.jsx`, com um componente por seção em `src/components/settings/`.
- O estado do perfil continua disponível para a barra lateral (o App atualiza o resumo após salvar).
- Redimensionamento de imagem via `canvas` em um utilitário `utils/imagem.js`, sem dependências novas.
- `MinhasAssinaturas` é movida para a seção Assinaturas sem alteração interna.

## 8. Testes (regras de regressão)

Comportamentos já entregues que precisam de teste para não serem perdidos:

- Salvar nome e foto continua funcionando e atualiza a barra lateral.
- O toggle de jogos recentes continua afetando a tela Início.
- Minhas Assinaturas continua acessível dentro de Configurações.
- `PUT /api/perfil` antigo continua aceitando o formato atual.

Novos testes:

- Validação de nickname (formato, reservados, maiúsculas convertidas).
- Validação de e-mail e limite de bio.
- `PATCH` não altera campos omitidos.
- Excluir o jogo favorito zera `JogoFavoritoId` sem erro.
- Backup gera arquivo válido em pasta temporária de teste (nunca na pasta real) e não altera o banco de origem.
- Migração preserva contagens por tabela.

## 9. Fases sugeridas

| Fase | Entrega | Esforço estimado |
| --- | --- | --- |
| 1 | Extrair `SettingsScreen`, navegação por seções, mover assinaturas. Sem mudança de dados. | Pequeno |
| 2 | Perfil: nickname, bio, e-mail, redimensionamento da foto, miniatura, `PATCH`. Migração aditiva. | Médio |
| 3 | Contas de plataformas e jogo favorito. | Pequeno |
| 4 | Preferências (tela inicial, moeda, confirmação; tema por último). | Médio |
| 5 | Dados e backup, exportação, Sobre. | Médio |

A fase 2 é a que desbloqueia a rede social.

## 10. Decisões em aberto

1. O nickname deve ser obrigatório já agora ou só quando o usuário ativar a rede social? Recomendação: opcional agora, obrigatório na ativação.
2. Fazer o tema escuro/claro nesta rodada ou depois? Depende do quanto o CSS atual usa cores fixas.
3. Manter `DataEntrada` editável ou derivar da data do primeiro jogo cadastrado?
