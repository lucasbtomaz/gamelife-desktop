import { render, screen } from '@testing-library/react';
import { vi } from 'vitest';
import SteamDetalheJogo from './SteamDetalheJogo.jsx';

afterEach(() => vi.unstubAllGlobals());

test('mostra o total e uma linha por conta', async () => {
  vi.stubGlobal('fetch', vi.fn(async () => ({
    ok: true,
    status: 200,
    json: async () => ({
      jogoId: 3,
      tempoTotalHoras: 12.5,
      contas: [
        { contaId: 1, apelido: 'Principal', appId: 10, nomeSteam: 'Hollow Knight', horas: 10, ultimaVezJogado: '2026-11-01T00:00:00Z', conquistasObtidas: 63, conquistasPossiveis: 63, cemPorCentoEm: '2026-11-01T00:00:00Z' },
        { contaId: 2, apelido: 'Secundária', appId: 10, nomeSteam: 'Hollow Knight', horas: 2.5, ultimaVezJogado: null, conquistasObtidas: 4, conquistasPossiveis: 63, cemPorCentoEm: null }
      ]
    })
  })));

  render(<SteamDetalheJogo jogoId={3} />);

  expect(await screen.findByRole('heading', { name: 'Steam · 12,5 h no total' })).toBeInTheDocument();
  expect(screen.getByRole('row', { name: /Principal/ })).toHaveTextContent('63/63 · 100%');
  expect(screen.getByRole('row', { name: /Secundária/ })).toHaveTextContent('4/63');
});

test('jogo sem Steam não mostra nada', async () => {
  const fetch = vi.fn(async () => ({ ok: false, status: 404, json: async () => null }));
  vi.stubGlobal('fetch', fetch);

  const { container } = render(<SteamDetalheJogo jogoId={8} />);

  await vi.waitFor(() => expect(fetch).toHaveBeenCalledWith('/api/steam/jogos/8'));
  expect(container).toBeEmptyDOMElement();
});
