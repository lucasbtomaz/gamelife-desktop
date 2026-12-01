# Integração com a Steam: Plano de Implementação Guiada

> **Status (30/11/2026):** Tasks 2 a 10 implementadas pelo Claude, com testes (.NET e Vitest). Ficam com o Bento a Task 1 (chave e privacidade das contas) e a Task 11 (publicação e validação real). Diferenças em relação ao plano original estão registradas na spec. Os pontos de aprendizado de cada task continuam valendo como roteiro de leitura do código.

**Goal:** Importar biblioteca, tempo, conquistas e lista de desejos de duas contas Steam para a ficha única de cada jogo, sem duplicar.

**Architecture:** Um cliente HTTP tipado (`SteamWebApiClient`) só conversa com a Steam e devolve DTOs. Um resolvedor (`ResolvedorJogoSteam`) decide a qual `Jogo` cada AppId pertence. Um serviço (`SincronizacaoSteamService`) orquestra: lê as contas, chama o cliente, resolve jogos e grava posses, dados por conta, acompanhamentos, conquistas 100% e desejos. A chave fica atrás de `IArmazenamentoSegredos`, com DPAPI no Desktop.

**Tech Stack:** .NET 10, ASP.NET Core Controllers, EF Core + SQLite, `IHttpClientFactory`, xUnit, React/Vite.

**Spec:** `docs/superpowers/specs/2026-11-30-integracao-steam-design.md`

**Branch:** `feature-integracao-steam` a partir de `development`.

## Global Constraints

- Seguir `AGENTS.md` em tudo que tocar persistência, publicação e testes.
- Nenhum teste chama a Steam de verdade. Tudo passa por `HttpMessageHandler` falso.
- A chave da API nunca aparece em log, exceção, resposta da API ou arquivo versionado.
- A sincronização nunca apaga posse, desejo, acompanhamento ou conquista.

## Review Focus (o que vou olhar em cada revisão)

- Responsabilidade única: cliente não grava no banco, serviço não monta URL.
- Dependências entram por construtor/interface (dá para testar sem rede e sem DPAPI).
- `CancellationToken` passado até o fim.
- Nada de duplicação: mesmo jogo nas duas contas gera uma posse e um acompanhamento.
- Testes seguem AAA e cobrem os casos de borda da spec.

---

### Task 1: Preparação (sem código)

- [ ] Criar a branch `feature-integracao-steam` a partir de `development`.
- [ ] Gerar a chave em `https://steamcommunity.com/dev/apikey` (domínio: `localhost`). Guardar fora do repositório por enquanto.
- [ ] Nas duas contas: Perfil → Editar perfil → Privacidade → "Meu perfil", "Detalhes de jogo" e "Lista de desejos" como **Público**. Deixar "Sempre manter meu tempo de jogo total privado" **desmarcado**.
- [ ] Descobrir o SteamID64 de cada conta (número de 17 dígitos que aparece na URL `steamcommunity.com/profiles/...`; se a URL for personalizada, será resolvida na Task 4).
- [ ] Testar no navegador, para cada conta:
  `https://api.steampowered.com/IPlayerService/GetOwnedGames/v1/?key=SUA_CHAVE&steamid=STEAMID&include_appinfo=1&format=json`
  `https://api.steampowered.com/IWishlistService/GetWishlist/v1/?steamid=STEAMID`
- [ ] Salvar uma resposta curta de cada (com 2 ou 3 jogos, **sem a chave**) em `tests/GameLife.Api.Tests/Steam/Respostas/`. Elas viram os dados dos testes da Task 4.
- [ ] Conferir que `data/` e `*.key` estão no `.gitignore`.

**Por quê:** validar privacidade e formato antes de escrever código evita depurar "lista vazia" achando que é bug.

### Task 2: Modelo de dados e esquema

**Files:**
- Create: `src/GameLife.Api/Models/Steam/ContaSteam.cs`, `VinculoSteamJogo.cs`, `DadosContaSteamJogo.cs`, `PendenciaVinculoSteam.cs`
- Modify: `src/GameLife.Api/Context/GameLifeDbContext.cs`
- Modify: `src/GameLife.Desktop/LocalDatabase.cs`
- Create: migração EF `AdicionarIntegracaoSteam`
- Test: teste de atualização de esquema (no projeto de testes que já cobre `LocalDatabase`)

- [ ] **Step 1:** Escrever as quatro entidades conforme a spec. Use `[MaxLength]` nos textos e enums para `Origem` e `Situacao` da pendência.
- [ ] **Step 2:** No `OnModelCreating`, criar os índices únicos: `ContaSteam.SteamId`, `VinculoSteamJogo.AppId`, `DadosContaSteamJogo (ContaSteamId, AppId)`, `PendenciaVinculoSteam (AppId, Origem)`. Definir `OnDelete`: vínculo e pendência → `Cascade` a partir de `Jogo`? Pense nisso: se o jogo for excluído, o vínculo deve sumir (Cascade) para o AppId poder ser resolvido de novo; dados por conta pertencem à conta (Cascade a partir de `ContaSteam`).
- [ ] **Step 3:** Escrever o teste falho: um banco SQLite criado **sem** as tabelas Steam, com alguns jogos e posses, passa por `LocalDatabase.PrepararAsync`; afirmar que as tabelas novas existem, que o backup foi criado e que as contagens das tabelas antigas não mudaram.
- [ ] **Step 4:** Em `LocalDatabase`, detectar a ausência de `ContasSteam` como `schemaNeedsUpgrade` e acrescentar os `CREATE TABLE IF NOT EXISTS` / `CREATE UNIQUE INDEX IF NOT EXISTS` em `AtualizarEsquemaAsync`.
- [ ] **Step 5:** Gerar a migração EF (`dotnet ef migrations add AdicionarIntegracaoSteam --project src/GameLife.Api`) e conferir que ela só **cria**, nunca altera ou remove.
- [ ] **Step 6:** `dotnet test` verde. Commit: `feat: modelo de dados da integração Steam`.

**Ponto de aprendizado:** por que o vínculo fica numa tabela separada e não em `Jogo.SteamAppId`? (Dica: duas edições, duas contas.)

### Task 3: Chave da API protegida

**Files:**
- Create: `src/GameLife.Api/Services/Seguranca/IArmazenamentoSegredos.cs`
- Create: `src/GameLife.Api/Services/Seguranca/ArmazenamentoSegredosEmMemoria.cs` (para testes e fallback)
- Create: `src/GameLife.Desktop/ArmazenamentoSegredosDpapi.cs`
- Modify: `src/GameLife.Desktop/GameLife.Desktop.csproj` (pacote `System.Security.Cryptography.ProtectedData`)
- Modify: ponto onde o Desktop chama `GameLifeApplication.Criar(..., configurarBuilder)`

- [ ] **Step 1:** Interface com `Task<string?> ObterAsync(string nome, CancellationToken)`, `Task SalvarAsync(string nome, string valor, CancellationToken)` e `Task RemoverAsync(...)`.
- [ ] **Step 2:** Teste da implementação DPAPI usando um diretório temporário: salvar, ler de volta, confirmar que o arquivo em disco **não** contém o texto original.
- [ ] **Step 3:** Implementar com `ProtectedData.Protect(..., DataProtectionScope.CurrentUser)`, gravando em `data/steam-api.key` (caminho recebido no construtor, para o teste usar a pasta temporária).
- [ ] **Step 4:** Registrar a implementação DPAPI no Desktop via `configurarBuilder`. Na API pura, registrar a de memória.
- [ ] **Step 5:** Commit: `feat: armazenamento protegido da chave Steam`.

**Ponto de aprendizado:** inversão de dependência na prática. A API depende da abstração; o Desktop decide a implementação Windows.

### Task 4: Cliente da Steam Web API

**Files:**
- Create: `src/GameLife.Api/Integracoes/Steam/SteamWebApiClient.cs`
- Create: `src/GameLife.Api/Integracoes/Steam/SteamDtos.cs` (records internos: `JogoSteam`, `ConquistasSteam`, `ItemDesejoSteam`)
- Create: `tests/GameLife.Api.Tests/Steam/SteamWebApiClientTests.cs` e um `HttpMessageHandler` falso

- [ ] **Step 1:** Testes falhos, usando as respostas salvas na Task 1:
  - `ObterBibliotecaAsync` converte `playtime_forever` e `rtime_last_played`.
  - Perfil privado (`"response": {}`) gera uma exceção/resultado específico "perfil privado", não lista vazia.
  - `ObterConquistasAsync` conta obtidas e possíveis e devolve o maior `unlocktime`; jogo sem conquistas devolve `null`.
  - `ObterListaDesejosAsync` devolve os appids.
  - `ResolverSteamIdAsync` aceita SteamID64, URL `/profiles/` e URL `/id/` (esta chama `ResolveVanityURL`).
  - Nenhuma mensagem de exceção contém o valor da chave.
- [ ] **Step 2:** Implementar como *typed client* (`AddHttpClient<SteamWebApiClient>`), `BaseAddress = https://api.steampowered.com/`, lendo a chave de `IArmazenamentoSegredos` a cada chamada. Desserializar com `System.Text.Json` e `[JsonPropertyName]`.
- [ ] **Step 3:** Commit: `feat: cliente da Steam Web API`.

**Ponto de aprendizado:** por que o cliente devolve DTOs próprios e não as entidades do banco?

### Task 5: Resolvedor de jogo (vínculo automático e pendências)

**Files:**
- Create: `src/GameLife.Api/Integracoes/Steam/ResolvedorJogoSteam.cs`
- Create: `tests/GameLife.Api.Tests/Steam/ResolvedorJogoSteamTests.cs`

- [ ] **Step 1:** Testes falhos para cada regra 1.1 a 1.5 da spec, incluindo: "The Witcher® 3: Wild Hunt" contra "The Witcher 3: Wild Hunt" (exato após normalização? decidir e testar), "DARK SOULS™ III" contra "Dark Souls III", "Hades" com dois jogos "Hades" e "Hades II" (não pode confundir), edição GOTY indo para pendência.
- [ ] **Step 2:** Implementar recebendo os dados já carregados (lista de jogos e vínculos) para o resolvedor ser lógica pura, sem banco. Ele devolve uma decisão: `Vinculado(jogoId)`, `CriarNovo`, `Pendente(sugestaoId)`.
- [ ] **Step 3:** Commit: `feat: resolução de jogos Steam`.

**Ponto de aprendizado:** separar decisão (pura, testável) de efeito (gravar no banco).

### Task 6: Sincronizar biblioteca e tempo

**Files:**
- Create: `src/GameLife.Api/Integracoes/Steam/SincronizacaoSteamService.cs`
- Create: `src/GameLife.Api/Contracts/SteamContracts.cs` (resumo da sincronização)
- Test: `tests/GameLife.Api.Tests/Steam/SincronizacaoSteamServiceTests.cs` com SQLite em memória

- [ ] **Step 1:** Teste falho principal: duas contas, ambas com o AppId 10 (60 e 30 minutos). Esperado: um `Jogo`, um `VinculoSteamJogo`, uma `PosseJogo` Steam com `CompraDigital`, dois `DadosContaSteamJogo`, um `AcompanhamentoJogo` com 1,5 h.
- [ ] **Step 2:** Mais testes: jogo já cadastrado à mão é vinculado sem duplicar; posse existente não é alterada além de `CompraDigital`; `Status` do acompanhamento não muda; jogo com 0 minutos não cria acompanhamento; erro na conta B não impede a conta A.
- [ ] **Step 3:** Implementar. Garantir que o canal "Steam" exista (procurar por nome normalizado; criar com `PermitePosse` e `PermitePreco` se faltar).
- [ ] **Step 4:** Commit: `feat: sincronizar biblioteca Steam`.

### Task 7: Conquistas incrementais e 100%

- [ ] **Step 1:** Testes: só consulta conquistas quando `rtime_last_played` mudou; acompanhamento usa a conta com mais obtidas; 100% cria uma `Conquista` "100% Steam" uma única vez, mesmo sincronizando de novo ou com as duas contas em 100%.
- [ ] **Step 2:** Implementar no serviço, chamando o cliente em sequência (uma requisição por vez) para respeitar os limites da Steam.
- [ ] **Step 3:** Commit: `feat: conquistas Steam no acompanhamento`.

### Task 8: Lista de desejos

- [ ] **Step 1:** Testes: o mesmo AppId nas duas listas gera um item; jogo já desejado à mão não duplica; item removido da Steam continua no GameLife; AppId sem nome conhecido busca o nome em `appdetails`.
- [ ] **Step 2:** Implementar.
- [ ] **Step 3:** Commit: `feat: importar lista de desejos Steam`.

### Task 9: Endpoints

**Files:**
- Create: `src/GameLife.Api/Controllers/SteamController.cs`
- Modify: `src/GameLife.Api/GameLifeApplication.cs` (registros de DI)
- Modify: `src/GameLife.Api/gamelife-api.http`

- [ ] **Step 1:** Testes de integração com `WebApplicationFactory` e cliente Steam falso: `GET configuracao` nunca devolve a chave; cadastrar conta duplicada dá 409; `sincronizar` sem chave dá 400 com mensagem clara; fluxo de pendência vincular/criar/ignorar.
- [ ] **Step 2:** Implementar o controller enxuto, delegando ao serviço.
- [ ] **Step 3:** Incluir o bloco `steam` na ficha do jogo.
- [ ] **Step 4:** Commit: `feat: endpoints da integração Steam`.

### Task 10: Interface

- [ ] **Step 1:** Seção Steam no Perfil (chave, contas, sincronizar, resumo). Testes com Vitest.
- [ ] **Step 2:** Tela de pendências.
- [ ] **Step 3:** Bloco Steam na ficha do jogo (total + uma linha por conta).
- [ ] **Step 4:** `npm.cmd test` verde. Commit: `feat: telas da integração Steam`.

### Task 11: Publicação e validação real

- [ ] Rodar `.\scripts\publish-local.ps1` (backup, testes, contagens).
- [ ] Abrir o executável, cadastrar a chave e as duas contas, sincronizar.
- [ ] Conferir: jogos em comum aparecem uma vez; tempo somado; detalhe por conta; pendências fazem sentido; lista de desejos sem duplicatas.
- [ ] Fechar, abrir de novo e confirmar que tudo persistiu. Conferir integridade e contagens com `GameLife.DatabaseSafety`.
- [ ] Registrar as lições no Guia_Coding.
