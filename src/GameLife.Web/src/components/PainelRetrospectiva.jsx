import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import html2canvas from 'html2canvas';
import { listarRetrospectiva } from '../api/retrospectiva.js';
import { obterConfiguracaoSteam, sincronizarSteam } from '../api/steam.js';
import { rotuloStatus } from '../utils/progresso.js';
import {
  MESES,
  anosDisponiveis,
  calcularWrapped,
  ehFechado,
  itensDoMes,
  itensSemData,
  linhaDoTempo,
  textoCompartilhavel
} from '../utils/retrospectiva.js';
import CapaJogo from './CapaJogo.jsx';
import FormularioRetrospectiva from './FormularioRetrospectiva.jsx';
import WrappedStories from './WrappedStories.jsx';

// A Steam é consultada sozinha ao abrir a retrospectiva quando a última leitura passou deste intervalo.
const INTERVALO_SINCRONIZACAO_MS = 6 * 60 * 60 * 1000;

const Icon = ({ children, size = 18 }) => (
  <svg aria-hidden="true" width={size} height={size} viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round">
    {children}
  </svg>
);

const fmt = (valor) => Number(valor || 0).toLocaleString('pt-BR', { maximumFractionDigits: 1 });

const ROTULOS_SITUACAO = { zerado: 'Zerado', completo: '100% concluído', dropado: 'Dropado', pausado: 'Pausado', jogando: 'Jogando' };

function descreverSincronizacao(data, agora) {
  if (!data) return 'nunca sincronizada';
  const minutos = Math.max(0, Math.round((agora - new Date(data).getTime()) / 60000));
  if (minutos < 1) return 'sincronizada agora';
  if (minutos < 60) return `sincronizada há ${minutos} min`;
  const horas = Math.round(minutos / 60);
  if (horas < 48) return `sincronizada há ${horas}h`;
  return `sincronizada há ${Math.round(horas / 24)} dias`;
}

function CartaoJogo({ item, onEditar }) {
  return <article className="game-status-card retro-card">
    <CapaJogo titulo={item.titulo} appIdSteam={item.appIdSteam} plataforma={item.plataforma} className="retro-card-capa" />
    <div className="retro-card-corpo">
      <div className="card-top">
        <span className="platform-tag">{item.plataforma}</span>
        <span className={`status-badge status-${item.status || 'NaoTerminado'}`}>
          {ROTULOS_SITUACAO[item.situacao] ?? rotuloStatus(item.status)}
        </span>
      </div>
      <h3>{item.titulo}</h3>
      <div className="card-bottom">
        <span>⏱️ {fmt(item.tempoEmHoras)} horas</span>
        {item.conquistasPossiveis > 0 && <span>🏆 {item.conquistasObtidas || 0} / {item.conquistasPossiveis}</span>}
        {item.avaliacao != null && <span>⭐ {item.avaliacao}/10</span>}
      </div>
      <div className="retro-card-rodape">
        {item.sincronizadoSteam
          ? <span className="selo-steam" title="Horas e conquistas atualizadas pela sincronização">⟳ Steam automático</span>
          : <span className="selo-manual">✎ Manual</span>}
        <button type="button" className="retro-link" onClick={() => onEditar(item)} aria-label={`Editar ${item.titulo}`}>Editar</button>
      </div>
    </div>
  </article>;
}

export default function PainelRetrospectiva({ nomeJogador = '', hoje }) {
  const dataBase = useMemo(() => hoje ?? new Date(), [hoje]);
  const anoAtual = dataBase.getFullYear();

  const [itens, setItens] = useState([]);
  const [carregando, setCarregando] = useState(true);
  const [erro, setErro] = useState('');
  const [ano, setAno] = useState(anoAtual);
  const [mes, setMes] = useState(dataBase.getMonth() + 1);
  const [modo, setModo] = useState('wrapped'); // 'wrapped' | 'mensal'
  const [filtroLista, setFiltroLista] = useState('todos');
  const [emEdicao, setEmEdicao] = useState(null);
  const [mensagem, setMensagem] = useState('');
  const [copiado, setCopiado] = useState(false);
  const [steam, setSteam] = useState({ estado: 'desconhecido', ultima: null, erro: '' });

  const cartaoWrappedRef = useRef(null);
  const formularioRef = useRef(null);
  const [gerandoImagem, setGerandoImagem] = useState(false);
  const [sucessoDownload, setSucessoDownload] = useState(false);

  const recarregar = useCallback(() => listarRetrospectiva()
    .then((dados) => { setItens(dados); setErro(''); })
    .catch((falha) => setErro(falha.message)), []);

  const sincronizar = useCallback(async () => {
    setSteam((atual) => ({ ...atual, estado: 'sincronizando', erro: '' }));
    try {
      const resultado = await sincronizarSteam();
      setSteam({ estado: 'pronta', ultima: resultado?.concluidaEm ?? new Date().toISOString(), erro: '' });
      await recarregar();
    } catch (falha) {
      setSteam((atual) => ({ ...atual, estado: 'erro', erro: falha.message }));
    }
  }, [recarregar]);

  useEffect(() => {
    let ativo = true;
    recarregar().finally(() => { if (ativo) setCarregando(false); });

    obterConfiguracaoSteam().then((configuracao) => {
      if (!ativo) return;
      const contas = Array.isArray(configuracao?.contas) ? configuracao.contas : [];
      if (!configuracao?.chaveConfigurada || contas.length === 0) {
        setSteam({ estado: 'desligada', ultima: null, erro: '' });
        return;
      }
      const datas = contas.map((conta) => conta.ultimaSincronizacao);
      const maisAntiga = datas.some((data) => !data) ? null : [...datas].sort()[0];
      setSteam({ estado: 'pronta', ultima: datas.filter(Boolean).sort().at(-1) ?? null, erro: '' });
      if (!maisAntiga || Date.now() - new Date(maisAntiga).getTime() > INTERVALO_SINCRONIZACAO_MS) sincronizar();
    }).catch(() => { if (ativo) setSteam({ estado: 'desligada', ultima: null, erro: '' }); });

    return () => { ativo = false; };
  }, [recarregar, sincronizar]);

  const wrapped = useMemo(() => calcularWrapped(itens, ano, anoAtual), [itens, ano, anoAtual]);
  const linha = useMemo(() => linhaDoTempo(itens, anoAtual), [itens, anoAtual]);
  const semData = useMemo(() => itensSemData(itens), [itens]);
  const itensPeriodo = useMemo(
    () => modo === 'mensal' ? itensDoMes(itens, ano, mes, anoAtual) : wrapped.itens,
    [modo, itens, ano, mes, anoAtual, wrapped.itens]
  );

  const periodo = useMemo(() => {
    const zerados = itensPeriodo.filter((item) => ehFechado(item.situacao));
    const dropados = itensPeriodo.filter((item) => item.situacao === 'dropado');
    const jogando = itensPeriodo.filter((item) => !ehFechado(item.situacao) && item.situacao !== 'dropado');
    const horas = Number(itensPeriodo.reduce((soma, item) => soma + (Number(item.tempoEmHoras) || 0), 0).toFixed(1));
    const conquistas = itensPeriodo.reduce((soma, item) => soma + (Number(item.conquistasObtidas) || 0), 0);
    const plataformas = itensPeriodo.reduce(
      (mapa, item) => mapa.set(item.plataforma, (mapa.get(item.plataforma) || 0) + (Number(item.tempoEmHoras) || 1)),
      new Map());
    const favorita = [...plataformas.entries()].sort((a, b) => b[1] - a[1])[0]?.[0] ?? '—';
    return { zerados, dropados, jogando, horas, conquistas, favorita };
  }, [itensPeriodo]);

  const listaFiltrada = itensPeriodo.filter((item) => {
    if (filtroLista === 'zerados') return ehFechado(item.situacao);
    if (filtroLista === 'dropados') return item.situacao === 'dropado';
    if (filtroLista === 'jogando') return !ehFechado(item.situacao) && item.situacao !== 'dropado';
    return true;
  });

  const editar = (item) => {
    setEmEdicao(itens.find((candidato) => candidato.id === item.id) ?? item);
    setMensagem('');
    formularioRef.current?.scrollIntoView?.({ behavior: 'smooth', block: 'start' });
  };

  const aoSalvar = async (texto) => {
    setEmEdicao(null);
    setMensagem(texto);
    await recarregar();
  };

  const copiarResumo = () => {
    navigator.clipboard?.writeText(textoCompartilhavel(wrapped, nomeJogador));
    setCopiado(true);
    setTimeout(() => setCopiado(false), 2500);
  };

  const baixarCartaoImagem = async () => {
    if (modo !== 'wrapped') {
      setModo('wrapped');
      await new Promise((resolver) => setTimeout(resolver, 300));
    }
    if (!cartaoWrappedRef.current) return;
    setGerandoImagem(true);
    setSucessoDownload(false);
    try {
      const canvas = await html2canvas(cartaoWrappedRef.current, { backgroundColor: '#070a13', scale: 2, useCORS: true, logging: false });
      const link = document.createElement('a');
      link.href = canvas.toDataURL('image/png');
      link.download = `retrospectiva-gamelife-${ano}.png`;
      document.body.appendChild(link);
      link.click();
      document.body.removeChild(link);
      setSucessoDownload(true);
      setTimeout(() => setSucessoDownload(false), 4500);
    } catch (falha) {
      console.error('Erro ao gerar imagem com html2canvas:', falha);
    } finally {
      setGerandoImagem(false);
    }
  };

  const maiorAnoLinha = Math.max(1, ...linha.map((item) => item.fechados));
  const mesesDisponiveis = ano === anoAtual ? MESES.slice(0, dataBase.getMonth() + 1) : MESES;

  return (
    <main id="retrospectiva" className="retrospectiva-container">
      <header className="page-header retrospectiva-header">
        <div>
          <span className="eyebrow">ESTATÍSTICAS & REVIEW</span>
          <h1>Retrospectiva de Jogos</h1>
          <p>Seu Wrapped anual desde 2020: a Steam entra sozinha e o resto você registra à mão.</p>
        </div>

        <div className="retrospectiva-actions">
          <button type="button" onClick={baixarCartaoImagem} disabled={gerandoImagem} className="btn-wrapped-share btn-wrapped-download" title="Baixar imagem em PNG da retrospectiva anual">
            <Icon><path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4M7 10l5 5 5-5M12 15V3" /></Icon>
            {gerandoImagem ? 'Gerando Imagem...' : 'Baixar Cartão (PNG)'}
          </button>
          <button type="button" onClick={copiarResumo} className="btn-wrapped-share" title="Copiar resumo em texto">
            <Icon><rect x="9" y="9" width="13" height="13" rx="2" ry="2" /><path d="M5 15H4a2 2 0 0 1-2-2V4a2 2 0 0 1 2-2h9a2 2 0 0 1 2 2v1" /></Icon>
            {copiado ? 'Texto Copiado!' : 'Compartilhar Texto'}
          </button>
        </div>
      </header>

      <div className={`retro-steam-status steam-${steam.estado}`} role="status" aria-label="Situação da Steam">
        {steam.estado === 'sincronizando' && <><span className="loader loader-mini" /> Buscando seus jogos na Steam...</>}
        {steam.estado === 'pronta' && <span>Steam {descreverSincronizacao(steam.ultima, Date.now())}. Novos jogos e horas entram sozinhos.</span>}
        {steam.estado === 'erro' && <span>Não foi possível sincronizar a Steam agora: {steam.erro}</span>}
        {steam.estado === 'desligada' && <span>Steam não conectada. Cadastre a chave e a conta em Configurações para importar automaticamente.</span>}
        {(steam.estado === 'pronta' || steam.estado === 'erro') && <button type="button" className="retro-link" onClick={sincronizar}>Sincronizar agora</button>}
      </div>

      <div className="retrospectiva-toolbar">
        <div className="period-selectors" role="group" aria-label="Ano da retrospectiva">
          <span className="period-label">Ano:</span>
          {anosDisponiveis(anoAtual).map((valor) => <button key={valor} type="button" className={`period-btn ${ano === valor ? 'active' : ''}`} onClick={() => setAno(valor)} aria-pressed={ano === valor}>
            {valor}{valor === anoAtual ? ' (Atual)' : ''}
          </button>)}
        </div>

        <div className="mode-toggle">
          <button type="button" className={`mode-btn ${modo === 'wrapped' ? 'active' : ''}`} onClick={() => setModo('wrapped')}>Wrapped Anual</button>
          <button type="button" className={`mode-btn ${modo === 'mensal' ? 'active' : ''}`} onClick={() => setModo('mensal')}>Review Mensal</button>
        </div>
      </div>

      {carregando && <div className="empty-state"><span className="loader" /><h3>Calculando suas estatísticas e horas de jogo...</h3></div>}
      {erro && <div className="feedback erro page-feedback" role="alert">{erro}</div>}
      {sucessoDownload && <div className="feedback sucesso page-feedback" role="alert">✨ Imagem da retrospectiva gerada (retrospectiva-gamelife-{ano}.png)!</div>}

      {!carregando && modo === 'wrapped' && <div className="wrapped-experience">
        <WrappedStories wrapped={wrapped} nomeJogador={nomeJogador} />

        <section className="retro-linha-tempo" aria-label="Linha do tempo desde 2020">
          <div className="list-panel-header"><div><span className="eyebrow">HALL DA FAMA</span><h2>Jogos fechados por ano</h2></div></div>
          <div className="linha-tempo-barras">
            {linha.map((item) => <button key={item.ano} type="button" className={`linha-tempo-ano ${item.ano === ano ? 'active' : ''}`} onClick={() => setAno(item.ano)} aria-label={`${item.ano}: ${item.fechados} fechados, ${item.titulos} jogos`}>
              <span className="linha-tempo-valor">{item.fechados}</span>
              <span className="linha-tempo-barra"><i style={{ height: `${Math.max(4, (item.fechados / maiorAnoLinha) * 100)}%` }} /></span>
              <strong>{item.ano}</strong>
              <small>{item.titulos} {item.titulos === 1 ? 'jogo' : 'jogos'} · {fmt(item.horas)}h</small>
            </button>)}
          </div>
        </section>

        <div className="wrapped-card-preview-section">
          <div className="preview-heading">
            <span className="eyebrow">COMPARTILHAMENTO NAS REDES</span>
            <h2>Cartão do seu Wrapped {ano}</h2>
            <p>Baixe em PNG para mandar no WhatsApp, Discord ou nos stories.</p>
          </div>
          <div className="wrapped-card-wrapper">
            <div ref={cartaoWrappedRef} className="spotify-wrapped-card" style={{ backgroundColor: '#070a13' }}>
              <div className="card-brand-row">
                <div className="brand-group">
                  <span className="brand-icon">🎮</span>
                  <div><strong className="brand-name">GAMELIFE</strong><span className="brand-sub">{nomeJogador ? nomeJogador.toUpperCase() : 'RETROSPECTIVA OFICIAL'}</span></div>
                </div>
                <span className="year-badge">WRAPPED {ano}</span>
              </div>
              <div className="card-persona-box">
                <span className="persona-tag">SEU ARQUÉTIPO GAMER</span>
                <h3 className="persona-title">{wrapped.persona.titulo}</h3>
                <p className="persona-desc">{wrapped.persona.descricao}</p>
              </div>
              <div className="card-metrics-grid">
                <div className="metric-box"><span className="metric-val">{fmt(wrapped.horasTotais)}h</span><span className="metric-lbl">Jogadas</span></div>
                <div className="metric-box"><span className="metric-val">{wrapped.fechados.length}</span><span className="metric-lbl">Zerados</span></div>
                <div className="metric-box"><span className="metric-val">{wrapped.totalJogos}</span><span className="metric-lbl">Jogos</span></div>
              </div>
              <div className="card-top-games">
                <div className="top-games-header"><span>👑 TOP JOGOS DO ANO</span><span>{ano}</span></div>
                <div className="top-games-list">
                  {wrapped.maisJogados.slice(0, 4).map((jogo, indice) => <div key={jogo.id} className="top-game-row">
                    <span className={`game-rank rank-${indice + 1}`}>{indice + 1}</span>
                    <span className="game-name">{jogo.titulo}</span>
                    <span className="game-hours">{fmt(jogo.tempoEmHoras)}h</span>
                  </div>)}
                  {wrapped.maisJogados.length === 0 && <div className="top-game-row"><span className="game-name">Nenhum jogo registrado</span></div>}
                </div>
              </div>
              <div className="card-milestones-row">
                <div className="milestone-box"><span className="milestone-label">🚀 1º zerado</span><strong className="milestone-val">{wrapped.primeiroFechado?.titulo || '—'}</strong></div>
                <div className="milestone-box"><span className="milestone-label">🏁 Último zerado</span><strong className="milestone-val">{wrapped.ultimoFechado?.titulo || '—'}</strong></div>
              </div>
              <div className="card-footer-row">
                <span className="footer-tag">gamelife • wrapped {ano}</span>
                <div className="soundwave-bar">{[10, 18, 8, 22, 14, 20, 12, 16].map((altura, indice) => <span key={indice} style={{ height: `${altura}px` }} />)}</div>
              </div>
            </div>
          </div>
        </div>
      </div>}

      {!carregando && modo === 'mensal' && <div className="retrospectiva-content">
        <div className="period-selectors retro-meses" role="group" aria-label="Mês da review">
          <span className="period-label">Mês:</span>
          {mesesDisponiveis.map((nome, indice) => <button key={nome} type="button" className={`period-btn ${mes === indice + 1 ? 'active' : ''}`} onClick={() => setMes(indice + 1)}>
            {nome}/{ano}
          </button>)}
        </div>
        <div className="summary-cards-grid">
          <div className="summary-card stat-purple"><div className="stat-icon">⏱️</div><div className="stat-data"><span className="stat-number">{fmt(periodo.horas)}h</span><span className="stat-label">Horas registradas nos jogos do mês</span></div></div>
          <div className="summary-card stat-amber"><div className="stat-icon">🏆</div><div className="stat-data"><span className="stat-number">{periodo.conquistas}</span><span className="stat-label">Conquistas Desbloqueadas</span></div></div>
          <div className="summary-card stat-emerald"><div className="stat-icon">🎮</div><div className="stat-data"><span className="stat-number">{periodo.zerados.length}</span><span className="stat-label">Jogos Finalizados</span></div></div>
          <div className="summary-card stat-cyan"><div className="stat-icon">🎯</div><div className="stat-data"><span className="stat-number">{periodo.favorita}</span><span className="stat-label">Plataforma Favorita</span></div></div>
        </div>
      </div>}

      {!carregando && <section className="retrospectiva-list-panel">
        <div className="list-panel-header">
          <div>
            <span className="eyebrow">HISTÓRICO</span>
            <h2>{modo === 'mensal' ? `Jogos de ${MESES[mes - 1]}/${ano}` : `Jogos de ${ano}`}</h2>
          </div>
          <div className="category-tabs">
            <button type="button" className={`tab-filter ${filtroLista === 'todos' ? 'active' : ''}`} onClick={() => setFiltroLista('todos')}>Todos ({itensPeriodo.length})</button>
            <button type="button" className={`tab-filter ${filtroLista === 'zerados' ? 'active' : ''}`} onClick={() => setFiltroLista('zerados')}>Zerados ({periodo.zerados.length})</button>
            <button type="button" className={`tab-filter ${filtroLista === 'jogando' ? 'active' : ''}`} onClick={() => setFiltroLista('jogando')}>Jogando ({periodo.jogando.length})</button>
            <button type="button" className={`tab-filter ${filtroLista === 'dropados' ? 'active' : ''}`} onClick={() => setFiltroLista('dropados')}>Dropados ({periodo.dropados.length})</button>
          </div>
        </div>
        {listaFiltrada.length === 0
          ? <p className="retro-vazio">Nada por aqui ainda. Adicione abaixo os jogos que você zerou, dropou ou está jogando.</p>
          : <div className="game-grid-cards">{listaFiltrada.map((item) => <CartaoJogo key={item.id} item={item} onEditar={editar} />)}</div>}
      </section>}

      {!carregando && semData.length > 0 && <section className="retro-sem-data" aria-label="Jogos sem data">
        <strong>{semData.length === 1
          ? '1 jogo finalizado ou dropado está sem data e não aparece em nenhum Wrapped.'
          : `${semData.length} jogos finalizados ou dropados estão sem data e não aparecem em nenhum Wrapped.`}</strong>
        <div className="story-etiquetas">{semData.slice(0, 20).map((item) => <button key={item.id} type="button" onClick={() => editar(item)}>{item.titulo} · {item.plataforma}</button>)}</div>
      </section>}

      <div ref={formularioRef} className="retro-form-area">
        {mensagem && <div className="feedback sucesso page-feedback" role="status">{mensagem}</div>}
        <FormularioRetrospectiva itens={itens} emEdicao={emEdicao} anoSugerido={ano} onSalvo={aoSalvar} onCancelar={() => setEmEdicao(null)} />
      </div>
    </main>
  );
}
