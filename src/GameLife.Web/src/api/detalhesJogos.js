import { listarRetrospectiva } from './retrospectiva.js';

const momento = (item) => new Date(item.ultimaVezJogadoSteam ?? item.dataStatus ?? item.iniciadoEm ?? 0).getTime() || 0;

/**
 * A rota da retrospectiva já traz AppID, horas e conquistas de cada jogo acompanhado.
 * Aqui ela vira um índice por jogo, para capas e destaque sem mudar a API.
 */
export function indexarDetalhes(itens) {
  const porJogo = {};
  for (const item of itens) {
    const atual = porJogo[item.jogoId];
    if (!atual || momento(item) > momento(atual)) porJogo[item.jogoId] = item;
  }
  return porJogo;
}

export const listarDetalhesJogos = async () => indexarDetalhes(await listarRetrospectiva());

/** Jogados mais recentemente primeiro; completa com as últimas aquisições. */
export function montarRecentes(detalhes, adquiridos = [], limite = 8) {
  const jogados = Object.values(detalhes).filter((item) => momento(item) > 0)
    .sort((a, b) => momento(b) - momento(a)).slice(0, limite);
  const vistos = new Set(jogados.map((item) => item.jogoId));
  const extras = [];
  for (const jogo of adquiridos) {
    if (vistos.has(jogo.jogoId)) continue;
    vistos.add(jogo.jogoId);
    extras.push({ ...jogo, ...detalhes[jogo.jogoId], titulo: jogo.titulo });
  }
  return [...jogados, ...extras].slice(0, limite);
}
