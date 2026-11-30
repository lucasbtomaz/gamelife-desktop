import { useCallback, useEffect, useState } from 'react';
import {
  cadastrarContaSteam,
  criarJogoDaPendenciaSteam,
  ignorarPendenciaSteam,
  listarPendenciasSteam,
  obterConfiguracaoSteam,
  removerChaveSteam,
  removerContaSteam,
  salvarChaveSteam,
  sincronizarSteam,
  vincularPendenciaSteam
} from '../api/steam.js';

const formatarData = (valor) => valor
  ? new Date(valor).toLocaleString('pt-BR', { dateStyle: 'short', timeStyle: 'short' })
  : 'nunca';

function ResumoSincronizacao({ resultado }) {
  const itens = [
    ['Fichas novas', resultado.jogosCriados],
    ['Vínculos automáticos', resultado.vinculosAutomaticos],
    ['Posses adicionadas', resultado.possesCriadas],
    ['Desejos adicionados', resultado.desejosAdicionados],
    ['Jogos com conquistas lidas', resultado.conquistasLidas],
    ['Novos 100%', resultado.jogosCompletados],
    ['Para revisar', resultado.pendenciasCriadas]
  ];

  return <div className="steam-resumo" role="status" aria-label="Resultado da sincronização">
    <ul>
      {itens.map(([rotulo, valor]) => <li key={rotulo}><strong>{valor}</strong> {rotulo}</li>)}
    </ul>
    {resultado.contas.map((conta) => <p key={conta.contaId} className={conta.erro ? 'steam-conta-erro' : undefined}>
      <strong>{conta.apelido}:</strong> {conta.erro ?? `${conta.jogosNaBiblioteca} jogos, ${conta.desejosNaSteam} na lista de desejos`}
    </p>)}
    {resultado.falhas > 0 && <p>{resultado.falhas} consultas falharam e serão tentadas de novo na próxima sincronização.</p>}
  </div>;
}

function Pendencia({ pendencia, jogos, onResolvida }) {
  const [jogoId, setJogoId] = useState(pendencia.jogoSugeridoId ? String(pendencia.jogoSugeridoId) : '');
  const [ocupado, setOcupado] = useState(false);
  const [erro, setErro] = useState('');

  const executar = async (acao) => {
    setOcupado(true);
    setErro('');
    try {
      await acao();
      onResolvida(pendencia.id);
    } catch (falha) {
      setErro(falha.message);
      setOcupado(false);
    }
  };

  return <li className="steam-pendencia" aria-label={pendencia.nomeSteam}>
    <div>
      <strong>{pendencia.nomeSteam}</strong>
      <small>{pendencia.origem === 'ListaDesejos' ? 'Lista de desejos' : 'Biblioteca'} · AppID {pendencia.appId}</small>
    </div>
    <label>
      Mesmo jogo que
      <select value={jogoId} disabled={ocupado} onChange={(evento) => setJogoId(evento.target.value)}>
        <option value="">Escolha uma ficha</option>
        {jogos.map((jogo) => <option key={jogo.id} value={jogo.id}>{jogo.titulo}</option>)}
      </select>
    </label>
    <div className="steam-pendencia-acoes">
      <button type="button" className="btn-primary btn-compact" disabled={ocupado || !jogoId}
        onClick={() => executar(() => vincularPendenciaSteam(pendencia.id, Number(jogoId)))}>Vincular</button>
      <button type="button" className="btn-ghost btn-compact" disabled={ocupado}
        onClick={() => executar(() => criarJogoDaPendenciaSteam(pendencia.id))}>Criar ficha nova</button>
      <button type="button" className="btn-ghost btn-compact" disabled={ocupado}
        onClick={() => executar(() => ignorarPendenciaSteam(pendencia.id))}>Ignorar</button>
    </div>
    {erro && <p role="alert">{erro}</p>}
  </li>;
}

export default function SteamIntegracao() {
  const [configuracao, setConfiguracao] = useState(null);
  const [pendencias, setPendencias] = useState([]);
  const [jogos, setJogos] = useState([]);
  const [chave, setChave] = useState('');
  const [perfil, setPerfil] = useState('');
  const [apelido, setApelido] = useState('');
  const [ocupado, setOcupado] = useState(false);
  const [sincronizando, setSincronizando] = useState(false);
  const [resultado, setResultado] = useState(null);
  const [mensagem, setMensagem] = useState(null);

  const recarregar = useCallback(async () => {
    const [dados, abertas] = await Promise.all([obterConfiguracaoSteam(), listarPendenciasSteam()]);
    if (!Array.isArray(dados?.contas)) throw new Error('Não foi possível carregar a integração com a Steam.');
    const listaPendencias = Array.isArray(abertas) ? abertas : [];
    setConfiguracao(dados);
    setPendencias(listaPendencias);
    if (listaPendencias.length > 0) {
      const resposta = await fetch('/api/jogos');
      const lista = resposta.ok ? await resposta.json().catch(() => []) : [];
      setJogos((Array.isArray(lista) ? lista : [])
        .filter((jogo) => typeof jogo?.titulo === 'string')
        .sort((a, b) => a.titulo.localeCompare(b.titulo, 'pt-BR')));
    }
  }, []);

  useEffect(() => {
    recarregar().catch((falha) => setMensagem({ tipo: 'erro', texto: falha.message }));
  }, [recarregar]);

  const agir = async (acao, sucesso) => {
    setOcupado(true);
    setMensagem(null);
    try {
      await acao();
      await recarregar();
      if (sucesso) setMensagem({ tipo: 'sucesso', texto: sucesso });
    } catch (falha) {
      setMensagem({ tipo: 'erro', texto: falha.message });
    } finally {
      setOcupado(false);
    }
  };

  const salvarChave = (evento) => {
    evento.preventDefault();
    agir(async () => {
      await salvarChaveSteam(chave.trim());
      setChave('');
    }, 'Chave salva com segurança neste computador.');
  };

  const adicionarConta = (evento) => {
    evento.preventDefault();
    agir(async () => {
      await cadastrarContaSteam(perfil.trim(), apelido.trim());
      setPerfil('');
      setApelido('');
    }, 'Conta adicionada.');
  };

  const sincronizar = async () => {
    setSincronizando(true);
    setMensagem(null);
    setResultado(null);
    try {
      setResultado(await sincronizarSteam());
      await recarregar();
    } catch (falha) {
      setMensagem({ tipo: 'erro', texto: falha.message });
    } finally {
      setSincronizando(false);
    }
  };

  const resolvida = async (id) => {
    setPendencias((atuais) => atuais.filter((item) => item.id !== id));
    await recarregar().catch(() => {});
  };

  if (!configuracao) {
    return <section className="panel-card steam-integracao" aria-labelledby="steam-titulo">
      <h2 id="steam-titulo">Steam</h2>
      {mensagem ? <p role="alert">{mensagem.texto}</p> : <p role="status">Carregando integração…</p>}
    </section>;
  }

  const podeSincronizar = configuracao.chaveConfigurada && configuracao.contas.length > 0;

  return <section className="panel-card steam-integracao" aria-labelledby="steam-titulo">
    <h2 id="steam-titulo">Steam</h2>
    <p className="steam-ajuda">Importa biblioteca, tempo de jogo, conquistas e lista de desejos. Nas contas, o perfil, os
      "Detalhes de jogo" e a lista de desejos precisam estar públicos.</p>

    <form className="steam-linha" onSubmit={salvarChave} aria-label="Chave da Steam Web API">
      <label htmlFor="steam-chave">Chave da Web API {configuracao.chaveConfigurada && <span className="steam-ok">configurada</span>}</label>
      <input id="steam-chave" type="password" autoComplete="off" value={chave}
        placeholder={configuracao.chaveConfigurada ? 'Digite para trocar a chave' : '32 caracteres'}
        onChange={(evento) => setChave(evento.target.value)} disabled={ocupado} />
      <button className="btn-ghost btn-compact" type="submit" disabled={ocupado || chave.trim().length === 0}>Salvar chave</button>
      {configuracao.chaveConfigurada && <button className="btn-ghost btn-compact" type="button" disabled={ocupado}
        onClick={() => agir(removerChaveSteam, 'Chave removida.')}>Remover chave</button>}
    </form>

    <h3>Contas</h3>
    {configuracao.contas.length === 0 && <p>Nenhuma conta cadastrada.</p>}
    <ul className="steam-contas">
      {configuracao.contas.map((conta) => <li key={conta.id} aria-label={conta.apelido}>
        <div>
          <strong>{conta.apelido}</strong>
          <small>{conta.jogosNaBiblioteca} jogos · última sincronização: {formatarData(conta.ultimaSincronizacao)}</small>
        </div>
        <button type="button" className="btn-ghost btn-compact" disabled={ocupado}
          onClick={() => agir(() => removerContaSteam(conta.id), 'Conta removida. As fichas continuam na biblioteca.')}>Remover</button>
      </li>)}
    </ul>

    <form className="steam-linha" onSubmit={adicionarConta} aria-label="Adicionar conta Steam">
      <label htmlFor="steam-perfil">SteamID64 ou URL do perfil</label>
      <input id="steam-perfil" value={perfil} onChange={(evento) => setPerfil(evento.target.value)} disabled={ocupado}
        placeholder="https://steamcommunity.com/id/..." />
      <label htmlFor="steam-apelido">Apelido (opcional)</label>
      <input id="steam-apelido" value={apelido} maxLength={50} onChange={(evento) => setApelido(evento.target.value)} disabled={ocupado} />
      <button className="btn-ghost btn-compact" type="submit" disabled={ocupado || perfil.trim().length === 0}>Adicionar conta</button>
    </form>

    <div className="steam-sincronizar">
      <button type="button" className="btn-primary" onClick={sincronizar} disabled={!podeSincronizar || sincronizando || ocupado}>
        {sincronizando ? 'Sincronizando… pode levar alguns minutos' : 'Sincronizar agora'}
      </button>
      {!podeSincronizar && <small>Cadastre a chave e ao menos uma conta para sincronizar.</small>}
    </div>

    {mensagem && <div className={`feedback ${mensagem.tipo}`} role={mensagem.tipo === 'erro' ? 'alert' : 'status'}>{mensagem.texto}</div>}
    {resultado && <ResumoSincronizacao resultado={resultado} />}

    {pendencias.length > 0 && <>
      <h3>Para revisar ({pendencias.length})</h3>
      <p className="steam-ajuda">Estes jogos da Steam parecem com fichas que você já tem. Confirme para não duplicar.</p>
      <ul className="steam-pendencias">
        {pendencias.map((pendencia) => <Pendencia key={pendencia.id} pendencia={pendencia} jogos={jogos} onResolvida={resolvida} />)}
      </ul>
    </>}
  </section>;
}
