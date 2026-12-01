async function requisitar(url, opcoes, mensagemPadrao) {
  const resposta = opcoes ? await fetch(url, opcoes) : await fetch(url);
  if (resposta.status === 204) return null;
  const dados = await resposta.json().catch(() => null);
  if (!resposta.ok) {
    throw new Error(dados?.detail || dados?.mensagem || mensagemPadrao);
  }
  return dados;
}

const json = (method, corpo) => ({
  method,
  headers: { 'Content-Type': 'application/json' },
  body: corpo === undefined ? undefined : JSON.stringify(corpo)
});

export const obterConfiguracaoSteam = () =>
  requisitar('/api/steam/configuracao', null, 'Não foi possível carregar a integração com a Steam.');

export const salvarChaveSteam = (chave) =>
  requisitar('/api/steam/chave', json('PUT', { chave }), 'Não foi possível salvar a chave.');

export const removerChaveSteam = () =>
  requisitar('/api/steam/chave', { method: 'DELETE' }, 'Não foi possível remover a chave.');

export const cadastrarContaSteam = (perfil, apelido) =>
  requisitar('/api/steam/contas', json('POST', { perfil, apelido: apelido || null }), 'Não foi possível cadastrar a conta.');

export const removerContaSteam = (id) =>
  requisitar(`/api/steam/contas/${id}`, { method: 'DELETE' }, 'Não foi possível remover a conta.');

export const sincronizarSteam = () =>
  requisitar('/api/steam/sincronizar', { method: 'POST' }, 'Não foi possível sincronizar com a Steam.');

export const listarPendenciasSteam = () =>
  requisitar('/api/steam/pendencias', null, 'Não foi possível carregar as pendências.');

export const vincularPendenciaSteam = (id, jogoId) =>
  requisitar(`/api/steam/pendencias/${id}/vincular`, json('POST', { jogoId }), 'Não foi possível vincular.');

export const criarJogoDaPendenciaSteam = (id) =>
  requisitar(`/api/steam/pendencias/${id}/criar-jogo`, { method: 'POST' }, 'Não foi possível criar a ficha.');

export const ignorarPendenciaSteam = (id) =>
  requisitar(`/api/steam/pendencias/${id}/ignorar`, { method: 'POST' }, 'Não foi possível ignorar.');

export async function obterSteamDoJogo(jogoId) {
  const resposta = await fetch(`/api/steam/jogos/${jogoId}`);
  if (resposta.status === 404) return null;
  if (!resposta.ok) throw new Error('Não foi possível carregar os dados da Steam.');
  return resposta.json();
}
