export async function listarRetrospectiva() {
  const resposta = await fetch('/api/retrospectiva');
  const dados = await resposta.json().catch(() => null);
  if (!resposta.ok) throw new Error(dados?.detail || 'Não foi possível carregar a retrospectiva.');
  return Array.isArray(dados) ? dados : [];
}
