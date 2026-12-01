import { useEffect, useMemo, useState } from 'react';
import {
  criarConta,
  excluirConta,
  gerarPreviaConversao,
  listarContas,
  listarMeusDispositivos,
  marcarDispositivo,
  obterCatalogoPlataformas
} from '../api/plataformas.js';

const apelidosPadrao = ['Pessoal', 'Secundária'];
const lista = (valor) => (Array.isArray(valor) ? valor : []);
const normalizarCatalogo = (dados) => ({
  ecossistemas: lista(dados?.ecossistemas),
  lojas: lista(dados?.lojas),
  dispositivos: lista(dados?.dispositivos)
});
const rotulosUso = {
  PosseDigital: 'Jogos digitais',
  MidiaFisica: 'Mídia física',
  Acompanhamento: 'Jogos acompanhados',
  Preco: 'Preços registrados'
};

export default function PlataformasConfig() {
  const [catalogo, setCatalogo] = useState(null);
  const [meus, setMeus] = useState([]);
  const [contas, setContas] = useState([]);
  const [loja, setLoja] = useState('');
  const [apelido, setApelido] = useState('');
  const [previa, setPrevia] = useState(null);
  const [mensagem, setMensagem] = useState(null);
  const [ocupado, setOcupado] = useState(false);

  useEffect(() => {
    Promise.all([obterCatalogoPlataformas(), listarMeusDispositivos(), listarContas()])
      .then(([dadosCatalogo, dadosMeus, dadosContas]) => {
        setCatalogo(normalizarCatalogo(dadosCatalogo));
        setMeus(lista(dadosMeus));
        setContas(lista(dadosContas));
      })
      .catch((erro) => setMensagem({ tipo: 'erro', texto: erro.message }));
  }, []);

  const lojasComConta = useMemo(() => (catalogo?.lojas ?? []).filter((item) => item.permiteConta), [catalogo]);
  const nomeLoja = (codigo) => catalogo?.lojas.find((item) => item.codigo === codigo)?.nome ?? codigo;
  const nomeDispositivo = (codigo) => catalogo?.dispositivos.find((item) => item.codigo === codigo)?.nome ?? codigo;
  const apelidoConta = (id) => contas.find((item) => item.id === id)?.apelido;

  const alternarDispositivo = async (codigo, possuo) => {
    setMensagem(null);
    try {
      setMeus(lista(await marcarDispositivo(codigo, possuo)));
    } catch (erro) {
      setMensagem({ tipo: 'erro', texto: erro.message });
    }
  };

  const adicionar = async (apelidos) => {
    if (!loja) {
      setMensagem({ tipo: 'erro', texto: 'Escolha a loja da conta.' });
      return;
    }
    setMensagem(null);
    setOcupado(true);
    try {
      const existentes = contas.filter((item) => item.lojaCodigo === loja).map((item) => item.apelido.toLocaleLowerCase('pt-BR'));
      const novas = [];
      for (const item of apelidos.filter((valor) => !existentes.includes(valor.trim().toLocaleLowerCase('pt-BR')))) {
        novas.push(await criarConta(loja, item.trim()));
      }
      setContas((atuais) => [...atuais, ...novas]);
      setApelido('');
      if (novas.length > 0) setMensagem({ tipo: 'sucesso', texto: `${novas.length === 1 ? 'Conta adicionada' : 'Contas adicionadas'} em ${nomeLoja(loja)}.` });
    } catch (erro) {
      setMensagem({ tipo: 'erro', texto: erro.message });
    } finally {
      setOcupado(false);
    }
  };

  const remover = async (conta) => {
    if (!window.confirm(`Remover a conta ${conta.apelido} de ${conta.lojaNome}?`)) return;
    try {
      await excluirConta(conta.id);
      setContas((atuais) => atuais.filter((item) => item.id !== conta.id));
    } catch (erro) {
      setMensagem({ tipo: 'erro', texto: erro.message });
    }
  };

  const carregarPrevia = async () => {
    setMensagem(null);
    setOcupado(true);
    try {
      setPrevia(lista(await gerarPreviaConversao()).map((canal) => ({ ...canal, destinos: lista(canal.destinos) })));
    } catch (erro) {
      setMensagem({ tipo: 'erro', texto: erro.message });
    } finally {
      setOcupado(false);
    }
  };

  const descreverSugestao = (destino) => {
    const partes = [];
    if (destino.lojaCodigo) partes.push(nomeLoja(destino.lojaCodigo));
    if (destino.contaId) partes.push(`conta ${apelidoConta(destino.contaId) ?? destino.contaId}`);
    if (destino.dispositivoCodigo) partes.push(nomeDispositivo(destino.dispositivoCodigo));
    if (destino.decisaoNecessaria && lista(destino.opcoesDispositivo).length > 0) {
      partes.push(`opções: ${destino.opcoesDispositivo.map(nomeDispositivo).join(', ')}`);
    }
    return partes.join(' · ') || '—';
  };

  if (!catalogo) {
    return <section className="settings-card form-card platforms-config">
      <h2>Plataformas, contas e dispositivos</h2>
      {mensagem ? <div className={`feedback ${mensagem.tipo}`} role="alert">{mensagem.texto}</div> : <p>Carregando...</p>}
    </section>;
  }

  const contasPorLoja = lojasComConta
    .map((item) => ({ loja: item, contas: contas.filter((conta) => conta.lojaCodigo === item.codigo) }))
    .filter((grupo) => grupo.contas.length > 0);

  return <section className="settings-card form-card platforms-config" aria-label="Plataformas, contas e dispositivos">
    <h2>Plataformas, contas e dispositivos</h2>
    <p className="platforms-hint">Separe onde você tem cada jogo (conta da loja) de onde você joga (console ou PC).</p>
    {mensagem && <div className={`feedback ${mensagem.tipo}`} role="alert">{mensagem.texto}</div>}

    <h3>Meus dispositivos</h3>
    <div className="platforms-devices">
      {catalogo.ecossistemas.map((ecossistema) => {
        const dispositivos = catalogo.dispositivos.filter((item) => item.ecossistema === ecossistema.codigo);
        if (dispositivos.length === 0) return null;
        return <fieldset key={ecossistema.codigo} className="platforms-group">
          <legend>{ecossistema.nome}</legend>
          {dispositivos.map((item) => <label className="setting-toggle" key={item.codigo}>
            <input type="checkbox" checked={meus.includes(item.codigo)} onChange={(evento) => alternarDispositivo(item.codigo, evento.target.checked)} />
            {item.nome}
          </label>)}
        </fieldset>;
      })}
    </div>

    <h3>Minhas contas</h3>
    <p className="platforms-hint">Use um apelido, como Pessoal ou Secundária. O GameLife não guarda e-mail, senha nem token.</p>
    <form className="platforms-account-form" onSubmit={(evento) => { evento.preventDefault(); adicionar([apelido]); }}>
      <span>
        <label htmlFor="conta-loja">Loja da conta</label>
        <select id="conta-loja" value={loja} onChange={(evento) => setLoja(evento.target.value)}>
          <option value="">Selecione</option>
          {lojasComConta.map((item) => <option key={item.codigo} value={item.codigo}>{item.nome}</option>)}
        </select>
      </span>
      <span>
        <label htmlFor="conta-apelido">Apelido da conta</label>
        <input id="conta-apelido" value={apelido} maxLength="60" onChange={(evento) => setApelido(evento.target.value)} placeholder="Pessoal" />
      </span>
      <div className="platforms-account-actions">
        <button className="btn-primary" type="submit" disabled={ocupado || !apelido.trim()}>Adicionar conta</button>
        <button className="btn-ghost" type="button" disabled={ocupado} onClick={() => adicionar(apelidosPadrao)}>Criar Pessoal e Secundária</button>
      </div>
    </form>
    {contasPorLoja.length === 0 ? <p className="platforms-hint">Nenhuma conta cadastrada.</p> : <div className="platforms-accounts">
      {contasPorLoja.map((grupo) => <div key={grupo.loja.codigo} className="platforms-account-group">
        <strong>{grupo.loja.nome}</strong>
        <ul aria-label={`Contas em ${grupo.loja.nome}`}>
          {grupo.contas.map((conta) => <li key={conta.id}>
            <span>{conta.apelido}</span>
            <button type="button" className="danger-link" aria-label={`Remover conta ${conta.apelido} de ${grupo.loja.nome}`} onClick={() => remover(conta)}>Remover</button>
          </li>)}
        </ul>
      </div>)}
    </div>}

    <h3>Prévia da conversão</h3>
    <p className="platforms-hint">Mostra como as plataformas cadastradas hoje serão divididas em loja, conta e dispositivo. Nada é alterado nesta etapa.</p>
    <button className="btn-ghost" type="button" disabled={ocupado} onClick={carregarPrevia}>Gerar prévia</button>
    {previa && (previa.length === 0 ? <p className="platforms-hint">Nenhuma plataforma cadastrada.</p> : <div className="platforms-preview-wrap">
      <table className="platforms-preview" aria-label="Prévia da conversão">
        <thead><tr><th scope="col">Plataforma atual</th><th scope="col">Uso</th><th scope="col">Registros</th><th scope="col">Sugestão</th><th scope="col">Situação</th></tr></thead>
        <tbody>
          {previa.flatMap((canal) => (canal.destinos.length === 0
            ? [<tr key={`${canal.canalId}-vazio`}><td>{canal.canal}</td><td>Sem registros</td><td>0</td><td>—</td><td>Pronto</td></tr>]
            : canal.destinos.map((destino) => <tr key={`${canal.canalId}-${destino.uso}`} className={destino.decisaoNecessaria ? 'needs-decision' : ''}>
              <td>{canal.canal}</td>
              <td>{rotulosUso[destino.uso] ?? destino.uso}</td>
              <td>{destino.quantidade}</td>
              <td>{descreverSugestao(destino)}</td>
              <td>{destino.decisaoNecessaria ? <span className="decision-badge">Decidir: {destino.motivo}</span> : 'Pronto'}</td>
            </tr>)))}
        </tbody>
      </table>
    </div>)}
  </section>;
}
