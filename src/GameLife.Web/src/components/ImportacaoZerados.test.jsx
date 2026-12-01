import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { vi } from 'vitest';
import ImportacaoZerados, { formatarDataZerado } from './ImportacaoZerados.jsx';
import { decodificarTexto } from '../utils/lerArquivoTexto.js';

afterEach(() => vi.unstubAllGlobals());

const resposta = (dados, status = 200) => ({ ok: status < 400, status, json: async () => dados });

const mapeamento = {
  titulo: 0, plataforma: 1, dataZerado: 2, anoZerado: null, horas: 3,
  conquistasObtidas: null, conquistasPossiveis: null, identificador: null
};

const linhaBase = {
  plataformaNova: false, precisaoData: 'Dia', horas: null, conquistasObtidas: null, conquistasPossiveis: null,
  identificador: null, erros: [], avisos: [], repetidaDaLinha: null, mesmaFichaNovaDaLinha: null,
  jaRegistradoNoJogoId: null, ambigua: false, acaoSugerida: null, jogoSugeridoId: null, candidatos: []
};

const analise = {
  delimitador: ';',
  colunas: ['Jogo', 'Plataforma', 'Zerado em', 'Horas'],
  mapeamento,
  errosArquivo: [],
  assinatura: 'ABC',
  contagem: { total: 5, novos: 1, paraDecidir: 2, jaRegistrados: 0, repetidos: 1, invalidos: 1 },
  linhas: [
    { ...linhaBase, linha: 2, situacao: 'Novo', titulo: 'Celeste', plataforma: 'Switch', plataformaNova: true,
      dataZerado: '2019-01-01T00:00:00', precisaoData: 'Ano', acaoSugerida: 'Importar' },
    { ...linhaBase, linha: 3, situacao: 'Correspondencia', titulo: 'Hades', plataforma: 'Steam',
      dataZerado: '2021-02-10T00:00:00', horas: 45, acaoSugerida: 'Unir', jogoSugeridoId: 7,
      candidatos: [{
        jogoId: 7, titulo: 'Hades', motivo: 'TituloExato', plataformas: ['Steam'],
        acompanhamentoNaPlataforma: { status: 'NaoTerminado', dataStatus: null, tempoEmHoras: 30 },
        alteracoes: [{ campo: 'Status', atual: 'Não terminado', arquivo: 'Zerado' }],
        conflitos: [{ campo: 'Horas', atual: '30 h', arquivo: '45 h' }]
      }] },
    { ...linhaBase, linha: 4, situacao: 'Correspondencia', titulo: 'Resident Evil 4', plataforma: 'PS5',
      dataZerado: '2023-01-01T00:00:00', precisaoData: 'Ano', ambigua: true,
      candidatos: [
        { jogoId: 1, titulo: 'Resident Evil 4', motivo: 'TituloExato', plataformas: ['PS2'], alteracoes: [], conflitos: [] },
        { jogoId: 2, titulo: 'Resident Evil 4', motivo: 'TituloExato', plataformas: ['PS5'], alteracoes: [], conflitos: [] }
      ] },
    { ...linhaBase, linha: 5, situacao: 'Repetido', titulo: 'Celeste', plataforma: 'Switch',
      dataZerado: '2019-01-01T00:00:00', precisaoData: 'Ano', repetidaDaLinha: 2, acaoSugerida: 'Ignorar' },
    { ...linhaBase, linha: 6, situacao: 'Invalido', titulo: 'Ori', plataforma: null, dataZerado: null, precisaoData: null,
      erros: ['Plataforma vazia.'], acaoSugerida: 'Ignorar' }
  ]
};

const resultado = {
  importados: 1, unidos: 1, mantidosSeparados: 1, ignorados: 1, invalidos: 1,
  fichasCriadas: 2, plataformasCriadas: 1, vinculosSteamCriados: 0,
  linhas: [{ linha: 6, resultado: 'Invalido', jogoId: null, titulo: null, motivo: 'Plataforma vazia.' }]
};

function servidor(rotas) {
  const fetch = vi.fn(async (url, opcoes) => {
    const rota = rotas[`${opcoes?.method ?? 'GET'} ${url}`];
    return rota ? rota(JSON.parse(opcoes.body)) : resposta(null, 404);
  });
  vi.stubGlobal('fetch', fetch);
  return fetch;
}

const arquivo = (texto) => new File([texto], 'zerados.csv', { type: 'text/csv' });

async function carregar() {
  render(<ImportacaoZerados />);
  fireEvent.change(screen.getByLabelText('Arquivo CSV'), { target: { files: [arquivo('Jogo;Plataforma\n')] } });
  return screen.findByRole('list', { name: 'Resumo da prévia' });
}

test('mostra a prévia e só libera a importação depois de decidir as ambíguas', async () => {
  const fetch = servidor({
    'POST /api/importacao-zerados/analisar': () => resposta(analise),
    'POST /api/importacao-zerados/importar': () => resposta(resultado)
  });

  const contagem = await carregar();

  expect(within(contagem).getByText('2').parentElement).toHaveTextContent('para decidir');
  expect(screen.getByLabelText('Título *')).toHaveValue('0');
  expect(screen.getByText('Repete a linha 2.')).toBeInTheDocument();
  expect(screen.getByText('Plataforma vazia.')).toBeInTheDocument();
  const importar = screen.getByRole('button', { name: 'Importar 2 jogos' });
  expect(importar).toBeDisabled();
  expect(screen.getByText('Falta decidir 1 linha.')).toBeInTheDocument();

  const hades = screen.getByRole('listitem', { name: 'Hades' });
  expect(within(hades).getByRole('button', { name: 'Unir' })).toHaveAttribute('aria-pressed', 'true');
  expect(within(hades).getByText('Horas: 30 h → 45 h')).toBeInTheDocument();
  expect(within(hades).getByText(/será mantido/)).toBeInTheDocument();
  fireEvent.click(within(hades).getByLabelText('Substituir os campos divergentes pelos valores do arquivo'));

  const residentEvil = screen.getByRole('listitem', { name: 'Resident Evil 4' });
  expect(within(residentEvil).getByText(/mais de uma ficha/)).toBeInTheDocument();
  expect(within(residentEvil).getByRole('button', { name: 'Unir' })).toBeDisabled();
  fireEvent.click(within(residentEvil).getByRole('button', { name: 'Manter separado' }));

  expect(screen.getByRole('button', { name: 'Importar 3 jogos' })).toBeEnabled();
  fireEvent.click(screen.getByRole('button', { name: 'Importar 3 jogos' }));

  const resumo = await screen.findByRole('status', { name: 'Resultado da importação' });
  expect(resumo).toHaveTextContent('1 Mantidos separados');
  expect(resumo).toHaveTextContent('1 Inválidos');
  const [, opcoes] = fetch.mock.calls.find(([url]) => url.endsWith('/importar'));
  expect(JSON.parse(opcoes.body)).toEqual({
    conteudo: 'Jogo;Plataforma\n',
    mapeamento,
    assinatura: 'ABC',
    decisoes: [
      { linha: 2, acao: 'Importar', jogoId: null, substituirDivergentes: false },
      { linha: 3, acao: 'Unir', jogoId: 7, substituirDivergentes: true },
      { linha: 4, acao: 'ManterSeparado', jogoId: null, substituirDivergentes: false }
    ]
  });
});

test('desmarcar um jogo novo tira ele da importação', async () => {
  servidor({ 'POST /api/importacao-zerados/analisar': () => resposta({ ...analise, linhas: [analise.linhas[0]] }) });

  await carregar();
  fireEvent.click(screen.getByLabelText('Importar linha 2'));

  expect(screen.getByRole('button', { name: 'Importar 0 jogos' })).toBeDisabled();
});

test('trocar a coluna refaz a prévia com o novo mapeamento', async () => {
  const fetch = servidor({ 'POST /api/importacao-zerados/analisar': () => resposta(analise) });

  await carregar();
  fireEvent.change(screen.getByLabelText('Horas'), { target: { value: '' } });

  await waitFor(() => expect(fetch).toHaveBeenCalledTimes(2));
  expect(JSON.parse(fetch.mock.calls[1][1].body).mapeamento).toEqual({ ...mapeamento, horas: null });
});

test('erros do arquivo bloqueiam a importação', async () => {
  servidor({
    'POST /api/importacao-zerados/analisar': () => resposta({
      ...analise, linhas: [], errosArquivo: ['Escolha a coluna com a plataforma.'],
      mapeamento: { ...mapeamento, plataforma: null }
    })
  });

  render(<ImportacaoZerados />);
  fireEvent.change(screen.getByLabelText('Arquivo CSV'), { target: { files: [arquivo('Jogo\n')] } });

  expect(await screen.findByRole('alert', { name: 'Problemas no arquivo' })).toHaveTextContent('plataforma');
  expect(screen.getByRole('button', { name: 'Importar 0 jogos' })).toBeDisabled();
  expect(screen.queryByRole('list', { name: 'Resumo da prévia' })).not.toBeInTheDocument();
});

test('prévia desatualizada é refeita antes de tentar de novo', async () => {
  const fetch = servidor({
    'POST /api/importacao-zerados/analisar': () => resposta({ ...analise, linhas: [analise.linhas[0]] }),
    'POST /api/importacao-zerados/importar': () => resposta({ detail: 'A biblioteca ou o arquivo mudou desde a prévia.' }, 409)
  });

  await carregar();
  fireEvent.click(screen.getByRole('button', { name: 'Importar 1 jogo' }));

  expect(await screen.findByText(/A prévia foi atualizada/)).toBeInTheDocument();
  expect(fetch.mock.calls.filter(([url]) => url.endsWith('/analisar'))).toHaveLength(2);
});

test('datas aparecem com a precisão informada', () => {
  expect(formatarDataZerado('2021-02-10T00:00:00', 'Dia')).toBe('10/02/2021');
  expect(formatarDataZerado('2022-05-01T00:00:00', 'Mes')).toBe('05/2022');
  expect(formatarDataZerado('2019-01-01T00:00:00', 'Ano')).toBe('2019');
});

test('CSV salvo pelo Excel em Windows-1252 mantém os acentos', () => {
  const bytes = new Uint8Array([0x54, 0xED, 0x74, 0x75, 0x6C, 0x6F]);
  expect(decodificarTexto(bytes)).toBe('Título');
  expect(decodificarTexto(new TextEncoder().encode('Título'))).toBe('Título');
});
