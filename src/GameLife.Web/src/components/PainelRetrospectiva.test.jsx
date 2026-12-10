import { render, screen, fireEvent, waitFor, within } from '@testing-library/react';
import { vi } from 'vitest';
import PainelRetrospectiva from './PainelRetrospectiva.jsx';

const HOJE = new Date(2026, 11, 10);

const itensPadrao = [
  { id: 1, jogoId: 1, titulo: 'Elden Ring', plataforma: 'PlayStation 5', status: 'NaoTerminado', tempoEmHoras: 71, conquistasObtidas: 30, conquistasPossiveis: 42, dataStatus: '2026-11-02' },
  { id: 2, jogoId: 2, titulo: 'Hades II', plataforma: 'STEAM', status: 'Zerado', tempoEmHoras: 38, conquistasObtidas: 30, conquistasPossiveis: 35, dataStatus: '2026-11-04' }
];

function configurarApi({ itens = itensPadrao, steam = { chaveConfigurada: false, contas: [] } } = {}) {
  global.fetch = vi.fn((url, opcoes) => {
    const metodo = opcoes?.method ?? 'GET';
    const responder = (corpo, status = 200) => Promise.resolve({ ok: status < 400, status, json: async () => corpo });
    if (url === '/api/retrospectiva') return responder(itens);
    if (url === '/api/steam/configuracao') return responder(steam);
    if (url === '/api/steam/sincronizar' && metodo === 'POST') return responder({ contas: [], concluidaEm: '2026-12-10T12:00:00Z' });
    if (url.startsWith('/api/acompanhamentos-jogos')) return responder({ id: 99, ...JSON.parse(opcoes.body) }, metodo === 'POST' ? 201 : 200);
    return responder({}, 404);
  });
}

const chamadas = (url, metodo) => fetch.mock.calls.filter(([alvo, opcoes]) => alvo === url && (opcoes?.method ?? 'GET') === metodo);

beforeEach(() => configurarApi());
afterEach(() => vi.restoreAllMocks());

test('renderiza o painel de retrospectiva com título e todos os anos desde 2020', async () => {
  render(<PainelRetrospectiva hoje={HOJE} />);
  expect(screen.getByRole('heading', { name: /retrospectiva de jogos/i })).toBeInTheDocument();
  const anos = within(screen.getByRole('group', { name: 'Ano da retrospectiva' }));
  expect(anos.getByRole('button', { name: '2026 (Atual)' })).toBeInTheDocument();
  expect(anos.getByRole('button', { name: '2020' })).toBeInTheDocument();
  expect(anos.queryByRole('button', { name: '2019' })).not.toBeInTheDocument();
});

test('alterna para o modo Wrapped Anual', async () => {
  render(<PainelRetrospectiva hoje={HOJE} />);
  fireEvent.click(await screen.findByRole('button', { name: /review mensal/i }));
  expect(await screen.findByRole('button', { name: 'Dezembro/2026' })).toBeInTheDocument();
  fireEvent.click(screen.getByRole('button', { name: /wrapped anual/i }));
  expect(await screen.findByText('Seu Ano no Mundo dos Games')).toBeInTheDocument();
});

test('conta jogos 100% concluídos entre os zerados', async () => {
  configurarApi({ itens: [
    { id: 1, titulo: 'Elden Ring', plataforma: 'PlayStation 5', status: 'NaoTerminado', tempoEmHoras: 71, dataStatus: '2026-11-02' },
    { id: 2, titulo: 'Hades II', plataforma: 'STEAM', status: 'Zerado', tempoEmHoras: 38, dataStatus: '2026-11-04' },
    { id: 3, titulo: 'Celeste', plataforma: 'STEAM', status: 'Completo100', tempoEmHoras: 20, dataStatus: '2026-11-05' }
  ] });
  render(<PainelRetrospectiva hoje={HOJE} />);

  expect(await screen.findByRole('button', { name: 'Zerados (2)' })).toBeInTheDocument();
  expect(screen.getByRole('button', { name: 'Jogando (1)' })).toBeInTheDocument();
  expect(screen.getByText('100% concluído')).toBeInTheDocument();
});

test('mostra o wrapped de anos anteriores com o jogo mais jogado em destaque', async () => {
  configurarApi({ itens: [
    ...itensPadrao,
    { id: 3, jogoId: 3, titulo: 'Red Dead Redemption 2', plataforma: 'PlayStation 4', status: 'Zerado', tempoEmHoras: 90, dataStatus: '2024-05-10' },
    { id: 4, jogoId: 4, titulo: 'Sonic CD', plataforma: 'Steam', status: 'Zerado', tempoEmHoras: 4, dataStatus: '2024-06-10' }
  ] });
  render(<PainelRetrospectiva hoje={HOJE} />);

  fireEvent.click(within(screen.getByRole('group', { name: 'Ano da retrospectiva' })).getByRole('button', { name: '2024' }));

  expect(await screen.findByRole('heading', { name: 'Jogos de 2024' })).toBeInTheDocument();
  expect(screen.getByRole('button', { name: 'Zerados (2)' })).toBeInTheDocument();
  fireEvent.click(screen.getByRole('button', { name: 'Próximo slide' }));
  fireEvent.click(screen.getByRole('button', { name: 'Próximo slide' }));
  expect(screen.getByText(/O jogo que você jogou mais que qualquer outro em 2024 é/)).toHaveTextContent('Red Dead Redemption 2');
});

test('não exibe dados de demonstração quando ainda não há registros', async () => {
  configurarApi({ itens: [] });
  render(<PainelRetrospectiva hoje={HOJE} />);

  expect(await screen.findByText(/Nada por aqui ainda/)).toBeInTheDocument();
  expect(screen.queryByText(/The Witcher 3/)).not.toBeInTheDocument();
  expect(screen.getByRole('button', { name: 'Todos (0)' })).toBeInTheDocument();
});

test('adiciona manualmente um jogo dropado', async () => {
  render(<PainelRetrospectiva hoje={HOJE} />);
  const formulario = await screen.findByRole('form', { name: 'Adicionar jogo à retrospectiva' });

  fireEvent.change(within(formulario).getByLabelText('Nome do jogo'), { target: { value: 'Dead Island 2' } });
  fireEvent.change(within(formulario).getByLabelText('Plataforma'), { target: { value: 'PlayStation 5' } });
  fireEvent.click(within(formulario).getByLabelText('Dropei'));
  fireEvent.change(within(formulario).getByLabelText('Quando dropou'), { target: { value: '2023-07-01' } });
  fireEvent.change(within(formulario).getByLabelText('Nota (1 a 10)'), { target: { value: '5' } });
  fireEvent.click(within(formulario).getByRole('button', { name: 'Adicionar' }));

  await waitFor(() => expect(chamadas('/api/acompanhamentos-jogos', 'POST')).toHaveLength(1));
  const corpo = JSON.parse(chamadas('/api/acompanhamentos-jogos', 'POST')[0][1].body);
  expect(corpo).toMatchObject({ titulo: 'Dead Island 2', plataforma: 'PlayStation 5', status: 'Dropado', dataStatus: '2023-07-01', avaliacao: 5, adicionarBiblioteca: false });
  expect(await screen.findByText('Dead Island 2 adicionado à retrospectiva.')).toBeInTheDocument();
});

test('marcar como zerado um jogo trazido pela Steam atualiza sem duplicar e preserva as conquistas', async () => {
  configurarApi({ itens: [
    { id: 7, jogoId: 7, titulo: 'Wo Long', plataforma: 'Steam', status: 'NaoTerminado', tempoEmHoras: 33.5, conquistasObtidas: 12, conquistasPossiveis: 50, ultimaVezJogadoSteam: '2026-03-01T00:00:00Z', sincronizadoSteam: true, appIdSteam: 1448440 }
  ] });
  render(<PainelRetrospectiva hoje={HOJE} />);
  const formulario = await screen.findByRole('form', { name: 'Adicionar jogo à retrospectiva' });

  fireEvent.change(within(formulario).getByLabelText('Nome do jogo'), { target: { value: 'wo long' } });
  fireEvent.change(within(formulario).getByLabelText('Plataforma'), { target: { value: 'Steam' } });
  fireEvent.change(within(formulario).getByLabelText('Quando zerou'), { target: { value: '2026-03-02' } });
  fireEvent.click(within(formulario).getByRole('button', { name: 'Adicionar' }));

  await waitFor(() => expect(chamadas('/api/acompanhamentos-jogos/7', 'PUT')).toHaveLength(1));
  expect(chamadas('/api/acompanhamentos-jogos', 'POST')).toHaveLength(0);
  const corpo = JSON.parse(chamadas('/api/acompanhamentos-jogos/7', 'PUT')[0][1].body);
  expect(corpo).toMatchObject({ status: 'Zerado', tempoEmHoras: 33.5, conquistasObtidas: 12, conquistasPossiveis: 50 });
  expect(screen.getByText('⟳ Steam automático')).toBeInTheDocument();
});

test('sincroniza a Steam sozinho quando a última leitura está antiga', async () => {
  configurarApi({ steam: { chaveConfigurada: true, contas: [{ id: 1, apelido: 'Principal', ultimaSincronizacao: '2026-12-01T00:00:00Z' }] } });
  render(<PainelRetrospectiva hoje={HOJE} />);

  await waitFor(() => expect(chamadas('/api/steam/sincronizar', 'POST')).toHaveLength(1));
  await waitFor(() => expect(chamadas('/api/retrospectiva', 'GET').length).toBeGreaterThanOrEqual(2));
});

test('não sincroniza a Steam quando não há conta configurada', async () => {
  render(<PainelRetrospectiva hoje={HOJE} />);

  expect(await screen.findByText(/Steam não conectada/)).toBeInTheDocument();
  expect(chamadas('/api/steam/sincronizar', 'POST')).toHaveLength(0);
});
