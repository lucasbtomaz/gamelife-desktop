import { useCallback, useEffect, useMemo, useState } from 'react';
import ArteJogo from './ArteJogo.jsx';
import CapaJogo from './CapaJogo.jsx';
import { MESES, MESES_CURTOS, variacao } from '../utils/retrospectiva.js';

const fmt = (valor) => Number(valor || 0).toLocaleString('pt-BR', { maximumFractionDigits: 1 });

function IconeConsole({ nome }) {
  const texto = nome.toUpperCase();
  if (texto.includes('SWITCH') || texto.includes('NINTENDO')) {
    return <svg viewBox="0 0 120 70" aria-hidden="true" className="icone-console"><rect x="4" y="10" width="22" height="50" rx="10" fill="#5f74b8" /><rect x="94" y="10" width="22" height="50" rx="10" fill="#ffc83d" /><rect x="28" y="8" width="64" height="54" rx="4" fill="#1b2a5c" /><rect x="33" y="13" width="54" height="44" rx="2" fill="#0a1330" /></svg>;
  }
  if (texto.includes('STEAM') || texto === 'PC' || texto.includes('EPIC') || texto.includes('GOG')) {
    return <svg viewBox="0 0 120 70" aria-hidden="true" className="icone-console"><rect x="14" y="4" width="70" height="46" rx="4" fill="#1b2a5c" stroke="#a3b2dc" strokeWidth="3" /><rect x="40" y="52" width="18" height="8" fill="#a3b2dc" /><rect x="30" y="60" width="38" height="5" rx="2" fill="#a3b2dc" /><rect x="90" y="8" width="22" height="58" rx="3" fill="#0a1330" stroke="#a3b2dc" strokeWidth="3" /><circle cx="101" cy="20" r="3" fill="#ffc83d" /></svg>;
  }
  return <svg viewBox="0 0 120 70" aria-hidden="true" className="icone-console"><rect x="10" y="6" width="44" height="56" rx="3" fill="#1b2a5c" /><rect x="58" y="2" width="52" height="64" rx="3" fill="#1b2a5c" /><rect x="58" y="2" width="4" height="64" fill="#5f74b8" opacity="0.7" /><path d="M72 52c-4 0-7 3-7 6s2 4 5 4c2 0 4-1 6-3h14c2 2 4 3 6 3 3 0 5-1 5-4s-3-6-7-6z" fill="#1b2a5c" stroke="#a3b2dc" strokeWidth="1.5" /></svg>;
}

function Slide({ tema, arte, children }) {
  return <div className={`wrapped-story-slide tema-${tema}`}>
    <ArteJogo key={arte ?? 'sem-arte'} appIdSteam={arte} className="story-arte" />
    {children}
  </div>;
}

function montarSlides(w, nomeJogador) {
  const slides = [];
  const vazio = w.totalJogos === 0;

  slides.push({ id: 'intro', render: () => <Slide tema="intro" arte={w.maisJogado?.appIdSteam}>
    <h2 className="story-titulo-gigante">Seu Ano no Mundo dos Games</h2>
    <p className="story-texto">{nomeJogador ? `${nomeJogador}, ` : ''}{vazio
      ? 'ainda não há jogos registrados neste ano. Adicione abaixo o que você zerou, dropou ou jogou.'
      : `bora relembrar tudo o que rolou em ${w.ano}?`}</p>
    {!vazio && <div className="story-chips">
      <span>{w.totalJogos} jogos</span><span>{fmt(w.horasTotais)}h</span><span>{w.fechados.length} fechados</span>
    </div>}
  </Slide> });

  if (vazio) return slides;

  slides.push({ id: 'horas', render: () => <Slide tema="horas" arte={w.maisJogados[1]?.appIdSteam ?? w.maisJogado?.appIdSteam}>
    <p className="story-texto">Você registrou</p>
    <strong className="story-numero">{fmt(w.horasTotais)}<small>h</small></strong>
    <p className="story-texto">de jogo em {w.ano}. Isso dá <b>{fmt(w.dias)} dias</b> seguidos, ou uns <b>{w.filmes} filmes</b> no sofá.</p>
    {w.anterior && <p className="story-rodape">{variacao(w.horasTotais, w.anterior.horas)}</p>}
  </Slide> });

  if (w.maisJogado) {
    slides.push({ id: 'destaque', render: () => <Slide tema="destaque" arte={w.maisJogado.appIdSteam}>
      <div className="story-destaque">
        <CapaJogo titulo={w.maisJogado.titulo} appIdSteam={w.maisJogado.appIdSteam} plataforma={w.maisJogado.plataforma} className="capa-destaque" />
        <div className="balao-confira">
          <span className="balao-robo" aria-hidden="true">●●</span>
          <strong>CONFIRA</strong>
          <p>O jogo que você jogou mais que qualquer outro em {w.ano} é <b>{w.maisJogado.titulo}</b>. Um sucesso absoluto!</p>
          <small>{fmt(w.maisJogado.tempoEmHoras)} horas · {w.maisJogado.plataforma}</small>
        </div>
      </div>
    </Slide> });
  }

  if (w.maisJogados.length > 1) {
    const maximo = Number(w.maisJogados[0].tempoEmHoras) || 1;
    slides.push({ id: 'top', render: () => <Slide tema="top">
      <h2 className="story-titulo">Os jogos que dominaram seu ano</h2>
      <ol className="story-top-lista">
        {w.maisJogados.slice(0, 5).map((jogo, indice) => <li key={jogo.id}>
          <span className="top-posicao">{indice + 1}</span>
          <CapaJogo titulo={jogo.titulo} appIdSteam={jogo.appIdSteam} className="capa-mini" />
          <div className="top-info">
            <strong>{jogo.titulo}</strong>
            <span className="top-barra"><i style={{ width: `${Math.max(6, (Number(jogo.tempoEmHoras) / maximo) * 100)}%` }} /></span>
          </div>
          <span className="top-horas">{fmt(jogo.tempoEmHoras)}h</span>
        </li>)}
      </ol>
    </Slide> });
  }

  if (w.plataformas.length > 0) {
    slides.push({ id: 'plataformas', render: () => <Slide tema="plataformas">
      <div className="story-plataformas">
        {w.plataformas.slice(0, 3).map((plataforma) => <article key={plataforma.nome} className="cartao-plataforma">
          <h3>{plataforma.nome.toUpperCase()}</h3>
          <IconeConsole nome={plataforma.nome} />
          <dl>
            <div><dt>⏱ Horas jogadas</dt><dd>{fmt(plataforma.horas)}</dd></div>
            <div><dt>🏁 Jogos fechados</dt><dd>{plataforma.fechados}</dd></div>
            <div><dt>🎮 Títulos jogados</dt><dd>{plataforma.titulos}</dd></div>
          </dl>
        </article>)}
      </div>
    </Slide> });
  }

  if (w.mesMaisAtivo !== null) {
    const maximo = Math.max(...w.meses, 1);
    slides.push({ id: 'meses', render: () => <Slide tema="meses">
      <h2 className="story-titulo">{MESES[w.mesMaisAtivo]} foi o seu mês mais intenso</h2>
      <div className="story-meses" role="img" aria-label="Jogos movimentados por mês">
        {w.meses.map((valor, indice) => <div key={MESES_CURTOS[indice]} className={indice === w.mesMaisAtivo ? 'mes-ativo' : undefined}>
          <span className="mes-barra" style={{ height: `${Math.max(4, (valor / maximo) * 100)}%` }}><em>{valor || ''}</em></span>
          <small>{MESES_CURTOS[indice]}</small>
        </div>)}
      </div>
    </Slide> });
  }

  if (w.fechados.length > 0) {
    slides.push({ id: 'fechados', render: () => <Slide tema="fechados">
      <h2 className="story-titulo">Jogos Fechados {w.ano}</h2>
      <p className="story-legenda">{w.fechados.length} {w.fechados.length === 1 ? 'jogo zerado' : 'jogos zerados'}{w.completos.length > 0 ? `, ${w.completos.length} deles no 100%` : ''}{w.anterior ? ` · ${variacao(w.fechados.length, w.anterior.fechados)}` : ''}</p>
      <div className="story-grade-capas">
        {w.fechados.map((jogo) => <div key={jogo.id} className="grade-capa-item" title={jogo.titulo}>
          <CapaJogo titulo={jogo.titulo} appIdSteam={jogo.appIdSteam} plataforma={jogo.plataforma} />
          {jogo.situacao === 'completo' && <span className="selo-100">100%</span>}
        </div>)}
      </div>
    </Slide> });
  }

  const recordes = [
    w.maisRapido && w.fechados.length > 1 && ['⚡', 'Zerado mais rápido', w.maisRapido.titulo, `${fmt(w.maisRapido.tempoEmHoras)}h`],
    w.maisLongo && w.fechados.length > 1 && ['🏔️', 'Maior maratona', w.maisLongo.titulo, `${fmt(w.maisLongo.tempoEmHoras)}h`],
    w.melhorAvaliado && ['⭐', 'Sua maior nota', w.melhorAvaliado.titulo, `${w.melhorAvaliado.avaliacao}/10`],
    w.notaMedia !== null && ['📝', 'Nota média do ano', `${fmt(w.notaMedia)}/10`, null],
    w.taxaConclusao !== null && ['🎯', 'Taxa de conclusão', `${w.taxaConclusao}%`, 'dos jogos que você decidiu'],
    w.conquistas > 0 && ['🏆', 'Conquistas registradas', fmt(w.conquistas), null]
  ].filter(Boolean);
  if (recordes.length > 0) {
    slides.push({ id: 'recordes', render: () => <Slide tema="recordes">
      <h2 className="story-titulo">Os números que contam a sua história</h2>
      <div className="story-recordes">
        {recordes.map(([icone, rotulo, valor, detalhe]) => <div key={rotulo} className="recorde">
          <span className="recorde-icone" aria-hidden="true">{icone}</span>
          <span className="recorde-rotulo">{rotulo}</span>
          <strong>{valor}</strong>
          {detalhe && <small>{detalhe}</small>}
        </div>)}
      </div>
    </Slide> });
  }

  if (w.dropados.length > 0 || w.jogando.length > 0) {
    slides.push({ id: 'caminho', render: () => <Slide tema="caminho">
      {w.dropados.length > 0 && <>
        <h2 className="story-titulo">Ficaram pelo caminho 💀</h2>
        <div className="story-etiquetas">{w.dropados.map((jogo) => <span key={jogo.id}>{jogo.titulo}</span>)}</div>
      </>}
      {w.jogando.length > 0 && <>
        <h2 className="story-titulo">Seguem na sua tela 🎮</h2>
        <div className="story-etiquetas etiquetas-jogando">{w.jogando.slice(0, 12).map((jogo) => <span key={jogo.id}>{jogo.titulo}</span>)}{w.jogando.length > 12 && <span>+{w.jogando.length - 12}</span>}</div>
      </>}
    </Slide> });
  }

  slides.push({ id: 'persona', render: () => <Slide tema="persona" arte={w.maisJogados[2]?.appIdSteam ?? w.maisJogado?.appIdSteam}>
    <h2 className="story-titulo-gigante">{w.persona.titulo}</h2>
    <p className="story-texto">{w.persona.descricao}</p>
    {w.daSteam > 0 && <p className="story-rodape">{w.daSteam} {w.daSteam === 1 ? 'jogo veio' : 'jogos vieram'} direto da sincronização com a Steam.</p>}
  </Slide> });

  return slides;
}

/** Retrospectiva em formato de stories: avança sozinha, pelas setas ou pelo teclado. */
export default function WrappedStories({ wrapped, nomeJogador }) {
  const slides = useMemo(() => montarSlides(wrapped, nomeJogador), [wrapped, nomeJogador]);
  const [atual, setAtual] = useState(0);
  const [pausado, setPausado] = useState(true);

  useEffect(() => { setAtual(0); setPausado(true); }, [wrapped.ano]);
  const indice = Math.min(atual, slides.length - 1);

  const ir = useCallback((passo) => setAtual((valor) => Math.max(0, Math.min(slides.length - 1, valor + passo))), [slides.length]);

  useEffect(() => {
    if (pausado || indice >= slides.length - 1) return undefined;
    const temporizador = setTimeout(() => ir(1), 6500);
    return () => clearTimeout(temporizador);
  }, [pausado, indice, slides.length, ir]);

  const teclado = (evento) => {
    if (evento.key === 'ArrowRight') ir(1);
    if (evento.key === 'ArrowLeft') ir(-1);
    if (evento.key === ' ') { evento.preventDefault(); setPausado((valor) => !valor); }
  };

  const slide = slides[indice];
  return <section className="wrapped-stories" aria-label={`Wrapped ${wrapped.ano}`} tabIndex={0} onKeyDown={teclado}>
    <div className="stories-progresso" aria-hidden="true">
      {slides.map((item, posicao) => <span key={item.id} className={posicao < indice ? 'visto' : posicao === indice ? `atual${pausado ? '' : ' rodando'}` : undefined} />)}
    </div>
    <div className="stories-palco" key={`${wrapped.ano}-${slide.id}`}>{slide.render()}</div>
    <div className="stories-controles">
      <button type="button" onClick={() => ir(-1)} disabled={indice === 0} aria-label="Slide anterior">‹</button>
      <button type="button" onClick={() => setPausado((valor) => !valor)} className="stories-play">{pausado ? '▶ Reproduzir' : '❚❚ Pausar'}</button>
      <span className="stories-contador">{indice + 1} / {slides.length}</span>
      <button type="button" onClick={() => ir(1)} disabled={indice === slides.length - 1} aria-label="Próximo slide">›</button>
    </div>
  </section>;
}
