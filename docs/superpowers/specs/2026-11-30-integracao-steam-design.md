# Integração com a Steam (duas contas)

## Intenção

Importar para o GameLife a biblioteca, o tempo de jogo, as conquistas e a lista de desejos das duas contas Steam do usuário, sem duplicar jogos e sem perder o que já foi cadastrado à mão. Cada jogo continua tendo uma ficha única; os dados de cada conta ficam guardados separadamente e aparecem como detalhe.

## Decisões já tomadas

- **Duas contas, um jogo:** o card mostra o tempo somado das contas e as conquistas da conta mais avançada. A ficha abre o detalhe por conta.
- **Vínculo com jogos existentes:** automático quando o título normalizado bate com exatamente um jogo; casos parecidos ou ambíguos vão para uma fila de revisão.
- **Conquistas:** gravar obtidas/possíveis no acompanhamento e registrar na tela Conquistas apenas quando o jogo chegar a 100% em alguma conta.
- **Condução:** implementada pelo Claude a pedido do Bento, com testes; Bento revisa, commita e publica.

## Fontes de dados (Steam Web API)

| Dado | Endpoint | Observação |
|---|---|---|
| Biblioteca + tempo | `IPlayerService/GetOwnedGames/v1` com `include_appinfo=1` e `include_played_free_games=1` | Traz `appid`, `name`, `playtime_forever` (minutos) e `rtime_last_played`. |
| Conquistas | `ISteamUserStats/GetPlayerAchievements/v1` | Uma chamada por jogo e por conta. Lista todas as conquistas com `achieved` e `unlocktime`, então obtidas e possíveis saem da mesma resposta. Jogos sem conquistas respondem erro e devem ser tratados como "sem conquistas". |
| Lista de desejos | `IWishlistService/GetWishlist/v1` | Endpoint usado pela loja, sem documentação oficial. Retorna só `appid`, `priority` e `date_added`. |
| Nome de item da lista de desejos | `store.steampowered.com/api/appdetails?appids=X&filters=basic` | Também não documentado, com limite de requisições. Usar só para appids sem nome conhecido. |
| URL personalizada → SteamID | `ISteamUser/ResolveVanityURL/v1` | Permite cadastrar a conta pela URL do perfil. |

Pré-requisitos nas duas contas: perfil público, "Detalhes de jogo" públicos e lista de desejos pública. Sem isso, as respostas vêm vazias e a sincronização deve avisar em vez de concluir que a conta não tem jogos.

## Modelo de dados

Novas tabelas, sem alterar colunas existentes:

- `ContasSteam`: `Id`, `SteamId` (texto, 17 dígitos, único), `Apelido` (ex.: "Principal", "Secundária"), `UltimaSincronizacao`.
- `VinculosSteamJogos`: `Id`, `AppId` (único), `JogoId`. É a chave contra duplicação. Um jogo pode ter mais de um AppId (edição original e edição completa em contas diferentes), mas um AppId aponta para um único jogo.
- `DadosContasSteamJogos`: `Id`, `ContaSteamId`, `AppId`, `NomeSteam`, `MinutosJogados`, `UltimaVezJogado`, `ConquistasLidasEm`, `ConquistasObtidas`, `ConquistasPossiveis`, `CemPorCentoEm`, `AtualizadoEm`. Único por (`ContaSteamId`, `AppId`).
- `PendenciasVinculoSteam`: `Id`, `AppId`, `NomeSteam`, `Origem` (Biblioteca ou ListaDesejos), `JogoSugeridoId` (opcional), `Situacao` (Pendente, Resolvida, Ignorada), `CriadaEm`. Único por (`AppId`, `Origem`).

A chave da API **não** vai para o banco.

## Regras de sincronização

1. **Resolver o jogo de um AppId**
   1. Se existe `VinculoSteamJogo` para o AppId, usar esse jogo.
   2. Senão, comparar `BibliotecaService.NormalizarTitulo(nomeSteam)` com os títulos existentes. Exatamente um resultado: criar o vínculo automaticamente.
   3. Senão, comparar uma chave "solta" (sem ™ ®, pontuação e sufixos de edição como Edition, Deluxe, GOTY, Remastered, Definitive). Um ou mais resultados: criar pendência com o primeiro como sugestão.
   4. Nenhum resultado em nenhuma comparação: criar um `Jogo` novo e o vínculo.
   5. AppId com pendência aberta não é processado até ser resolvido.
2. **Posse:** para cada jogo resolvido da biblioteca, garantir uma `PosseJogo` no canal Steam com `CompraDigital = true`. O índice único (Jogo, Canal) já impede duplicação entre as contas. A sincronização nunca apaga posses.
3. **Dados por conta:** gravar ou atualizar `DadosContasSteamJogos` para cada AppId de cada conta.
4. **Acompanhamento (canal Steam):** só criar quando a soma dos minutos for maior que zero.
   - `TempoEmHoras` = soma dos minutos de todas as contas, para todos os AppIds do jogo, dividida por 60 e arredondada em 1 casa. Só substitui o valor existente quando for maior (a sincronização nunca reduz um tempo digitado à mão).
   - `ConquistasObtidas`/`ConquistasPossiveis` = da conta com mais obtidas, também sem reduzir o que já está gravado.
   - `Status` e `DataStatus` nunca são alterados pela sincronização.
5. **Conquistas incrementais:** só consultar `GetPlayerAchievements` quando o jogo foi aberto depois da última leitura (`UltimaVezJogado > ConquistasLidasEm`) ou quando ainda não há leitura. Jogos com 0 minutos não são consultados.
6. **100%:** quando obtidas = possíveis > 0 em uma conta e `CemPorCentoEm` ainda está vazio, gravar a data do último `unlocktime` e criar uma `Conquista` com `Tipo = "100% Steam"` para o jogo, se ainda não existir uma do mesmo tipo.
7. **Lista de desejos:** resolver cada AppId das duas contas e garantir um `ItemListaDesejos` por jogo. AppIds que já estão na biblioteca de alguma das contas são ignorados. A sincronização não remove itens que saíram da lista da Steam. O alerta existente de "já está na biblioteca" continua valendo.
8. **Falhas:** um erro em uma conta não cancela a outra. O resultado informa, por conta, o que foi importado e o que falhou.

## Segurança da chave

- Interface `IArmazenamentoSegredos` no projeto da API, com implementação DPAPI (`ProtectedData`, escopo do usuário atual) no projeto Desktop, registrada via `configurarBuilder`.
- Arquivo cifrado em `data/steam-api.key`, ignorado pelo Git.
- A API expõe só "configurada: sim/não". A chave nunca volta em resposta, log ou mensagem de erro (as URLs com `key=` não podem ser logadas).
- Testes usam uma implementação em memória e nunca tocam o arquivo real.

## API do GameLife

- `GET /api/steam/configuracao` → `{ chaveConfigurada, contas[] }`
- `PUT /api/steam/chave`
- `POST /api/steam/contas` (aceita SteamID64 ou URL do perfil), `DELETE /api/steam/contas/{id}`
- `POST /api/steam/sincronizar` → resumo por conta: jogos novos, vínculos automáticos, pendências criadas, desejos adicionados, conquistas atualizadas, erros.
- `GET /api/steam/pendencias`, `POST /api/steam/pendencias/{id}/vincular` `{ jogoId }`, `POST .../criar-jogo`, `POST .../ignorar`
- `GET /api/steam/jogos/{jogoId}` → `{ tempoTotalHoras, contas: [{ apelido, horas, ultimaVezJogado, conquistasObtidas, conquistasPossiveis, cemPorCentoEm }] }`, usado pela ficha. A resposta de `/biblioteca` não muda.

## Interface

- Seção "Steam" em Configurações: chave (campo de senha), contas cadastradas, botão "Sincronizar agora" e o resumo da execução.
- Pendências na mesma seção: nome na Steam, ficha sugerida já selecionada, ações Vincular / Criar ficha nova / Ignorar.
- Ficha do jogo (tela de edição): bloco Steam com o total e uma linha por conta.

## Restrições

- Seguir `AGENTS.md`: backup e comparação de contagens antes de alterar o esquema, nenhuma remoção de dados, testes sem tocar em Área de Trabalho ou AppData reais.
- Esquema novo aplicado pelo `LocalDatabase.AtualizarEsquemaAsync`, com backup e comparação de contagens. Nenhuma migração EF foi criada: o desktop não aplica migrações e o MySQL é só origem legada de importação.
- Sem dependências novas além de `System.Security.Cryptography.ProtectedData` no Desktop.
- Correção junto: `BibliotecaService.NormalizarTitulo` passa a ignorar ™ e ℠ (a normalização KC transformava "™" em "TM", então "DARK SOULS™ III" não batia com "Dark Souls III").
- Sincronização sob demanda (botão). Sem sincronização automática nesta entrega.

## Fora do escopo

- PSN, Xbox, Epic e GOG (a interface do cliente deve permitir somá-las depois).
- Importar cada conquista individualmente.
- Remover posses ou desejos que sumiram da Steam.
- Preços da Steam na lista de desejos.

## Validação

- Testes unitários do vínculo de títulos (exato, solto, ambíguo, AppId já vinculado, duas edições no mesmo jogo).
- Testes do cliente com `HttpMessageHandler` falso: perfil privado, jogo sem conquistas, lista de desejos vazia.
- Teste de sincronização com SQLite em memória cobrindo duas contas com o mesmo jogo: uma posse, tempo somado, conquistas da conta mais avançada.
- Teste de atualização do esquema preservando as contagens.
- Ciclo real: publicar, sincronizar as duas contas, fechar, abrir de novo e conferir integridade e contagens do SQLite.
