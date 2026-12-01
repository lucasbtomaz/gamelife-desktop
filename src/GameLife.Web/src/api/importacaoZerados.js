export class PreviaDesatualizadaError extends Error {}

async function enviar(url, corpo, mensagemPadrao) {
  const resposta = await fetch(url, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(corpo)
  });
  const dados = await resposta.json().catch(() => null);
  if (resposta.status === 409) throw new PreviaDesatualizadaError(dados?.detail || mensagemPadrao);
  if (!resposta.ok) throw new Error(dados?.detail || dados?.title || mensagemPadrao);
  return dados;
}

export const analisarImportacaoZerados = (conteudo, mapeamento) =>
  enviar('/api/importacao-zerados/analisar', { conteudo, mapeamento: mapeamento ?? null },
    'Não foi possível ler o arquivo.');

export const importarZerados = (conteudo, mapeamento, assinatura, decisoes) =>
  enviar('/api/importacao-zerados/importar', { conteudo, mapeamento, assinatura, decisoes },
    'Não foi possível importar os jogos.');
