const base = '/api/plataformas';

async function requisitar(caminho, opcoes) {
  const resposta = opcoes ? await fetch(`${base}${caminho}`, opcoes) : await fetch(`${base}${caminho}`);
  const dados = resposta.status === 204 ? null : await resposta.json().catch(() => null);
  if (!resposta.ok) throw new Error(dados?.detail || dados?.mensagem || 'Não foi possível acessar as plataformas.');
  return dados;
}

const json = (method, dados) => ({ method, headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(dados) });

export const obterCatalogoPlataformas = () => requisitar('/catalogo');
export const listarMeusDispositivos = () => requisitar('/meus-dispositivos');
export const marcarDispositivo = (codigo, possuo) => requisitar(`/meus-dispositivos/${encodeURIComponent(codigo)}`, json('PUT', { possuo }));
export const listarContas = () => requisitar('/contas');
export const criarConta = (lojaCodigo, apelido) => requisitar('/contas', json('POST', { lojaCodigo, apelido }));
export const excluirConta = (id) => requisitar(`/contas/${id}`, { method: 'DELETE' });
export const gerarPreviaConversao = () => requisitar('/conversao/previa');
