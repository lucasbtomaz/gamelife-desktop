import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { vi } from 'vitest';
import GameTrackingScreen from './GameTrackingScreen.jsx';

const registro = {
  id: 1, jogoId: 10, titulo: 'Hades', plataforma: 'PC', status: 'Zerado', dataStatus: '2026-11-05T00:00:00',
  tempoEmHoras: 30, conquistasPossiveis: 20, conquistasObtidas: 10, percentualConquistas: 50, estaNaBiblioteca: false
};
const registroXbox = {
  ...registro,
  id: 2,
  plataforma: 'XBOX',
  status: 'NaoTerminado',
  tempoEmHoras: 8,
  conquistasObtidas: 4,
  percentualConquistas: 20
};

beforeEach(() => { global.fetch = vi.fn().mockResolvedValue({ ok: true, json: async () => [] }); });
afterEach(() => vi.restoreAllMocks());

test('cadastra acompanhamento com inclusão opcional na Biblioteca', async () => {
  render(<GameTrackingScreen />);
  expect(await screen.findByText(/nenhum jogo acompanhado/i)).toBeInTheDocument();
  fetch.mockResolvedValueOnce({ ok: true, json: async () => registro });

  fireEvent.change(screen.getByLabelText('Nome do jogo'), { target: { value: 'Hades' } });
  fireEvent.change(screen.getByLabelText('Plataforma'), { target: { value: 'PC' } });
  fireEvent.change(screen.getByLabelText('Status'), { target: { value: 'Zerado' } });
  fireEvent.change(screen.getByLabelText('Conquistas possíveis'), { target: { value: '20' } });
  fireEvent.change(screen.getByLabelText('Conquistas obtidas'), { target: { value: '10' } });
  fireEvent.click(screen.getByLabelText('Adicionar à Biblioteca'));
  fireEvent.click(screen.getByRole('button', { name: 'Salvar acompanhamento' }));

  await waitFor(() => expect(fetch).toHaveBeenLastCalledWith('/api/acompanhamentos-jogos', expect.objectContaining({
    method: 'POST', body: expect.stringContaining('"adicionarBiblioteca":true')
  })));
  expect(await screen.findByRole('heading', { name: 'Hades' })).toBeInTheDocument();
  expect(screen.getByText('50%')).toBeInTheDocument();
});

test('edita e exclui um acompanhamento existente', async () => {
  fetch.mockResolvedValueOnce({ ok: true, json: async () => [registro] });
  vi.spyOn(window, 'confirm').mockReturnValue(true);
  render(<GameTrackingScreen />);
  expect(await screen.findByRole('heading', { name: 'Hades' })).toBeInTheDocument();

  fireEvent.click(screen.getByRole('button', { name: 'Editar Hades em PC' }));
  expect(screen.getByRole('button', { name: 'Atualizar acompanhamento' })).toBeInTheDocument();
  expect(screen.getByText('Data da conclusão')).toBeInTheDocument();

  fetch.mockResolvedValueOnce({ ok: true, json: async () => ({ ...registro, status: 'Dropado' }) });
  fireEvent.change(screen.getByLabelText('Status'), { target: { value: 'Dropado' } });
  fireEvent.click(screen.getByRole('button', { name: 'Atualizar acompanhamento' }));
  await waitFor(() => expect(fetch).toHaveBeenLastCalledWith('/api/acompanhamentos-jogos/1', expect.objectContaining({ method: 'PUT' })));

  fetch.mockResolvedValueOnce({ ok: true, json: async () => ({}) });
  fireEvent.click(screen.getByRole('button', { name: 'Excluir Hades em PC' }));
  await waitFor(() => expect(screen.queryByRole('heading', { name: 'Hades' })).not.toBeInTheDocument());
});

test('agrupa dois acompanhamentos do mesmo jogo em uma ficha', async () => {
  fetch.mockResolvedValueOnce({ ok: true, json: async () => [registro, registroXbox] });

  render(<GameTrackingScreen />);

  expect(await screen.findByRole('heading', { name: 'Hades' })).toBeInTheDocument();
  expect(screen.getAllByRole('article')).toHaveLength(1);
  expect(screen.getByRole('group', { name: 'PC' })).toBeInTheDocument();
  const xbox = screen.getByRole('group', { name: 'XBOX' });
  expect(xbox).toBeInTheDocument();
  expect(within(xbox).getByText('Em andamento')).toBeInTheDocument();
});

test('edita somente a plataforma selecionada dentro da ficha', async () => {
  fetch.mockResolvedValueOnce({ ok: true, json: async () => [registro, registroXbox] });
  render(<GameTrackingScreen />);
  await screen.findByRole('heading', { name: 'Hades' });

  fireEvent.click(screen.getByRole('button', { name: 'Editar Hades em XBOX' }));
  expect(screen.getByLabelText('Plataforma')).toHaveValue('XBOX');
  expect(screen.getByLabelText('Tempo em horas')).toHaveValue(8);

  fetch.mockResolvedValueOnce({ ok: true, json: async () => ({ ...registroXbox, tempoEmHoras: 12 }) });
  fireEvent.change(screen.getByLabelText('Tempo em horas'), { target: { value: '12' } });
  fireEvent.click(screen.getByRole('button', { name: 'Atualizar acompanhamento' }));

  await waitFor(() => expect(fetch).toHaveBeenLastCalledWith('/api/acompanhamentos-jogos/2', expect.objectContaining({ method: 'PUT' })));
  expect(screen.getByRole('group', { name: 'PC' })).toHaveTextContent('30 h');
  expect(screen.getByRole('group', { name: 'XBOX' })).toHaveTextContent('12 h');
});

test('oferece os seis estados de progresso no formulário', async () => {
  render(<GameTrackingScreen />);
  await screen.findByText(/nenhum jogo acompanhado/i);

  const opcoes = within(screen.getByLabelText('Status')).getAllByRole('option').map((item) => item.textContent);
  expect(opcoes).toEqual(['Não iniciado', 'Em andamento', 'Pausado', 'Abandonado', 'Zerado', '100% concluído']);
});

test('envia data de início e avaliação e exibe no cartão', async () => {
  render(<GameTrackingScreen />);
  await screen.findByText(/nenhum jogo acompanhado/i);
  fetch.mockResolvedValueOnce({ ok: true, json: async () => ({
    ...registro, status: 'Pausado', iniciadoEm: '2026-01-10T00:00:00', avaliacao: 8
  }) });

  fireEvent.change(screen.getByLabelText('Nome do jogo'), { target: { value: 'Hades' } });
  fireEvent.change(screen.getByLabelText('Plataforma'), { target: { value: 'PC' } });
  fireEvent.change(screen.getByLabelText('Status'), { target: { value: 'Pausado' } });
  fireEvent.change(screen.getByLabelText('Data de início'), { target: { value: '2026-01-10' } });
  fireEvent.change(screen.getByLabelText('Avaliação (1 a 10)'), { target: { value: '8' } });
  fireEvent.click(screen.getByRole('button', { name: 'Salvar acompanhamento' }));

  await waitFor(() => expect(fetch).toHaveBeenLastCalledWith('/api/acompanhamentos-jogos', expect.objectContaining({ method: 'POST' })));
  const corpo = JSON.parse(fetch.mock.calls.at(-1)[1].body);
  expect(corpo).toMatchObject({ status: 'Pausado', iniciadoEm: '2026-01-10', avaliacao: 8 });
  const cartao = await screen.findByRole('group', { name: 'PC' });
  expect(within(cartao).getByText('Pausado')).toBeInTheDocument();
  expect(within(cartao).getByText('8/10')).toBeInTheDocument();
});

test('preenche início e avaliação ao editar um acompanhamento', async () => {
  fetch.mockResolvedValueOnce({ ok: true, json: async () => [{ ...registro, status: 'Completo100', iniciadoEm: '2026-02-01T00:00:00', avaliacao: 10 }] });
  render(<GameTrackingScreen />);
  expect(await screen.findByText('100% concluído')).toBeInTheDocument();

  fireEvent.click(screen.getByRole('button', { name: 'Editar Hades em PC' }));

  expect(screen.getByLabelText('Status')).toHaveValue('Completo100');
  expect(screen.getByLabelText('Data de início')).toHaveValue('2026-02-01');
  expect(screen.getByLabelText('Avaliação (1 a 10)')).toHaveValue(10);
});

test('impede data de início posterior à data do status', async () => {
  render(<GameTrackingScreen />);
  await screen.findByText(/nenhum jogo acompanhado/i);
  const chamadas = fetch.mock.calls.length;

  fireEvent.change(screen.getByLabelText('Nome do jogo'), { target: { value: 'Hades' } });
  fireEvent.change(screen.getByLabelText('Plataforma'), { target: { value: 'PC' } });
  fireEvent.change(screen.getByLabelText('Status'), { target: { value: 'Zerado' } });
  fireEvent.change(screen.getByLabelText('Data de início'), { target: { value: '2026-05-02' } });
  fireEvent.change(screen.getByLabelText('Data da conclusão'), { target: { value: '2026-05-01' } });
  fireEvent.click(screen.getByRole('button', { name: 'Salvar acompanhamento' }));

  expect(await screen.findByRole('alert')).toHaveTextContent('A data de início não pode ser posterior à data do status.');
  expect(fetch.mock.calls.length).toBe(chamadas);
});
