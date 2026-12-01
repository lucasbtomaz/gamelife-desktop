import { describe, expect, it } from 'vitest';
import { aplicarFiltroDesejos, contarFiltrosDesejos, filtrarDesejos, ordenarDesejos } from './wishlist';

describe('filtro da lista de desejos', () => {
  it('encontra o mesmo jogo sem marcas, pontuação ou acentos', () => {
    const itens = [
      { titulo: "Sid Meier's Civilization® VII" },
      { titulo: 'Pokémon Legends' }
    ];

    expect(filtrarDesejos(itens, 'Sid Meiers Civilization VII').map((item) => item.titulo))
      .toEqual(["Sid Meier's Civilization® VII"]);
    expect(filtrarDesejos(itens, 'pokemon').map((item) => item.titulo))
      .toEqual(['Pokémon Legends']);
  });
});

describe('filtros e ordenação da lista de desejos', () => {
  const itens = [
    { titulo: 'Celeste', jaTenho: true, menorPrecoAtual: 25, precosAtuais: [{ precoAtual: 25, precoCheio: 50, disponivel: true }] },
    { titulo: 'Hades', jaTenho: false, menorPrecoAtual: 40, precosAtuais: [{ precoAtual: 40, precoCheio: 40, disponivel: true }] },
    { titulo: 'Animal Well', jaTenho: false, menorPrecoAtual: null, precosAtuais: [] }
  ];

  it('separa jogos que já tenho, promoções e desejos sem cotação', () => {
    expect(aplicarFiltroDesejos(itens, 'ja-tenho').map((item) => item.titulo)).toEqual(['Celeste']);
    expect(aplicarFiltroDesejos(itens, 'nao-tenho').map((item) => item.titulo)).toEqual(['Hades', 'Animal Well']);
    expect(aplicarFiltroDesejos(itens, 'promocao').map((item) => item.titulo)).toEqual(['Celeste']);
    expect(aplicarFiltroDesejos(itens, 'sem-preco').map((item) => item.titulo)).toEqual(['Animal Well']);
    expect(contarFiltrosDesejos(itens)).toEqual({ todos: 3, 'nao-tenho': 2, 'ja-tenho': 1, promocao: 1, 'sem-preco': 1 });
  });

  it('ordena por nome, menor preço e maior desconto', () => {
    expect(ordenarDesejos(itens, 'nome').map((item) => item.titulo)).toEqual(['Animal Well', 'Celeste', 'Hades']);
    expect(ordenarDesejos(itens, 'menor-preco').map((item) => item.titulo)).toEqual(['Celeste', 'Hades', 'Animal Well']);
    expect(ordenarDesejos(itens, 'maior-desconto')[0].titulo).toBe('Celeste');
  });
});
