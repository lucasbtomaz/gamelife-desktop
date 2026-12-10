import {
  anosDisponiveis,
  anosDoItem,
  calcularWrapped,
  itensDoMes,
  itensSemData,
  linhaDoTempo,
  partesData,
  situacaoNoAno,
  textoCompartilhavel
} from './retrospectiva.js';

const item = (dados) => ({ jogoId: dados.id, plataforma: 'PlayStation 4', status: 'Zerado', tempoEmHoras: 10, ...dados });

test('lê a data pelo texto para 1º de janeiro não cair no ano anterior', () => {
  expect(partesData('2024-01-01T00:00:00Z')).toEqual({ ano: 2024, mes: 1 });
  expect(partesData(null)).toBeNull();
});

test('oferece todos os anos desde 2020 até o atual, do mais recente ao mais antigo', () => {
  expect(anosDisponiveis(2026)).toEqual([2026, 2025, 2024, 2023, 2022, 2021, 2020]);
});

test('jogo começado em um ano e terminado dois anos depois aparece nos três', () => {
  const jogo = item({ id: 1, iniciadoEm: '2022-11-01', dataStatus: '2024-02-10' });
  expect(anosDoItem(jogo, 2026)).toEqual([2022, 2023, 2024]);
  expect(situacaoNoAno(jogo, 2023)).toBe('jogando');
  expect(situacaoNoAno(jogo, 2024)).toBe('zerado');
});

test('jogo da Steam entra no ano da última vez que foi aberto', () => {
  const jogo = item({ id: 2, plataforma: 'Steam', status: 'NaoTerminado', ultimaVezJogadoSteam: '2025-06-03T10:00:00Z', sincronizadoSteam: true });
  expect(anosDoItem(jogo, 2026)).toEqual([2025]);
});

test('100% vindo da Steam sem data usa a data da última conquista', () => {
  const jogo = item({ id: 3, plataforma: 'Steam', status: 'Completo100', cemPorCentoEm: '2023-04-09T00:00:00Z' });
  expect(situacaoNoAno(jogo, 2023)).toBe('completo');
});

test('jogo em andamento sem datas conta no ano atual e backlog nunca entra', () => {
  expect(anosDoItem(item({ id: 4, status: 'NaoTerminado' }), 2026)).toEqual([2026]);
  expect(anosDoItem(item({ id: 5, status: 'NaoIniciado', iniciadoEm: '2024-01-01' }), 2026)).toEqual([]);
});

test('aponta jogos finalizados ou dropados sem data', () => {
  const semData = item({ id: 6, status: 'Dropado' });
  expect(itensSemData([semData, item({ id: 7, dataStatus: '2024-01-01' })])).toEqual([semData]);
});

test('calcula o wrapped do ano com destaque, plataformas, meses e comparação', () => {
  const itens = [
    item({ id: 1, titulo: 'Red Dead Redemption 2', tempoEmHoras: 80, dataStatus: '2024-03-10', avaliacao: 10 }),
    item({ id: 2, titulo: 'Sonic CD', tempoEmHoras: 4, dataStatus: '2024-03-20', plataforma: 'Steam', appIdSteam: 200940 }),
    item({ id: 3, titulo: 'Dead Island 2', status: 'Dropado', tempoEmHoras: 6, dataStatus: '2024-07-01' }),
    item({ id: 4, titulo: 'Wo Long', status: 'NaoTerminado', tempoEmHoras: 10, ultimaVezJogadoSteam: '2024-12-24', plataforma: 'STEAM', sincronizadoSteam: true }),
    item({ id: 5, titulo: 'Hades', tempoEmHoras: 30, dataStatus: '2023-05-05' })
  ];

  const wrapped = calcularWrapped(itens, 2024, 2026);

  expect(wrapped.totalJogos).toBe(4);
  expect(wrapped.horasTotais).toBe(100);
  expect(wrapped.maisJogado.titulo).toBe('Red Dead Redemption 2');
  expect(wrapped.fechados.map((jogo) => jogo.titulo)).toEqual(['Red Dead Redemption 2', 'Sonic CD']);
  expect(wrapped.dropados).toHaveLength(1);
  expect(wrapped.jogando).toHaveLength(1);
  expect(wrapped.plataformas[0]).toEqual({ nome: 'PlayStation 4', horas: 86, titulos: 2, fechados: 1 });
  expect(wrapped.plataformas[1]).toEqual({ nome: 'Steam', horas: 14, titulos: 2, fechados: 1 });
  expect(wrapped.mesMaisAtivo).toBe(2);
  expect(wrapped.maisRapido.titulo).toBe('Sonic CD');
  expect(wrapped.notaMedia).toBe(10);
  expect(wrapped.taxaConclusao).toBe(67);
  expect(wrapped.daSteam).toBe(1);
  expect(wrapped.anterior).toEqual({ titulos: 1, fechados: 1, horas: 30 });
  expect(wrapped.persona.titulo).toBe('Fiel a Um Só Mundo');
});

test('ano vazio vira página em branco sem quebrar', () => {
  const wrapped = calcularWrapped([], 2021, 2026);
  expect(wrapped.totalJogos).toBe(0);
  expect(wrapped.maisJogado).toBeNull();
  expect(wrapped.mesMaisAtivo).toBeNull();
  expect(wrapped.persona.titulo).toBe('Página em Branco');
});

test('linha do tempo cobre de 2020 ao ano atual', () => {
  const linha = linhaDoTempo([item({ id: 1, dataStatus: '2021-02-02' })], 2022);
  expect(linha.map((ano) => [ano.ano, ano.fechados])).toEqual([[2020, 0], [2021, 1], [2022, 0]]);
});

test('filtra o mês pelos eventos registrados nele', () => {
  const itens = [item({ id: 1, dataStatus: '2024-03-10' }), item({ id: 2, dataStatus: '2024-04-10' })];
  expect(itensDoMes(itens, 2024, 3, 2026).map((jogo) => jogo.id)).toEqual([1]);
});

test('texto para compartilhar resume o ano', () => {
  const texto = textoCompartilhavel(calcularWrapped([item({ id: 1, titulo: 'Celeste', dataStatus: '2024-01-02' })], 2024, 2026), 'Lucas');
  expect(texto).toContain('WRAPPED GAMELIFE 2024 · Lucas');
  expect(texto).toContain('1º Celeste (10h)');
});
