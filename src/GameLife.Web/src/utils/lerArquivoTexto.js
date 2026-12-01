/**
 * Lê um CSV exportado de planilha. O Excel em português costuma salvar em Windows-1252,
 * então tentamos UTF-8 primeiro e, se os bytes não forem UTF-8 válido, caímos para Windows-1252.
 */
export function decodificarTexto(bytes) {
  try {
    return new TextDecoder('utf-8', { fatal: true }).decode(bytes);
  } catch {
    return new TextDecoder('windows-1252').decode(bytes);
  }
}

export async function lerArquivoTexto(arquivo) {
  const bytes = typeof arquivo.arrayBuffer === 'function'
    ? await arquivo.arrayBuffer()
    : await new Response(arquivo).arrayBuffer();
  return decodificarTexto(new Uint8Array(bytes));
}
