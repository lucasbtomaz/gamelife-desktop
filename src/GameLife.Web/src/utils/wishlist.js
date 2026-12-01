export const normalizarBusca = (texto) => String(texto ?? '')
  .normalize('NFD')
  .replace(/[\u0300-\u036f]/g, '')
  .replace(/[^\p{L}\p{N}]/gu, '')
  .toLocaleLowerCase('pt-BR')
  .trim();

export const filtrarDesejos = (itens = [], termo = '') => {
  const busca = normalizarBusca(termo);
  if (!busca) return itens;

  return itens.filter((item) => {
    const lojasAtuais = (item.precosAtuais ?? []).map((preco) => preco.canalNome);
    const lojasHistoricas = (item.historicoPrecos ?? []).map((preco) => preco.canalNome);
    return [item.titulo, ...lojasAtuais, ...lojasHistoricas]
      .some((texto) => normalizarBusca(texto).includes(busca));
  });
};

const obterNomes = (precos, menorPreco) => {
  const menor = Number(menorPreco);
  if (!Number.isFinite(menor)) return [];

  return Array.from(new Set((precos ?? [])
    .filter((preco) => preco.disponivel && Number(preco.precoAtual) === menor)
    .map((preco) => preco.canalNome?.trim())
    .filter(Boolean)))
    .sort((a, b) => a.localeCompare(b, 'pt-BR'));
};

export const obterOrigensMenores = (item = {}) => ({
  atual: obterNomes(item.precosAtuais, item.menorPrecoAtual),
  historico: obterNomes(item.historicoPrecos, item.menorPrecoHistorico)
});

export const formatarOrigens = (nomes = []) => {
  if (nomes.length === 0) return '';
  if (nomes.length === 1) return nomes[0];
  return `${nomes[0]} +${nomes.length - 1}`;
};

const precoNumerico = (valor) => {
  const numero = Number(valor);
  return valor == null || !Number.isFinite(numero) ? null : numero;
};

export const maiorDesconto = (item = {}) => (item.precosAtuais ?? []).reduce((maior, preco) => {
  const atual = precoNumerico(preco.precoAtual);
  const cheio = precoNumerico(preco.precoCheio);
  if (!preco.disponivel || atual == null || cheio == null || cheio <= 0 || atual >= cheio) return maior;
  return Math.max(maior, (1 - (atual / cheio)) * 100);
}, 0);

export const temCotacao = (item = {}) => precoNumerico(item.menorPrecoAtual) != null;

export const FILTROS_DESEJOS = {
  todos: { rotulo: 'Todos', aplica: () => true },
  'nao-tenho': { rotulo: 'Ainda não tenho', aplica: (item) => !item.jaTenho },
  'ja-tenho': { rotulo: 'Já tenho', aplica: (item) => Boolean(item.jaTenho) },
  promocao: { rotulo: 'Em promoção', aplica: (item) => maiorDesconto(item) > 0 },
  'sem-preco': { rotulo: 'Sem cotação', aplica: (item) => !temCotacao(item) }
};

export const ORDENACOES_DESEJOS = {
  nome: 'Nome (A-Z)',
  'menor-preco': 'Menor preço',
  'maior-desconto': 'Maior desconto'
};

const porTitulo = (a, b) => String(a.titulo ?? '').localeCompare(String(b.titulo ?? ''), 'pt-BR');

export const aplicarFiltroDesejos = (itens = [], filtro = 'todos') =>
  itens.filter((FILTROS_DESEJOS[filtro] ?? FILTROS_DESEJOS.todos).aplica);

export const contarFiltrosDesejos = (itens = []) => Object.fromEntries(
  Object.entries(FILTROS_DESEJOS).map(([chave, { aplica }]) => [chave, itens.filter(aplica).length]));

export const ordenarDesejos = (itens = [], ordem = 'nome') => {
  const copia = [...itens];
  if (ordem === 'menor-preco') {
    return copia.sort((a, b) => {
      const pa = precoNumerico(a.menorPrecoAtual);
      const pb = precoNumerico(b.menorPrecoAtual);
      if (pa == null && pb == null) return porTitulo(a, b);
      if (pa == null) return 1;
      if (pb == null) return -1;
      return pa - pb || porTitulo(a, b);
    });
  }
  if (ordem === 'maior-desconto') {
    return copia.sort((a, b) => maiorDesconto(b) - maiorDesconto(a) || porTitulo(a, b));
  }
  return copia.sort(porTitulo);
};
