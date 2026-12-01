import { useEffect, useMemo, useState } from 'react';
import {
  adicionarPreco,
  atualizarDesejo,
  criarDesejo,
  excluirDesejo,
  listarCanais,
  listarDesejos
} from '../api/wishlist.js';
import {
  excluirAssinatura,
  formatarBadgeAssinatura,
  formatarDataAssinatura,
  salvarAssinatura
} from '../api/assinaturas.js';
import AssinaturaModal from '../components/AssinaturaModal.jsx';
import PriceHistoryChart from '../components/PriceHistoryChart.jsx';
import {
  aplicarFiltroDesejos,
  contarFiltrosDesejos,
  filtrarDesejos,
  FILTROS_DESEJOS,
  formatarOrigens,
  obterOrigensMenores,
  ORDENACOES_DESEJOS,
  ordenarDesejos
} from '../utils/wishlist.js';

const moeda = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' });
const valor = (numero) => numero == null ? 'Sem preço' : moeda.format(numero);

const rotulosSinalizacao = {
  'desconto-80': '80% ou mais de desconto',
  'menor-historico': 'Menor preço histórico',
  'abaixo-20': 'Abaixo de R$ 20',
  'abaixo-50': 'Abaixo de R$ 50'
};

const calcularDesconto = (preco) => {
  const atual = Number(preco.precoAtual);
  const cheio = Number(preco.precoCheio);
  if (!Number.isFinite(atual) || !Number.isFinite(cheio) || cheio <= 0 || atual >= cheio) return null;
  return (1 - (atual / cheio)) * 100;
};

export const classificarCotacao = (preco) => {
  if (!preco.disponivel) return [];
  const sinalizacoes = [];
  const desconto = calcularDesconto(preco);
  const atual = Number(preco.precoAtual);
  if (desconto >= 80) sinalizacoes.push('desconto-80');
  if (preco.menorPrecoHistorico != null && atual === Number(preco.menorPrecoHistorico)) sinalizacoes.push('menor-historico');
  if (atual < 20) sinalizacoes.push('abaixo-20');
  else if (atual < 50) sinalizacoes.push('abaixo-50');
  return sinalizacoes;
};

const TAMANHO_PAGINA = 30;

const situacaoClasse = (situacao) =>
  situacao === 'Disponível'
    ? 'sub-disponivel'
    : situacao === 'Encerrado'
      ? 'sub-encerrado'
      : 'sub-anunciado';

export default function WishlistScreen() {
  const [itens, setItens] = useState([]);
  const [carregando, setCarregando] = useState(true);
  const [erro, setErro] = useState('');
  const [form, setForm] = useState({ titulo: '', observacao: '' });
  const [precos, setPrecos] = useState({});
  const [edicoes, setEdicoes] = useState({});
  const [canais, setCanais] = useState([]);
  const [abertos, setAbertos] = useState({});
  const [modalAssinatura, setModalAssinatura] = useState(null);
  const [salvandoAssinatura, setSalvandoAssinatura] = useState(false);
  const [busca, setBusca] = useState('');
  const [filtro, setFiltro] = useState('todos');
  const [ordem, setOrdem] = useState('nome');
  const [limite, setLimite] = useState(TAMANHO_PAGINA);
  const [notasAbertas, setNotasAbertas] = useState({});

  useEffect(() => {
    listarDesejos()
      .then(setItens)
      .catch(() => setErro('Não foi possível carregar a Lista de Desejos.'))
      .finally(() => setCarregando(false));
  }, []);

  useEffect(() => {
    listarCanais()
      .then(setCanais)
      .catch(() => {});
  }, []);

  const adicionar = async (evento) => {
    evento.preventDefault();
    setErro('');
    try {
      const item = await criarDesejo({
        titulo: form.titulo.trim(),
        precoDesejado: null,
        observacao: form.observacao.trim() || null
      });
      setItens((atuais) => [...atuais, item].sort((a, b) => a.titulo.localeCompare(b.titulo, 'pt-BR')));
      setForm({ titulo: '', observacao: '' });
    } catch (e) {
      setErro(e.message);
    }
  };

  const salvarPreco = async (evento, item) => {
    evento.preventDefault();
    setErro('');
    const atual = precos[item.id] || {};
    try {
      const atualizado = await adicionarPreco(item.id, {
        nomeCanal: atual.loja?.trim(),
        precoAtual: Number(atual.preco),
        precoCheio: atual.precoCheio === '' || atual.precoCheio == null ? null : Number(atual.precoCheio),
        disponivel: atual.disponivel ?? true
      });
      setItens((lista) => lista.map((valorItem) => valorItem.id === item.id ? atualizado : valorItem));
      setPrecos((todos) => ({ ...todos, [item.id]: {} }));
    } catch {
      setErro('Não foi possível salvar o preço. Tente novamente.');
    }
  };

  const remover = async (item) => {
    if (!window.confirm(`Excluir ${item.titulo} da Lista de Desejos?`)) return;
    try {
      await excluirDesejo(item.id);
      setItens((atuais) => atuais.filter((valorItem) => valorItem.id !== item.id));
    } catch (e) {
      setErro(e.message);
    }
  };

  const salvarDetalhes = async (evento, item) => {
    evento.preventDefault();
    setErro('');
    const edicao = edicoes[item.id] || { observacao: item.observacao ?? '' };
    try {
      const atualizado = await atualizarDesejo(item.id, {
        precoDesejado: item.precoDesejado ?? null,
        observacao: edicao.observacao?.trim() || null
      });
      setItens((lista) => lista.map((valorItem) => valorItem.id === item.id ? atualizado : valorItem));
      setNotasAbertas((abertas) => ({ ...abertas, [item.id]: false }));
    } catch {
      setErro('Não foi possível atualizar os detalhes do desejo.');
    }
  };

  const confirmarAssinatura = async (dados) => {
    if (!modalAssinatura) return;
    setSalvandoAssinatura(true);
    try {
      const salva = await salvarAssinatura({
        jogoId: modalAssinatura.item.jogoId,
        titulo: modalAssinatura.item.titulo,
        ...dados
      });
      setItens((atuais) => atuais.map((desejo) => {
        if (desejo.id !== modalAssinatura.item.id) return desejo;
        const existentes = (desejo.assinaturas ?? []).filter(
          (item) => item.id !== salva.id && item.servico !== salva.servico
        );
        const atualizadas = [...existentes, salva].sort((a, b) => a.servico.localeCompare(b.servico, 'pt-BR'));
        return { ...desejo, assinaturas: atualizadas };
      }));
      setModalAssinatura(null);
    } finally {
      setSalvandoAssinatura(false);
    }
  };

  const removerAssinatura = async (desejo, assinatura) => {
    setErro('');
    try {
      await excluirAssinatura(assinatura.id);
      setItens((atuais) => atuais.map((item) => item.id !== desejo.id
        ? item
        : { ...item, assinaturas: (item.assinaturas ?? []).filter((entry) => entry.id !== assinatura.id) }));
    } catch (e) {
      setErro(e.message || 'Não foi possível remover a assinatura.');
    }
  };

  const possuidos = itens.filter((item) => item.jaTenho).length;
  const itensBuscados = useMemo(() => filtrarDesejos(itens, busca), [itens, busca]);
  const contagens = useMemo(() => contarFiltrosDesejos(itensBuscados), [itensBuscados]);
  const itensFiltrados = useMemo(
    () => ordenarDesejos(aplicarFiltroDesejos(itensBuscados, filtro), ordem),
    [itensBuscados, filtro, ordem]);
  const itensVisiveis = itensFiltrados.slice(0, limite);

  useEffect(() => setLimite(TAMANHO_PAGINA), [busca, filtro, ordem]);

  const escolherFiltro = (chave) => setFiltro((atual) => atual === chave && chave !== 'todos' ? 'todos' : chave);
  const editarNota = (item, aberta) => {
    setNotasAbertas((abertas) => ({ ...abertas, [item.id]: aberta }));
    if (aberta) setEdicoes((todas) => ({ ...todas, [item.id]: { observacao: item.observacao ?? '' } }));
  };

  return <main id="lista-desejos">
    <header className="page-header">
      <div>
        <span className="eyebrow">BACKLOG DE JOGOS</span>
        <h1>Lista de Desejos</h1>
        <p>Registre por que quer jogar e acompanhe manualmente os preços.</p>
      </div>
      <div className="wishlist-summary">
        <button type="button" className={filtro === 'todos' ? 'is-active' : ''} aria-label={`Mostrar todos os ${itens.length} desejos`} onClick={() => setFiltro('todos')}><strong>{itens.length}</strong> desejos</button>
        <button type="button" className={filtro === 'ja-tenho' ? 'is-active' : ''} aria-label={`Mostrar os ${possuidos} jogos que já tenho`} onClick={() => escolherFiltro('ja-tenho')}><strong>{possuidos}</strong> já tenho</button>
      </div>
    </header>
    {erro && <div className="feedback erro page-feedback" role="alert">{erro}</div>}
    <section className="wishlist-layout">
      <form className="form-card wishlist-form" onSubmit={adicionar}>
        <h2>Adicionar jogo</h2>
        <label htmlFor="desejo-titulo">Nome do jogo desejado</label>
        <input id="desejo-titulo" required maxLength="200" value={form.titulo} onChange={(e) => setForm({ ...form, titulo: e.target.value })} />
        <label htmlFor="desejo-observacao">Por que ou quando quero jogar</label>
        <textarea id="desejo-observacao" maxLength="1000" value={form.observacao} onChange={(e) => setForm({ ...form, observacao: e.target.value })} />
        <button className="btn-primary" type="submit">Adicionar desejo</button>
      </form>
      <section className="wishlist-cards">
        {!carregando && itens.length > 0 && <div className="wishlist-search">
          <div className="wishlist-search-row">
            <div className="wishlist-search-field">
              <label htmlFor="busca-desejos">Buscar por jogo ou loja</label>
              <input id="busca-desejos" type="search" placeholder="Digite o nome do jogo ou da loja" value={busca} onChange={(evento) => setBusca(evento.target.value)} />
            </div>
            <div className="wishlist-sort-field">
              <label htmlFor="ordem-desejos">Ordenar por</label>
              <select id="ordem-desejos" value={ordem} onChange={(evento) => setOrdem(evento.target.value)}>
                {Object.entries(ORDENACOES_DESEJOS).map(([chave, rotulo]) => <option key={chave} value={chave}>{rotulo}</option>)}
              </select>
            </div>
          </div>
          <div className="wishlist-filters" role="group" aria-label="Filtrar desejos">
            {Object.entries(FILTROS_DESEJOS).map(([chave, { rotulo }]) => <button
              type="button"
              key={chave}
              className={`filter-chip ${filtro === chave ? 'is-active' : ''}`}
              aria-pressed={filtro === chave}
              aria-label={`${rotulo} (${contagens[chave]})`}
              onClick={() => escolherFiltro(chave)}
            >{rotulo}<b aria-hidden="true">{contagens[chave]}</b></button>)}
            <span className="wishlist-count">{itensFiltrados.length} de {itens.length}</span>
          </div>
        </div>}
        {carregando ? <div className="panel-card wishlist-empty">Carregando desejos...</div> : itens.length === 0 ? <div className="panel-card wishlist-empty"><h2>Nenhum jogo na lista</h2><p>Adicione o primeiro jogo usando o formulário.</p></div> : itensFiltrados.length === 0 ? <div className="panel-card wishlist-empty"><h2>Nenhum desejo encontrado</h2><p>Tente buscar por outro jogo, outra loja ou trocar o filtro.</p></div> : itensVisiveis.map((item) => {
          const cotacao = precos[item.id] || {};
          const assinaturas = item.assinaturas ?? [];
          const origens = obterOrigensMenores(item);
          const editandoNota = Boolean(notasAbertas[item.id]);
          return <article className={`wishlist-card ${item.jaTenho ? 'is-owned' : ''}`} key={item.id}>
            <div className="wishlist-card-head">
              <div className="wishlist-card-title">
                <h2>{item.titulo}</h2>
                {item.jaTenho && <span className="owned-badge">Já tenho</span>}
              </div>
              <div className="wishlist-card-actions">
                <button
                  type="button"
                  className="btn-ghost btn-compact"
                  aria-label={`Adicionar assinatura para ${item.titulo}`}
                  onClick={() => setModalAssinatura({ item, assinatura: null })}
                >
                  Adicionar assinatura
                </button>
                <button className="danger-link" type="button" onClick={() => remover(item)}>Excluir</button>
              </div>
            </div>

            {assinaturas.length > 0 && (
              <div className="subscription-badges" aria-label={`Assinaturas de ${item.titulo}`}>
                {assinaturas.map((assinatura) => {
                  const dataDisp = formatarDataAssinatura(assinatura.dataDisponibilidade);
                  const dataEnc = formatarDataAssinatura(assinatura.dataEncerramento);
                  const tituloDatas = [
                    dataDisp ? `Entrada: ${dataDisp}` : null,
                    dataEnc ? `Encerramento: ${dataEnc}` : null
                  ].filter(Boolean).join(' · ');

                  return (
                    <span
                      key={assinatura.id ?? assinatura.servico}
                      className={`subscription-badge ${situacaoClasse(assinatura.situacao)}`}
                      title={tituloDatas || undefined}
                    >
                      <span className="subscription-badge-label">{formatarBadgeAssinatura(assinatura)}</span>
                      <button
                        type="button"
                        className="badge-icon-btn"
                        aria-label={`Editar assinatura ${assinatura.servico} de ${item.titulo}`}
                        onClick={() => setModalAssinatura({ item, assinatura })}
                      >
                        Editar
                      </button>
                      <button
                        type="button"
                        className="badge-icon-btn danger"
                        aria-label={`Remover assinatura ${assinatura.servico} de ${item.titulo}`}
                        onClick={() => removerAssinatura(item, assinatura)}
                      >
                        Remover
                      </button>
                    </span>
                  );
                })}
              </div>
            )}

            {editandoNota ? <form className="wish-edit-form" onSubmit={(e) => salvarDetalhes(e, item)}>
              <input aria-label={`Editar observação de ${item.titulo}`} placeholder="Por que ou quando jogar" autoFocus value={edicoes[item.id]?.observacao ?? item.observacao ?? ''} onChange={(e) => setEdicoes({ ...edicoes, [item.id]: { observacao: e.target.value } })} />
              <button className="btn-primary btn-compact" type="submit">Atualizar detalhes</button>
              <button className="btn-ghost btn-compact" type="button" onClick={() => editarNota(item, false)}>Cancelar</button>
            </form> : <div className="wishlist-note-row">
              {item.observacao ? <p className="wishlist-note">{item.observacao}</p> : <p className="wishlist-note is-empty">Sem anotação.</p>}
              <button className="btn-ghost btn-compact" type="button" aria-label={`Editar anotação de ${item.titulo}`} onClick={() => editarNota(item, true)}>{item.observacao ? 'Editar nota' : 'Adicionar nota'}</button>
            </div>}

            <div className="price-stats"><span>Menor atual<strong>{valor(item.menorPrecoAtual)}</strong>{origens.atual.length > 0 && <small className="price-origin" aria-label="Loja do menor atual" title={origens.atual.join(', ')}>{formatarOrigens(origens.atual)}</small>}</span><span>Menor histórico<strong>{valor(item.menorPrecoHistorico)}</strong>{origens.historico.length > 0 && <small className="price-origin" aria-label="Loja do menor histórico" title={origens.historico.join(', ')}>{formatarOrigens(origens.historico)}</small>}</span></div>
            <div className="store-prices">{item.precosAtuais?.length ? item.precosAtuais.map((preco) => {
              const desconto = calcularDesconto(preco);
              const sinalizacoes = classificarCotacao(preco);
              return <div className={`store-price-row ${preco.disponivel ? '' : 'is-unavailable'}`} role="group" aria-label={`Cotação ${preco.canalNome}`} key={preco.canalId}>
                <div className="store-price-main">
                  <b>{preco.canalNome}</b>
                  <span className="store-price-values">
                    <strong>{preco.disponivel ? valor(preco.precoAtual) : 'Indisponível'}</strong>
                    {preco.precoCheio != null && Number(preco.precoCheio) !== Number(preco.precoAtual) && <del>{valor(preco.precoCheio)}</del>}
                    {preco.disponivel && desconto != null && <span className="discount-value">{Math.round(desconto)}% de desconto</span>}
                  </span>
                </div>
                {sinalizacoes.length > 0 && <div className="deal-badges">
                  {sinalizacoes.map((sinalizacao) => <span className={`deal-badge deal-badge--${sinalizacao}`} key={sinalizacao}>{rotulosSinalizacao[sinalizacao]}</span>)}
                </div>}
              </div>;
            }) : <p className="store-prices-empty">Nenhum preço informado.</p>}</div>
            <div className="wishlist-card-footer">
              <span className="wishlist-footer-title">Registrar cotação</span>
              <form className="price-form" onSubmit={(e) => salvarPreco(e, item)}>
                <input aria-label={`Loja de ${item.titulo}`} list="canais-preco" required placeholder="Loja, ex.: STEAM" value={cotacao.loja || ''} onChange={(e) => setPrecos({ ...precos, [item.id]: { ...cotacao, loja: e.target.value } })} />
                <input aria-label={`Preço atual de ${item.titulo}`} required type="number" min="0" step="0.01" placeholder="Preço atual" value={cotacao.preco || ''} onChange={(e) => setPrecos({ ...precos, [item.id]: { ...cotacao, preco: e.target.value } })} />
                <input aria-label={`Preço cheio de ${item.titulo}`} type="number" min="0" step="0.01" placeholder="Preço cheio" value={cotacao.precoCheio || ''} onChange={(e) => setPrecos({ ...precos, [item.id]: { ...cotacao, precoCheio: e.target.value } })} />
                <label className="availability"><input aria-label={`Disponível em ${item.titulo}`} type="checkbox" checked={cotacao.disponivel ?? true} onChange={(e) => setPrecos({ ...precos, [item.id]: { ...cotacao, disponivel: e.target.checked } })} /> Disponível</label>
                <button className="btn-primary btn-compact" type="submit" aria-label={`Salvar preço de ${item.titulo}`}>Salvar preço</button>
              </form>
              <button className="btn-ghost btn-compact history-toggle" type="button" onClick={() => setAbertos({ ...abertos, [item.id]: !abertos[item.id] })}>{abertos[item.id] ? 'Ocultar histórico' : `Ver histórico (${item.historicoPrecos?.length || 0})`}</button>
            </div>
            {abertos[item.id] && <PriceHistoryChart registros={item.historicoPrecos} tituloJogo={item.titulo} />}
          </article>;
        })}
        {!carregando && itensFiltrados.length > itensVisiveis.length && <button type="button" className="btn-ghost wishlist-more" onClick={() => setLimite((atual) => atual + TAMANHO_PAGINA)}>
          Mostrar mais ({itensFiltrados.length - itensVisiveis.length} restantes)
        </button>}
      </section>
      <datalist id="canais-preco">{canais.map((canal) => <option key={canal.id} value={canal.nome} />)}</datalist>
    </section>

    {modalAssinatura && (
      <AssinaturaModal
        tituloJogo={modalAssinatura.item.titulo}
        assinaturaInicial={modalAssinatura.assinatura}
        salvando={salvandoAssinatura}
        onSalvar={confirmarAssinatura}
        onFechar={() => setModalAssinatura(null)}
      />
    )}
  </main>;
}
