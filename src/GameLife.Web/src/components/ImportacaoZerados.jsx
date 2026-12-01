import { useState } from 'react';
import DecisaoVinculo from './DecisaoVinculo.jsx';
import { analisarImportacaoZerados, importarZerados, PreviaDesatualizadaError } from '../api/importacaoZerados.js';
import { lerArquivoTexto } from '../utils/lerArquivoTexto.js';

const CAMPOS = [
  ['titulo', 'Título *'],
  ['plataforma', 'Plataforma *'],
  ['dataZerado', 'Data em que zerou'],
  ['anoZerado', 'Ano em que zerou'],
  ['horas', 'Horas'],
  ['conquistasObtidas', 'Conquistas obtidas'],
  ['conquistasPossiveis', 'Conquistas possíveis'],
  ['identificador', 'AppID da Steam']
];

const SITUACOES = {
  Novo: 'Novo',
  Correspondencia: 'Para decidir',
  JaRegistrado: 'Já registrado',
  Repetido: 'Repetido',
  Invalido: 'Inválido'
};

const MOTIVOS = {
  Identificador: 'mesmo AppID',
  TituloExato: 'mesmo título',
  TituloParecido: 'título parecido'
};

const ACOES = { Importar: 'Importar', Unir: 'Unir', ManterSeparado: 'Manter separado', Ignorar: 'Ignorar' };
const GRAVAM = new Set(['Importar', 'Unir', 'ManterSeparado']);

export function formatarDataZerado(valor, precisao) {
  if (!valor) return '—';
  const [ano, mes, dia] = valor.slice(0, 10).split('-');
  if (precisao === 'Ano') return ano;
  if (precisao === 'Mes') return `${mes}/${ano}`;
  return `${dia}/${mes}/${ano}`;
}

const formatarHoras = (horas) => horas == null ? '—' : `${String(horas).replace('.', ',')} h`;
const formatarConquistas = (obtidas, possiveis) => possiveis == null ? '—' : `${obtidas ?? '—'}/${possiveis}`;

function decisoesIniciais(analise) {
  const decisoes = {};
  for (const linha of analise.linhas) {
    if (linha.situacao === 'Novo') decisoes[linha.linha] = { acao: 'Importar' };
    if (linha.situacao === 'Correspondencia') {
      decisoes[linha.linha] = {
        acao: linha.acaoSugerida ?? null,
        jogoId: linha.jogoSugeridoId ? String(linha.jogoSugeridoId) : '',
        substituir: false
      };
    }
  }
  return decisoes;
}

const falta = (decisao) => !decisao?.acao || (decisao.acao === 'Unir' && !decisao.jogoId);

function Diferencas({ titulo, itens }) {
  if (itens.length === 0) return null;
  return <div className="importacao-diferencas">
    <span>{titulo}</span>
    <ul>{itens.map((item) => <li key={item.campo}>{item.campo}: {item.atual ?? 'vazio'} → {item.arquivo ?? 'vazio'}</li>)}</ul>
  </div>;
}

function LinhaParaDecidir({ linha, decisao, onChange, desabilitado }) {
  const candidato = linha.candidatos.find((item) => String(item.jogoId) === decisao.jogoId);
  const jogos = linha.candidatos.map((item) => ({
    id: item.jogoId,
    titulo: `${item.titulo} (${MOTIVOS[item.motivo] ?? item.motivo}${item.plataformas.length ? ` · ${item.plataformas.join(', ')}` : ''})`
  }));
  const atualizar = (parcial) => onChange({ ...decisao, ...parcial });
  const botao = (acao) => ({
    rotulo: ACOES[acao],
    primaria: decisao.acao === acao,
    ativa: decisao.acao === acao,
    desabilitada: acao === 'Unir' && !decisao.jogoId,
    onClick: () => atualizar({ acao })
  });

  return <DecisaoVinculo
    titulo={linha.titulo}
    detalhe={`Linha ${linha.linha} · ${linha.plataforma} · zerado em ${formatarDataZerado(linha.dataZerado, linha.precisaoData)}`
      + ` · ${formatarHoras(linha.horas)} · conquistas ${formatarConquistas(linha.conquistasObtidas, linha.conquistasPossiveis)}`}
    jogos={jogos}
    jogoId={decisao.jogoId}
    onJogoChange={(jogoId) => atualizar({ jogoId, acao: !jogoId && decisao.acao === 'Unir' ? null : decisao.acao })}
    desabilitado={desabilitado}
    acoes={[botao('Unir'), botao('ManterSeparado'), botao('Ignorar')]}>
    <div className="importacao-decisao-info">
      {linha.ambigua && <p className="importacao-alerta">
        {linha.candidatos.length > 1
          ? 'Há mais de uma ficha possível. Escolha a certa ou mantenha separado.'
          : 'O título é só parecido. Confirme se é o mesmo jogo antes de unir.'}
      </p>}
      {decisao.acao === 'Unir' && candidato && <>
        {candidato.alteracoes.length === 0 && candidato.conflitos.length === 0 && <p>Nada muda nesta ficha.</p>}
        <Diferencas titulo="Será preenchido ou atualizado" itens={candidato.alteracoes} />
        <Diferencas titulo={decisao.substituir ? 'Já preenchido com outro valor (será substituído)' : 'Já preenchido com outro valor (será mantido)'}
          itens={candidato.conflitos} />
        {candidato.conflitos.length > 0 && <label className="importacao-substituir">
          <input type="checkbox" checked={decisao.substituir} disabled={desabilitado}
            onChange={(evento) => atualizar({ substituir: evento.target.checked })} />
          Substituir os campos divergentes pelos valores do arquivo
        </label>}
      </>}
      {decisao.acao === 'ManterSeparado' && <p>Será criada uma ficha nova "{linha.titulo}".</p>}
      {!decisao.acao && <p className="importacao-alerta">Escolha unir, manter separado ou ignorar.</p>}
    </div>
  </DecisaoVinculo>;
}

function DetalheSituacao({ linha }) {
  const extras = [];
  if (linha.situacao === 'Repetido') extras.push(`Repete a linha ${linha.repetidaDaLinha}.`);
  if (linha.situacao === 'JaRegistrado') extras.push('Já está zerado na biblioteca; nada a gravar.');
  if (linha.mesmaFichaNovaDaLinha) extras.push(`Mesma ficha nova da linha ${linha.mesmaFichaNovaDaLinha}.`);
  return <>
    <span className={`importacao-situacao importacao-situacao-${linha.situacao}`}>{SITUACOES[linha.situacao] ?? linha.situacao}</span>
    {[...linha.erros, ...extras, ...linha.avisos].map((texto) => <small key={texto}>{texto}</small>)}
  </>;
}

function ResumoImportacao({ resultado }) {
  const itens = [
    ['Importados', resultado.importados],
    ['Unidos', resultado.unidos],
    ['Mantidos separados', resultado.mantidosSeparados],
    ['Ignorados', resultado.ignorados],
    ['Inválidos', resultado.invalidos]
  ];
  const invalidas = resultado.linhas.filter((linha) => linha.resultado === 'Invalido');

  return <div className="steam-resumo" role="status" aria-label="Resultado da importação">
    <ul>{itens.map(([rotulo, valor]) => <li key={rotulo}><strong>{valor}</strong> {rotulo}</li>)}</ul>
    <p>Fichas novas: {resultado.fichasCriadas} · Plataformas novas: {resultado.plataformasCriadas}
      {resultado.vinculosSteamCriados > 0 && ` · AppIDs da Steam vinculados: ${resultado.vinculosSteamCriados}`}</p>
    {invalidas.length > 0 && <details>
      <summary>Ver linhas inválidas</summary>
      <ul className="importacao-invalidas">{invalidas.map((linha) => <li key={linha.linha}>Linha {linha.linha}: {linha.motivo}</li>)}</ul>
    </details>}
  </div>;
}

export default function ImportacaoZerados() {
  const [arquivo, setArquivo] = useState(null);
  const [analise, setAnalise] = useState(null);
  const [decisoes, setDecisoes] = useState({});
  const [ocupado, setOcupado] = useState(false);
  const [mensagem, setMensagem] = useState(null);
  const [resultado, setResultado] = useState(null);

  const analisar = async (conteudo, mapeamento) => {
    setOcupado(true);
    setMensagem(null);
    try {
      const dados = await analisarImportacaoZerados(conteudo, mapeamento);
      setAnalise(dados);
      setDecisoes(decisoesIniciais(dados));
    } catch (falha) {
      setMensagem({ tipo: 'erro', texto: falha.message });
    } finally {
      setOcupado(false);
    }
  };

  const escolherArquivo = async (evento) => {
    const escolhido = evento.target.files?.[0];
    evento.target.value = '';
    if (!escolhido) return;
    setResultado(null);
    setAnalise(null);
    try {
      const conteudo = await lerArquivoTexto(escolhido);
      setArquivo({ nome: escolhido.name, conteudo });
      await analisar(conteudo, null);
    } catch (falha) {
      setMensagem({ tipo: 'erro', texto: falha.message || 'Não foi possível ler o arquivo.' });
    }
  };

  const mudarColuna = (campo, valor) =>
    analisar(arquivo.conteudo, { ...analise.mapeamento, [campo]: valor === '' ? null : Number(valor) });

  const cancelar = () => {
    setArquivo(null);
    setAnalise(null);
    setDecisoes({});
    setMensagem(null);
  };

  const linhas = analise?.linhas ?? [];
  const paraDecidir = linhas.filter((linha) => linha.situacao === 'Correspondencia');
  const pendentes = paraDecidir.filter((linha) => falta(decisoes[linha.linha]));
  const aGravar = Object.values(decisoes).filter((decisao) => GRAVAM.has(decisao.acao)).length;
  const errosArquivo = analise?.errosArquivo ?? [];

  const importar = async () => {
    setOcupado(true);
    setMensagem(null);
    const lista = Object.entries(decisoes)
      .filter(([, decisao]) => decisao.acao)
      .map(([linha, decisao]) => ({
        linha: Number(linha),
        acao: decisao.acao,
        jogoId: decisao.acao === 'Unir' ? Number(decisao.jogoId) : null,
        substituirDivergentes: decisao.acao === 'Unir' && Boolean(decisao.substituir)
      }));
    try {
      setResultado(await importarZerados(arquivo.conteudo, analise.mapeamento, analise.assinatura, lista));
      setArquivo(null);
      setAnalise(null);
      setDecisoes({});
      setOcupado(false);
    } catch (falha) {
      setOcupado(false);
      if (falha instanceof PreviaDesatualizadaError) {
        await analisar(arquivo.conteudo, analise.mapeamento);
        setMensagem({ tipo: 'erro', texto: `${falha.message} A prévia foi atualizada.` });
      } else {
        setMensagem({ tipo: 'erro', texto: falha.message });
      }
    }
  };

  return <section className="panel-card steam-integracao importacao-zerados" aria-labelledby="importacao-titulo">
    <h2 id="importacao-titulo">Importar jogos zerados</h2>
    <p className="steam-ajuda">Exporte a planilha como CSV. São obrigatórios o título, a plataforma e a data ou o ano em que
      o jogo foi zerado; horas, conquistas e AppID da Steam entram quando existirem. Nada é gravado antes de você conferir a prévia.</p>

    <div className="steam-linha">
      <label htmlFor="importacao-arquivo">Arquivo CSV</label>
      <input id="importacao-arquivo" className="file-input" type="file" accept=".csv,text/csv,text/plain"
        onChange={escolherArquivo} disabled={ocupado} />
    </div>

    {ocupado && <p role="status">Processando…</p>}
    {mensagem && <div className={`feedback ${mensagem.tipo}`} role="alert">{mensagem.texto}</div>}
    {resultado && <ResumoImportacao resultado={resultado} />}

    {analise && arquivo && <>
      <h3>Colunas</h3>
      <p className="steam-ajuda">{arquivo.nome} · separador "{analise.delimitador}" · {analise.colunas.length} colunas.
        Confira qual coluna corresponde a cada campo.</p>
      <div className="importacao-mapeamento">
        {CAMPOS.map(([campo, rotulo]) => <label key={campo} htmlFor={`importacao-coluna-${campo}`}>
          {rotulo}
          <select id={`importacao-coluna-${campo}`} value={analise.mapeamento[campo] ?? ''} disabled={ocupado}
            onChange={(evento) => mudarColuna(campo, evento.target.value)}>
            <option value="">— não usar —</option>
            {analise.colunas.map((coluna, indice) => <option key={indice} value={indice}>{coluna || `Coluna ${indice + 1}`}</option>)}
          </select>
        </label>)}
      </div>

      {errosArquivo.length > 0 && <div className="feedback erro" role="alert" aria-label="Problemas no arquivo">
        <ul>{errosArquivo.map((erro) => <li key={erro}>{erro}</li>)}</ul>
      </div>}

      {errosArquivo.length === 0 && <>
        <h3>Prévia</h3>
        <ul className="importacao-contagem" aria-label="Resumo da prévia">
          <li><strong>{analise.contagem.novos}</strong> novos</li>
          <li><strong>{analise.contagem.paraDecidir}</strong> para decidir</li>
          <li><strong>{analise.contagem.jaRegistrados}</strong> já registrados</li>
          <li><strong>{analise.contagem.repetidos}</strong> repetidos no arquivo</li>
          <li><strong>{analise.contagem.invalidos}</strong> inválidos</li>
        </ul>

        {paraDecidir.length > 0 && <>
          <p className="steam-ajuda">Estes jogos parecem com fichas que você já tem. Nada é unido sem a sua confirmação, e campos
            já preenchidos só mudam se você pedir.</p>
          <ul className="steam-pendencias" aria-label="Linhas para decidir">
            {paraDecidir.map((linha) => <LinhaParaDecidir key={linha.linha} linha={linha} desabilitado={ocupado}
              decisao={decisoes[linha.linha]}
              onChange={(decisao) => setDecisoes((atuais) => ({ ...atuais, [linha.linha]: decisao }))} />)}
          </ul>
        </>}

        <div className="importacao-tabela-wrap">
          <table className="importacao-tabela">
            <thead>
              <tr>
                <th scope="col">Linha</th>
                <th scope="col">Gravar</th>
                <th scope="col">Título</th>
                <th scope="col">Plataforma</th>
                <th scope="col">Zerado em</th>
                <th scope="col">Horas</th>
                <th scope="col">Conquistas</th>
                <th scope="col">Situação</th>
              </tr>
            </thead>
            <tbody>
              {linhas.map((linha) => <tr key={linha.linha} className={`importacao-linha-${linha.situacao}`}>
                <td>{linha.linha}</td>
                <td>{linha.situacao === 'Novo'
                  ? <input type="checkbox" aria-label={`Importar linha ${linha.linha}`} disabled={ocupado}
                    checked={decisoes[linha.linha]?.acao === 'Importar'}
                    onChange={(evento) => setDecisoes((atuais) => ({
                      ...atuais, [linha.linha]: { acao: evento.target.checked ? 'Importar' : 'Ignorar' }
                    }))} />
                  : linha.situacao === 'Correspondencia'
                    ? ACOES[decisoes[linha.linha]?.acao] ?? 'A decidir'
                    : '—'}</td>
                <td>{linha.titulo ?? '—'}</td>
                <td>{linha.plataforma ?? '—'}{linha.plataformaNova && linha.situacao !== 'Invalido' && <small>nova</small>}</td>
                <td>{formatarDataZerado(linha.dataZerado, linha.precisaoData)}</td>
                <td>{formatarHoras(linha.horas)}</td>
                <td>{formatarConquistas(linha.conquistasObtidas, linha.conquistasPossiveis)}</td>
                <td><DetalheSituacao linha={linha} /></td>
              </tr>)}
            </tbody>
          </table>
        </div>
      </>}

      <div className="steam-sincronizar">
        <button type="button" className="btn-primary" onClick={importar}
          disabled={ocupado || errosArquivo.length > 0 || pendentes.length > 0 || aGravar === 0}>
          {aGravar === 1 ? 'Importar 1 jogo' : `Importar ${aGravar} jogos`}
        </button>
        <button type="button" className="btn-ghost" onClick={cancelar} disabled={ocupado}>Cancelar</button>
        {pendentes.length > 0 && <small>Falta decidir {pendentes.length === 1 ? '1 linha' : `${pendentes.length} linhas`}.</small>}
      </div>
    </>}
  </section>;
}
