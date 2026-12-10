import { useEffect, useState } from 'react';
import { createGameTracking, updateGameTracking } from '../api/gameTracking.js';

export const PLATAFORMAS_RETROSPECTIVA = ['Steam', 'PC', 'PlayStation 5', 'PlayStation 4', 'PlayStation 3', 'PlayStation 2', 'Xbox Series X|S', 'Xbox One', 'Nintendo Switch', 'EPIC', 'GOG', 'Amazon Luna', 'EA', 'UBISOFT', 'BLIZZARD', 'PLAY STORE', 'Outra'];

const STATUS_MANUAIS = [
  { valor: 'Zerado', rotulo: 'Zerei' },
  { valor: 'Completo100', rotulo: 'Zerei no 100%' },
  { valor: 'NaoTerminado', rotulo: 'Estou jogando' },
  { valor: 'Pausado', rotulo: 'Pausei' },
  { valor: 'Dropado', rotulo: 'Dropei' }
];

const vazio = { titulo: '', plataforma: '', status: 'Zerado', iniciadoEm: '', dataStatus: '', tempoEmHoras: '', avaliacao: '' };
const chave = (texto) => String(texto || '').trim().toLocaleLowerCase('pt-BR');
const numeroOuNulo = (valor) => valor === '' || valor === null || valor === undefined ? null : Number(valor);

function paraFormulario(item) {
  return {
    titulo: item.titulo,
    plataforma: item.plataforma,
    status: item.status === 'NaoIniciado' ? 'NaoTerminado' : item.status,
    iniciadoEm: item.iniciadoEm?.slice(0, 10) || '',
    dataStatus: item.dataStatus?.slice(0, 10) || '',
    tempoEmHoras: item.tempoEmHoras ?? '',
    avaliacao: item.avaliacao ?? ''
  };
}

/**
 * Cadastro manual da retrospectiva. Quando o jogo já existe na mesma plataforma
 * (por exemplo, trazido pela Steam), atualiza o registro em vez de duplicar,
 * preservando conquistas e horas que o formulário não mostra.
 */
export default function FormularioRetrospectiva({ itens, emEdicao, anoSugerido, onSalvo, onCancelar }) {
  const [form, setForm] = useState(vazio);
  const [salvando, setSalvando] = useState(false);
  const [erro, setErro] = useState('');

  useEffect(() => {
    setErro('');
    setForm(emEdicao ? paraFormulario(emEdicao) : vazio);
  }, [emEdicao]);

  const alterar = (campo) => (evento) => setForm((atual) => ({ ...atual, [campo]: evento.target.value }));
  const exigeData = form.status !== 'NaoTerminado';
  const rotuloData = form.status === 'Dropado' ? 'Quando dropou' : form.status === 'Pausado' ? 'Quando pausou' : form.status === 'NaoTerminado' ? 'Última vez que jogou' : 'Quando zerou';

  const salvar = async (evento) => {
    evento.preventDefault();
    setErro('');
    if (form.iniciadoEm && form.dataStatus && form.iniciadoEm > form.dataStatus) {
      setErro('A data de início não pode ser posterior à data do status.');
      return;
    }
    const existente = emEdicao ?? itens.find((item) => chave(item.titulo) === chave(form.titulo) && chave(item.plataforma) === chave(form.plataforma));
    const payload = {
      titulo: form.titulo.trim(),
      plataforma: form.plataforma.trim(),
      status: form.status,
      iniciadoEm: form.iniciadoEm || null,
      dataStatus: form.dataStatus || null,
      tempoEmHoras: numeroOuNulo(form.tempoEmHoras) ?? existente?.tempoEmHoras ?? null,
      conquistasPossiveis: existente?.conquistasPossiveis ?? null,
      conquistasObtidas: existente?.conquistasObtidas ?? null,
      avaliacao: numeroOuNulo(form.avaliacao),
      adicionarBiblioteca: false
    };
    setSalvando(true);
    try {
      if (existente) await updateGameTracking(existente.id, payload);
      else await createGameTracking(payload);
      setForm(vazio);
      onSalvo(existente ? `${payload.titulo} atualizado na retrospectiva.` : `${payload.titulo} adicionado à retrospectiva.`);
    } catch (falha) {
      setErro(falha.message);
    } finally {
      setSalvando(false);
    }
  };

  const titulosConhecidos = [...new Set(itens.map((item) => item.titulo))];

  return <form className="form-card retro-form" onSubmit={salvar} aria-label="Adicionar jogo à retrospectiva">
    <div className="retro-form-cabecalho">
      <div>
        <span className="eyebrow">{emEdicao ? 'EDITAR REGISTRO' : 'REGISTRO MANUAL'}</span>
        <h2>{emEdicao ? `Editar ${emEdicao.titulo}` : 'Adicionar jogo à retrospectiva'}</h2>
        <p>Jogos de console, de outras lojas ou que a Steam não marca como zerados. {anoSugerido ? `Use datas de ${anoSugerido} para entrar neste Wrapped.` : ''}</p>
      </div>
    </div>
    <div className="retro-form-grade">
      <label>Nome do jogo
        <input value={form.titulo} onChange={alterar('titulo')} maxLength="200" required list="retro-titulos" disabled={Boolean(emEdicao)} />
      </label>
      <datalist id="retro-titulos">{titulosConhecidos.map((titulo) => <option key={titulo} value={titulo} />)}</datalist>
      <label>Plataforma
        <select value={form.plataforma} onChange={alterar('plataforma')} required disabled={Boolean(emEdicao)}>
          <option value="">Selecione</option>
          {[...new Set([form.plataforma, ...PLATAFORMAS_RETROSPECTIVA].filter(Boolean))].map((nome) => <option key={nome}>{nome}</option>)}
        </select>
      </label>
      <fieldset className="retro-status">
        <legend>Situação</legend>
        {STATUS_MANUAIS.map((opcao) => <label key={opcao.valor} className={form.status === opcao.valor ? 'ativo' : undefined}>
          <input type="radio" name="retro-status" value={opcao.valor} checked={form.status === opcao.valor} onChange={alterar('status')} />
          {opcao.rotulo}
        </label>)}
      </fieldset>
      <label>Começou em
        <input type="date" value={form.iniciadoEm} onChange={alterar('iniciadoEm')} />
      </label>
      <label>{rotuloData}
        <input type="date" value={form.dataStatus} onChange={alterar('dataStatus')} required={exigeData} />
      </label>
      <label>Horas jogadas
        <input type="number" min="0" step="0.1" value={form.tempoEmHoras} onChange={alterar('tempoEmHoras')} />
      </label>
      <label>Nota (1 a 10)
        <input type="number" min="1" max="10" step="1" value={form.avaliacao} onChange={alterar('avaliacao')} />
      </label>
    </div>
    {erro && <div className="feedback erro" role="alert">{erro}</div>}
    <div className="retro-form-acoes">
      <button className="btn-primary" type="submit" disabled={salvando}>{salvando ? 'Salvando...' : emEdicao ? 'Salvar alterações' : 'Adicionar'}</button>
      {emEdicao && <button type="button" className="btn-ghost" onClick={onCancelar}>Cancelar</button>}
    </div>
  </form>;
}
