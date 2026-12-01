# Importação em lote de jogos zerados (CSV)

## Intenção

Trazer para o GameLife, de uma vez, os jogos zerados que estão numa planilha, sem duplicar fichas e sem perder o que já foi cadastrado à mão. Esta entrega cobre só jogos zerados; outras situações (dropados, em andamento, biblioteca) ficam para depois.

## Onde fica

Configurações → **Importar jogos zerados**, abaixo da seção Steam.

1. Escolher o arquivo CSV.
2. Conferir o mapeamento de colunas (sugerido pelo cabeçalho, ajustável).
3. Conferir a prévia e decidir as correspondências.
4. Importar e ler o resumo.

Nada é gravado antes do passo 4.

## Formato esperado do CSV

- Exportado de qualquer planilha (Excel, Google Planilhas, LibreOffice).
- Separador: `;`, `,` ou tabulação, detectado automaticamente. A linha `sep=;` que o Excel às vezes grava é aceita.
- Codificação: UTF-8 (com ou sem BOM) ou Windows-1252 (padrão do Excel em português). Os acentos são preservados nos dois casos.
- A primeira linha não vazia é o cabeçalho. Linhas totalmente vazias são ignoradas.
- Campos com separador, aspas ou quebra de linha devem estar entre aspas (`"Ori, the Will"`), como as planilhas já fazem.
- Limites: 5 MB e 5.000 linhas por arquivo.

### Colunas

| Campo | Obrigatório | Formatos aceitos | Nomes de cabeçalho reconhecidos automaticamente |
|---|---|---|---|
| Título | Sim | Texto até 200 caracteres | Título, Jogo, Nome, Game, Title |
| Plataforma | Sim | Texto até 100 caracteres. Bate com a plataforma existente ignorando maiúsculas, espaços e pontuação (`PS 5` = `PS5`). Se não existir, é criada. | Plataforma, Platform, Console, Loja |
| Data em que zerou | Uma das duas | `dd/mm/aaaa`, `aaaa-mm-dd`, `mm/aaaa` ou só `aaaa` | Zerado em, Data, Data de conclusão, Concluído em, Finalizado em |
| Ano em que zerou | Uma das duas | `aaaa` (usado quando a data estiver vazia) | Ano, Ano zerado, Year |
| Horas | Não | `45`, `45,5`, `45.5`, `1.234,5`, `12:30` (h:mm), `40h` | Horas, Tempo, Horas jogadas, Playtime |
| Conquistas obtidas | Não | Inteiro, ou o par `40/49` / `40 de 49` numa coluna só | Conquistas, Conquistas obtidas, Troféus |
| Conquistas possíveis | Não | Inteiro | Total de conquistas, Conquistas possíveis, Troféus totais |
| AppID da Steam | Não | Só números; usado apenas quando a plataforma é Steam | AppID, Steam AppID, ID Steam, Identificador |

Precisão da data: quando só o ano é informado, grava-se 01/01 daquele ano; com mês e ano, o dia 1. A prévia avisa nos dois casos. Datas futuras e anteriores a 1970 são recusadas.

Conquistas obtidas sem o total são descartadas com aviso, porque o GameLife exige o total. Obtidas maiores que o total tornam a linha inválida.

### Exemplo

```csv
Título;Plataforma;Zerado em;Horas;Conquistas;Total de conquistas;AppID
Hades;Steam;10/02/2021;45,5;40;49;1145360
Celeste;Switch;2019;;;;
Hollow Knight;PC;05/2018;38;"52/63";;
Ori and the Blind Forest;Xbox;2016;12:30;;;
```

## Regras

### Situação de cada linha

| Situação | Quando | O que acontece |
|---|---|---|
| Novo | Nenhuma ficha parecida | Cria a ficha e o acompanhamento zerado. Pode ser desmarcado. |
| Para decidir | Há ficha com o mesmo AppID, mesmo título ou título parecido | A pessoa escolhe **Unir**, **Manter separado** ou **Ignorar**. |
| Já registrado | Alguma ficha candidata já está zerada nessa plataforma e o arquivo não traz nada novo | Ignorada. |
| Repetido | Mesmo título normalizado e mesma plataforma, ou mesmo AppID, de uma linha anterior do arquivo | Ignorada; vale a primeira ocorrência. Avisa se os dados diferem. |
| Inválido | Título ou plataforma vazios, data, horas ou conquistas ilegíveis | Ignorada e listada com o motivo. Não impede as demais. |

### Correspondência com a biblioteca

1. Plataforma Steam com AppID já vinculado (`VinculosSteamJogos`): a ficha vinculada é a única candidata, mesmo com título diferente. A união vem sugerida.
2. Senão, título normalizado (`BibliotecaService.NormalizarTitulo`) igual ao de uma ficha: uma ficha → união sugerida; várias → ambígua.
3. Senão, título parecido (`ResolvedorJogoSteam.ChaveSolta`, que ignora ™, pontuação e sufixos de edição): sempre ambígua.

Ambígua = sem sugestão; a importação fica bloqueada até a pessoa decidir. O servidor nunca une sem uma decisão explícita para a linha. A tela só pré-marca "Unir" nos casos 1 e no caso 2 com uma única ficha, e a pessoa vê e pode trocar a escolha antes de importar.

Linhas novas com o mesmo título em plataformas diferentes viram **uma** ficha com dois acompanhamentos, como no cadastro manual. O mesmo vale para "manter separado".

### União sem perder dados

Para a ficha escolhida e a plataforma da linha:

- Sem acompanhamento nessa plataforma: cria um, zerado, ligado à posse se ela existir.
- Com acompanhamento:
  - Campo vazio → preenchido com o valor do arquivo.
  - "Não terminado" → passa a "Zerado", e a data passa a ser a data em que zerou. Aparece na prévia como alteração.
  - Campo preenchido com outro valor (horas, conquistas, data de um zerado, status "Dropado") → **conflito**. A prévia mostra "atual → arquivo" e o valor atual é mantido, a não ser que a pessoa marque "Substituir os campos divergentes".
- A importação não cria posse nem altera a biblioteca: zerar um jogo não prova que ele é seu. Plataformas novas são criadas sem permitir posse, como faz o cadastro de acompanhamento.
- Para linhas da Steam com AppID ainda sem vínculo e sem pendência da sincronização, grava-se o vínculo, para que a próxima sincronização da Steam caia na mesma ficha.

### Reimportação

Importar o mesmo arquivo de novo não duplica: as linhas já gravadas aparecem como "Já registrado" e são ignoradas. Isso vale também para linhas que foram mantidas separadas, porque a ficha separada passa a ser uma candidata com os mesmos dados.

### Sem importação parcial

- `POST /api/importacao-zerados/analisar` só lê.
- `POST /api/importacao-zerados/importar` recalcula a prévia dentro de uma transação, compara a assinatura (SHA-256 da prévia) com a que a pessoa viu e recusa com 409 se a biblioteca ou o arquivo mudou. A tela refaz a prévia automaticamente.
- Decisões inválidas (ficha fora da lista, linha sem decisão, duas linhas no mesmo jogo e plataforma) recusam a importação inteira com 400.
- Tudo é gravado num único `SaveChanges` dentro da transação; qualquer falha desfaz tudo.
- Uma importação por vez (`TravaImportacaoZerados`, singleton).

### Resumo

Importados, unidos, mantidos separados, ignorados (repetidos, já registrados e desmarcados) e inválidos, além de fichas e plataformas criadas e AppIDs da Steam vinculados.

## Persistência

Nenhuma tabela ou coluna nova: usa `Jogos`, `Canais`, `AcompanhamentosJogos` e `VinculosSteamJogos`. Por isso o `LocalDatabase` não precisa de atualização de esquema nem de backup extra nesta entrega.

## Validação

- `tests/GameLife.Api.Tests/Importacao`: leitor de CSV, conversão de valores, duplicatas, correspondências ambíguas e parecidas, união preservando campos, substituição só quando pedida, manter separado, arquivo e mapeamento inválidos, linhas inválidas, reimportação, prévia desatualizada, falha no meio sem gravação parcial e AppID da Steam. Todos com SQLite em memória ou InMemory, sem tocar em `data/gamelife.db`, Área de Trabalho ou AppData.
- `src/GameLife.Web/src/components/ImportacaoZerados.test.jsx`: prévia, bloqueio até decidir, payload das decisões, remapeamento, erro de arquivo, prévia desatualizada e leitura em Windows-1252.
- O cartão de decisão (`DecisaoVinculo.jsx`) é compartilhado com as pendências da Steam; os testes existentes da Steam continuam passando.
