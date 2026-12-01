# Roteiro até o lançamento público

Cada etapa é pequena, entrega valor sozinha e só começa quando as dependências estão concluídas. Toda etapa que toca persistência segue o mesmo ritual: backup recuperável antes, contagem por tabela antes e depois, migração somente aditiva (ou com reversão testada) e testes com SQLite temporário.

## Regras comuns de aceite

- Build, testes .NET, testes do frontend e testes Pester verdes no CI Windows.
- Nenhuma tela perde recurso existente; cada regressão corrigida ganha teste.
- Mudança de esquema: teste que cria o banco no formato anterior, aplica `LocalDatabase.PrepararAsync` e compara `SqliteDatabaseSafety` antes/depois.
- Nada de scraping, endpoint privado, senha ou token de sessão de terceiros.
- Nenhum banco, backup, log, planilha, credencial ou caminho absoluto no Git.

## Etapa 1 · Estados de progresso, início e avaliação (concluída nesta branch)

- Estados: Não iniciado, Em andamento, Pausado, Abandonado, Zerado, 100% concluído.
- Valores numéricos antigos preservados (0, 1, 2); novos estados anexados no fim do enum.
- Colunas nulas `IniciadoEm` e `Avaliacao` (1 a 10) em `AcompanhamentosJogos`, por jogo e plataforma.
- "100% concluído" conta como zerado no Início, no resumo da Biblioteca e na Retrospectiva.
- Contratos antigos da API continuam aceitos (campos novos opcionais).

## Etapa 2 · Histórico de progresso

Depende de: 1.

- Tabela nova `HistoricoAcompanhamentos` (status anterior, novo status, data, tempo) gravada na mesma transação de cada alteração.
- Linha do tempo por jogo e plataforma na tela de acompanhamento.
- Aceite: alterar o status gera exatamente um registro; excluir o acompanhamento não apaga o histórico sem confirmação.

## Etapa 3 · Busca, filtros combináveis e operações em lote

Depende de: 1.

- Filtros por estado, plataforma, forma de acesso, ano e coleção, combináveis e preservados entre telas.
- Ordenação por avaliação, horas e data de conclusão.
- Seleção múltipla para mudar estado ou adicionar a coleção, com prévia e confirmação.
- Escolha aleatória do backlog respeitando os filtros ativos.
- Aceite: medir busca e filtro com 5.000 jogos gerados em teste (meta: resposta abaixo de 200 ms na API).

## Etapa 4 · Identificadores por origem

Depende de: nenhuma (pode correr em paralelo com 2 e 3).

- Tabela `IdentificadoresExternos` (JogoId, Origem, IdentificadorExterno, SincronizadoEm), única por Origem + Identificador.
- Nunca unir fichas só por título parecido: título igual sem identificador comum gera sugestão, não fusão.
- Aceite: dois jogos com o mesmo título e AppIDs diferentes continuam separados.

## Etapa 5 · Importação em lote (planilha pessoal, CSV)

Depende de: 4.

- Prévia linha a linha, detecção de duplicatas, escolha unir ou manter separado, gravação transacional.
- Histórico de importações com origem, data e contagens; reimportar o mesmo arquivo não cria duplicatas.
- Aceite: importar duas vezes o mesmo arquivo de teste deixa as contagens idênticas.

## Etapa 6 · Conquistas e metas

Depende de: 1 e 4.

- Metas por jogo (ex.: 100%), lista de pendências e progresso por série.
- Revisão manual sempre possível; campo para link de guia externo.
- Sincronização automática apenas por API oficial (ver bloqueios abaixo).

## Etapa 7 · Lista de desejos para compras

Depende de: nenhuma.

- Preço-alvo por loja, região e moeda; disponibilidade; link; histórico já existente reaproveitado.
- Dados informados pelo usuário primeiro. Fonte automática só com API e licença adequadas.

## Etapa 8 · Duração estimada e metadados

Depende de: 4.

- Estimativa de duração exibida separada do tempo jogado, com fonte e atribuição visíveis.
- Somente provedores com termos de uso compatíveis.

## Etapa 9 · Preparação para lançamento

Depende de: todas as anteriores que forem entrar na versão 1.

- Backup e restauração pela interface (cópia via API de backup do SQLite, validação de integridade e contagens).
- Exportação completa em JSON/CSV.
- Revisão de privacidade, logs sem dados pessoais, acessibilidade (teclado, contraste, rótulos), estratégia de atualização e armazenamento protegido de credenciais (DPAPI no Windows).

## Bloqueios que dependem de decisão

- **Steam:** a Web API oficial exige chave do usuário e perfil público; a chave deve ficar em configuração local protegida. Confirmar antes de iniciar.
- **PlayStation, Xbox, Nintendo, Epic, GOG:** não há API pública oficial e estável para bibliotecas pessoais sem login da conta. Fica fora até existir caminho autorizado; até lá, importação por CSV.
- **Duração (HowLongToBeat) e preços (lojas, The Game Collection):** não há API licenciada pública conhecida. Exige acordo ou outro provedor licenciado.
