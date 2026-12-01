// Estados de progresso, do backlog à conclusão. Os valores coincidem com o enum da API.
export const opcoesStatus = [
  { valor: 'NaoIniciado', rotulo: 'Não iniciado' },
  { valor: 'NaoTerminado', rotulo: 'Em andamento' },
  { valor: 'Pausado', rotulo: 'Pausado' },
  { valor: 'Dropado', rotulo: 'Abandonado' },
  { valor: 'Zerado', rotulo: 'Zerado' },
  { valor: 'Completo100', rotulo: '100% concluído' }
];

const rotulos = Object.fromEntries(opcoesStatus.map((item) => [item.valor, item.rotulo]));

export const rotuloStatus = (status) => rotulos[status] ?? 'Sem acompanhamento';

export const ehConcluido = (status) => status === 'Zerado' || status === 'Completo100';

export function rotuloDataStatus(status) {
  if (ehConcluido(status)) return 'Data da conclusão';
  if (status === 'Dropado') return 'Data do abandono';
  if (status === 'Pausado') return 'Data da pausa';
  return 'Data de atualização';
}

export const formatarAvaliacao = (avaliacao) => avaliacao == null ? null : `${avaliacao}/10`;
