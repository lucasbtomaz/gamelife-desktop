import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { vi } from 'vitest';
import SteamIntegracao from './SteamIntegracao.jsx';

afterEach(() => vi.unstubAllGlobals());

const resposta = (dados, ok = true, status = 200) => ({ ok, status, json: async () => dados });

function servidor({ configuracao, pendencias = [], jogos = [], sincronizacao, extra = {} }) {
  const estado = { configuracao, pendencias };
  const fetch = vi.fn(async (url, opcoes) => {
    const chave = `${opcoes?.method ?? 'GET'} ${url}`;
    if (extra[chave]) return extra[chave](estado, opcoes);
    if (chave === 'GET /api/steam/configuracao') return resposta(estado.configuracao);
    if (chave === 'GET /api/steam/pendencias') return resposta(estado.pendencias);
    if (chave === 'GET /api/jogos') return resposta(jogos);
    if (chave === 'POST /api/steam/sincronizar') return resposta(sincronizacao);
    return resposta(null, true, 204);
  });
  vi.stubGlobal('fetch', fetch);
  return { fetch, estado };
}

const semNada = { chaveConfigurada: false, contas: [], pendenciasAbertas: 0 };
const pronto = {
  chaveConfigurada: true,
  pendenciasAbertas: 0,
  contas: [
    { id: 1, steamId: '76561198000000001', apelido: 'Principal', ultimaSincronizacao: null, jogosNaBiblioteca: 0 },
    { id: 2, steamId: '76561198000000002', apelido: 'Secundária', ultimaSincronizacao: null, jogosNaBiblioteca: 0 }
  ]
};

test('sem chave e sem conta não deixa sincronizar', async () => {
  servidor({ configuracao: semNada });
  render(<SteamIntegracao />);

  expect(await screen.findByText('Nenhuma conta cadastrada.')).toBeInTheDocument();
  expect(screen.getByRole('button', { name: 'Sincronizar agora' })).toBeDisabled();
});

test('salva a chave sem mostrá-la e limpa o campo', async () => {
  const { fetch } = servidor({
    configuracao: semNada,
    extra: {
      'PUT /api/steam/chave': (estado) => {
        estado.configuracao = { ...semNada, chaveConfigurada: true };
        return resposta(null, true, 204);
      }
    }
  });
  render(<SteamIntegracao />);

  const campo = await screen.findByLabelText(/Chave da Web API/);
  expect(campo).toHaveAttribute('type', 'password');
  fireEvent.change(campo, { target: { value: '0123456789ABCDEF0123456789ABCDEF' } });
  fireEvent.click(screen.getByRole('button', { name: 'Salvar chave' }));

  expect(await screen.findByText('Chave salva com segurança neste computador.')).toBeInTheDocument();
  expect(fetch).toHaveBeenCalledWith('/api/steam/chave', expect.objectContaining({
    method: 'PUT',
    body: JSON.stringify({ chave: '0123456789ABCDEF0123456789ABCDEF' })
  }));
  expect(campo).toHaveValue('');
  expect(screen.getByText('configurada')).toBeInTheDocument();
});

test('mostra o erro da API ao cadastrar conta', async () => {
  servidor({
    configuracao: { ...semNada, chaveConfigurada: true },
    extra: { 'POST /api/steam/contas': () => resposta({ detail: 'Esta conta Steam já está cadastrada.' }, false, 409) }
  });
  render(<SteamIntegracao />);

  fireEvent.change(await screen.findByLabelText('SteamID64 ou URL do perfil'), { target: { value: '76561198000000001' } });
  fireEvent.click(screen.getByRole('button', { name: 'Adicionar conta' }));

  expect(await screen.findByRole('alert')).toHaveTextContent('Esta conta Steam já está cadastrada.');
});

test('sincroniza e mostra o resumo por conta', async () => {
  servidor({
    configuracao: pronto,
    sincronizacao: {
      contas: [
        { contaId: 1, apelido: 'Principal', jogosNaBiblioteca: 120, desejosNaSteam: 8, erro: null },
        { contaId: 2, apelido: 'Secundária', jogosNaBiblioteca: 0, desejosNaSteam: 0, erro: 'Perfil privado.' }
      ],
      jogosCriados: 90, vinculosAutomaticos: 25, pendenciasCriadas: 5, possesCriadas: 115,
      desejosAdicionados: 8, conquistasLidas: 70, jogosCompletados: 3, falhas: 0,
      concluidaEm: '2026-11-30T18:00:00Z'
    }
  });
  render(<SteamIntegracao />);

  fireEvent.click(await screen.findByRole('button', { name: 'Sincronizar agora' }));

  const resumo = within(await screen.findByRole('status', { name: 'Resultado da sincronização' }));
  expect(resumo.getByText('Fichas novas').parentElement).toHaveTextContent('90');
  expect(resumo.getByText(/120 jogos, 8 na lista de desejos/)).toBeInTheDocument();
  expect(resumo.getByText('Perfil privado.')).toBeInTheDocument();
});

test('pendência vem com a sugestão marcada e some ao vincular', async () => {
  const { fetch } = servidor({
    configuracao: { ...pronto, pendenciasAbertas: 1 },
    pendencias: [{ id: 7, appId: 292030, nomeSteam: 'The Witcher 3 GOTY', origem: 'Biblioteca', jogoSugeridoId: 4, jogoSugeridoTitulo: 'The Witcher 3', criadaEm: '2026-11-30T18:00:00Z' }],
    jogos: [{ id: 9, titulo: 'Celeste' }, { id: 4, titulo: 'The Witcher 3' }],
    extra: {
      'POST /api/steam/pendencias/7/vincular': (estado) => {
        estado.pendencias = [];
        return resposta(null, true, 204);
      }
    }
  });
  render(<SteamIntegracao />);

  const item = within(await screen.findByRole('listitem', { name: 'The Witcher 3 GOTY' }));
  await waitFor(() => expect(item.getByRole('combobox')).toHaveValue('4'));
  fireEvent.click(item.getByRole('button', { name: 'Vincular' }));

  await waitFor(() => expect(screen.queryByRole('listitem', { name: 'The Witcher 3 GOTY' })).not.toBeInTheDocument());
  expect(fetch).toHaveBeenCalledWith('/api/steam/pendencias/7/vincular', expect.objectContaining({ body: JSON.stringify({ jogoId: 4 }) }));
});
