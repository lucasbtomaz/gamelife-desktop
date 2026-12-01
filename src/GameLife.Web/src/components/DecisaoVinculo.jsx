/**
 * Cartão "isto é o mesmo jogo que...?" usado na revisão da Steam e na importação de zerados.
 * Mostra o item, a ficha escolhida e as ações (unir, manter separado, ignorar).
 */
export default function DecisaoVinculo({
  titulo,
  detalhe,
  jogos,
  jogoId,
  onJogoChange,
  desabilitado = false,
  rotuloSelecao = 'Mesmo jogo que',
  acoes,
  erro,
  children
}) {
  return <li className="steam-pendencia" aria-label={titulo}>
    <div>
      <strong>{titulo}</strong>
      {detalhe && <small>{detalhe}</small>}
    </div>
    {jogos && <label>
      {rotuloSelecao}
      <select value={jogoId} disabled={desabilitado} onChange={(evento) => onJogoChange(evento.target.value)}>
        <option value="">Escolha uma ficha</option>
        {jogos.map((jogo) => <option key={jogo.id} value={jogo.id}>{jogo.titulo}</option>)}
      </select>
    </label>}
    <div className="steam-pendencia-acoes">
      {acoes.map((acao) => <button key={acao.rotulo} type="button"
        className={`${acao.primaria ? 'btn-primary' : 'btn-ghost'} btn-compact`}
        disabled={desabilitado || acao.desabilitada}
        aria-pressed={acao.ativa}
        onClick={acao.onClick}>{acao.rotulo}</button>)}
    </div>
    {children}
    {erro && <p role="alert">{erro}</p>}
  </li>;
}
