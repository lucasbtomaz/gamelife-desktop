import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { vi } from 'vitest';
import PlataformasConfig from './PlataformasConfig.jsx';

const catalogo = {
  ecossistemas: [{ codigo: 'PlayStation', nome: 'PlayStation' }, { codigo: 'Xbox', nome: 'Xbox' }, { codigo: 'PC', nome: 'PC' }],
  lojas: [
    { codigo: 'playstation-store', nome: 'PlayStation Store', ecossistema: 'PlayStation', permiteConta: true, permitePreco: true },
    { codigo: 'steam', nome: 'Steam', ecossistema: 'PC', permiteConta: true, permitePreco: true },
    { codigo: 'nuuvem', nome: 'Nuuvem', ecossistema: null, permiteConta: false, permitePreco: true }
  ],
  dispositivos: [
    { codigo: 'ps4', nome: 'PlayStation 4', ecossistema: 'PlayStation' },
    { codigo: 'ps5', nome: 'PlayStation 5', ecossistema: 'PlayStation' },
    { codigo: 'xbox-series-s', nome: 'Xbox Series S', ecossistema: 'Xbox' },
    { codigo: 'pc', nome: 'PC', ecossistema: 'PC' }
  ]
};

let contas;
let meus;
let proximoId;

const responder = (dados, status = 200) => Promise.resolve({ ok: status < 400, status, json: async () => dados });

beforeEach(() => {
  contas = [];
  meus = ['ps5'];
  proximoId = 1;
  global.fetch = vi.fn((url, opcoes = {}) => {
    const metodo = opcoes.method ?? 'GET';
    if (url === '/api/plataformas/catalogo') return responder(catalogo);
    if (url === '/api/plataformas/meus-dispositivos') return responder(meus);
    if (url.startsWith('/api/plataformas/meus-dispositivos/')) {
      const codigo = url.split('/').at(-1);
      const { possuo } = JSON.parse(opcoes.body);
      meus = possuo ? [...meus, codigo] : meus.filter((item) => item !== codigo);
      return responder(meus);
    }
    if (url === '/api/plataformas/contas' && metodo === 'GET') return responder(contas);
    if (url === '/api/plataformas/contas' && metodo === 'POST') {
      const { lojaCodigo, apelido } = JSON.parse(opcoes.body);
      if (apelido.includes('@')) return responder({ detail: 'Use um apelido em vez do e-mail da conta. O GameLife não guarda e-mails.' }, 400);
      const conta = { id: proximoId++, lojaCodigo, lojaNome: catalogo.lojas.find((item) => item.codigo === lojaCodigo).nome, apelido };
      contas = [...contas, conta];
      return responder(conta, 201);
    }
    if (url.startsWith('/api/plataformas/contas/') && metodo === 'DELETE') {
      const id = Number(url.split('/').at(-1));
      contas = contas.filter((item) => item.id !== id);
      return Promise.resolve({ ok: true, status: 204, json: async () => null });
    }
    if (url === '/api/plataformas/conversao/previa') return responder([
      { canalId: 1, canal: 'PSN', classificacao: 'Loja', destinos: [
        { uso: 'PosseDigital', quantidade: 12, lojaCodigo: 'playstation-store', contaId: null, dispositivoCodigo: null, opcoesConta: [1, 2], opcoesDispositivo: [], decisaoNecessaria: true, motivo: 'Escolha em qual das suas contas esses jogos estão.' }
      ] },
      { canalId: 2, canal: 'PlayStation 4', classificacao: 'Dispositivo', destinos: [
        { uso: 'MidiaFisica', quantidade: 3, lojaCodigo: null, contaId: null, dispositivoCodigo: 'ps4', opcoesConta: [], opcoesDispositivo: ['ps4'], decisaoNecessaria: false, motivo: null }
      ] }
    ]);
    return responder({ detail: 'rota inesperada' }, 404);
  });
});

afterEach(() => vi.restoreAllMocks());

test('agrupa dispositivos por ecossistema e salva os que possuo', async () => {
  render(<PlataformasConfig />);

  const playstation = await screen.findByRole('group', { name: 'PlayStation' });
  expect(within(playstation).getByLabelText('PlayStation 5')).toBeChecked();
  expect(within(playstation).getByLabelText('PlayStation 4')).not.toBeChecked();

  fireEvent.click(within(playstation).getByLabelText('PlayStation 4'));

  await waitFor(() => expect(fetch).toHaveBeenCalledWith('/api/plataformas/meus-dispositivos/ps4', expect.objectContaining({
    method: 'PUT', body: JSON.stringify({ possuo: true })
  })));
  await waitFor(() => expect(within(playstation).getByLabelText('PlayStation 4')).toBeChecked());
});

test('cria as contas Pessoal e Secundária da loja escolhida e permite remover', async () => {
  vi.spyOn(window, 'confirm').mockReturnValue(true);
  render(<PlataformasConfig />);
  const lojas = await screen.findByLabelText('Loja da conta');
  expect(within(lojas).queryByRole('option', { name: 'Nuuvem' })).not.toBeInTheDocument();

  fireEvent.change(lojas, { target: { value: 'steam' } });
  fireEvent.click(screen.getByRole('button', { name: 'Criar Pessoal e Secundária' }));

  const listaSteam = await screen.findByRole('list', { name: 'Contas em Steam' });
  await waitFor(() => expect(within(listaSteam).getAllByRole('listitem')).toHaveLength(2));
  expect(within(listaSteam).getByText('Pessoal')).toBeInTheDocument();
  expect(within(listaSteam).getByText('Secundária')).toBeInTheDocument();

  fireEvent.click(within(listaSteam).getByRole('button', { name: 'Remover conta Secundária de Steam' }));
  await waitFor(() => expect(within(listaSteam).getAllByRole('listitem')).toHaveLength(1));
});

test('mostra o erro do servidor ao tentar usar e-mail como apelido', async () => {
  render(<PlataformasConfig />);
  fireEvent.change(await screen.findByLabelText('Loja da conta'), { target: { value: 'steam' } });
  fireEvent.change(screen.getByLabelText('Apelido da conta'), { target: { value: 'eu@exemplo.com' } });
  fireEvent.click(screen.getByRole('button', { name: 'Adicionar conta' }));

  expect(await screen.findByRole('alert')).toHaveTextContent('O GameLife não guarda e-mails.');
});

test('gera a prévia da conversão sem alterar dados e destaca as decisões', async () => {
  render(<PlataformasConfig />);
  fireEvent.click(await screen.findByRole('button', { name: 'Gerar prévia' }));

  const tabela = await screen.findByRole('table', { name: 'Prévia da conversão' });
  const linhaPsn = within(tabela).getByRole('row', { name: /PSN/ });
  expect(within(linhaPsn).getByText('Jogos digitais')).toBeInTheDocument();
  expect(within(linhaPsn).getByText('12')).toBeInTheDocument();
  expect(within(linhaPsn).getByText(/Escolha em qual das suas contas/)).toBeInTheDocument();
  const linhaPs4 = within(tabela).getByRole('row', { name: /PlayStation 4.*Mídia física/ });
  expect(within(linhaPs4).getByText('Pronto')).toBeInTheDocument();
  expect(fetch.mock.calls.filter(([, opcoes]) => opcoes?.method && opcoes.method !== 'GET')).toHaveLength(0);
});

test('não quebra a tela de Configurações quando a API devolve dados fora do formato', async () => {
  global.fetch = vi.fn(() => Promise.resolve({ ok: true, status: 200, json: async () => ({}) }));

  render(<PlataformasConfig />);

  expect(await screen.findByRole('heading', { name: 'Meus dispositivos' })).toBeInTheDocument();
  expect(screen.getByText('Nenhuma conta cadastrada.')).toBeInTheDocument();
});
