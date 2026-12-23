import { indexarDetalhes, montarRecentes } from './detalhesJogos.js';

test('fica com o registro mais recente quando o jogo tem duas plataformas', () => {
  const indice = indexarDetalhes([
    { jogoId: 1, plataforma: 'PSN', dataStatus: '2025-01-01' },
    { jogoId: 1, plataforma: 'STEAM', ultimaVezJogadoSteam: '2026-01-01' }
  ]);
  expect(indice[1].plataforma).toBe('STEAM');
});

test('ordena por último uso, completa com aquisições e não repete jogos', () => {
  const detalhes = indexarDetalhes([
    { jogoId: 1, titulo: 'Antigo', dataStatus: '2024-01-01' },
    { jogoId: 2, titulo: 'Novo', dataStatus: '2026-01-01' },
    { jogoId: 3, titulo: 'Sem data' }
  ]);
  const recentes = montarRecentes(detalhes, [{ jogoId: 2, titulo: 'Novo' }, { jogoId: 3, titulo: 'Sem data' }, { jogoId: 4, titulo: 'Comprado' }, { jogoId: 4, titulo: 'Comprado' }]);
  expect(recentes.map((item) => item.titulo)).toEqual(['Novo', 'Antigo', 'Sem data', 'Comprado']);
});
