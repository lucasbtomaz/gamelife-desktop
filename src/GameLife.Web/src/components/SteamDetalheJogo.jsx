import { useEffect, useState } from 'react';
import { obterSteamDoJogo } from '../api/steam.js';

const horas = (valor) => `${Number(valor).toLocaleString('pt-BR', { maximumFractionDigits: 1 })} h`;
const data = (valor) => valor ? new Date(valor).toLocaleDateString('pt-BR') : '—';

export default function SteamDetalheJogo({ jogoId }) {
  const [dados, setDados] = useState(null);

  useEffect(() => {
    let ativo = true;
    setDados(null);
    obterSteamDoJogo(jogoId).then((valor) => { if (ativo) setDados(valor); }).catch(() => {});
    return () => { ativo = false; };
  }, [jogoId]);

  if (!Array.isArray(dados?.contas) || dados.contas.length === 0) return null;

  return <section className="panel-card steam-detalhe" aria-labelledby={`steam-detalhe-${jogoId}`}>
    <h2 id={`steam-detalhe-${jogoId}`}>Steam · {horas(dados.tempoTotalHoras)} no total</h2>
    <table>
      <thead>
        <tr><th scope="col">Conta</th><th scope="col">Tempo</th><th scope="col">Última vez</th><th scope="col">Conquistas</th></tr>
      </thead>
      <tbody>
        {dados.contas.map((conta) => <tr key={`${conta.contaId}-${conta.appId}`}>
          <th scope="row">{conta.apelido}{dados.contas.some((outra) => outra.appId !== conta.appId) && conta.nomeSteam
            ? <small> {conta.nomeSteam}</small> : null}</th>
          <td>{horas(conta.horas)}</td>
          <td>{data(conta.ultimaVezJogado)}</td>
          <td>{conta.conquistasPossiveis
            ? `${conta.conquistasObtidas ?? 0}/${conta.conquistasPossiveis}${conta.cemPorCentoEm ? ' · 100%' : ''}`
            : '—'}</td>
        </tr>)}
      </tbody>
    </table>
  </section>;
}
