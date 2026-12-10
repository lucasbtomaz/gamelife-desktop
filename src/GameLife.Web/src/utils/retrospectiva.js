// Cálculos da retrospectiva. Funções puras: recebem os itens de /api/retrospectiva
// (acompanhamentos manuais e os criados pela sincronização da Steam) e devolvem os números de cada ano.
import { ehConcluido } from './progresso.js';

export const PRIMEIRO_ANO = 2020;

export const MESES = ['Janeiro', 'Fevereiro', 'Março', 'Abril', 'Maio', 'Junho', 'Julho', 'Agosto', 'Setembro', 'Outubro', 'Novembro', 'Dezembro'];
export const MESES_CURTOS = ['Jan', 'Fev', 'Mar', 'Abr', 'Mai', 'Jun', 'Jul', 'Ago', 'Set', 'Out', 'Nov', 'Dez'];

// Datas chegam como "2024-08-20" ou "2024-08-20T00:00:00(Z)". Ler pelo texto evita
// que o fuso horário empurre 1º de janeiro para o ano anterior.
export function partesData(valor) {
  if (!valor) return null;
  const correspondencia = /^(\d{4})-(\d{2})/.exec(String(valor));
  if (!correspondencia) return null;
  return { ano: Number(correspondencia[1]), mes: Number(correspondencia[2]) };
}

const anoDe = (valor) => partesData(valor)?.ano ?? null;
const horas = (item) => Number(item.tempoEmHoras) || 0;
const ehAtivo = (status) => !status || status === 'NaoTerminado' || status === 'Pausado';

export const chavePlataforma = (nome) => {
  const texto = String(nome || 'Outra').trim();
  return texto.toUpperCase() === 'STEAM' ? 'Steam' : texto;
};

/** Data que marca o fim do jogo: a informada ou, para 100% vindos da Steam, a do último troféu. */
export function dataConclusao(item) {
  if (item.dataStatus) return item.dataStatus;
  if (item.status === 'Completo100' && item.cemPorCentoEm) return item.cemPorCentoEm;
  return null;
}

/** Anos em que o jogo esteve presente: datas informadas, período em andamento e o que a Steam registrou. */
export function anosDoItem(item, anoAtual = new Date().getFullYear()) {
  if (item.status === 'NaoIniciado') return [];
  const anos = new Set();
  const fim = anoDe(dataConclusao(item)) ?? anoDe(item.dataStatus);
  const inicio = anoDe(item.iniciadoEm);
  [fim, inicio, anoDe(item.ultimaVezJogadoSteam), anoDe(item.cemPorCentoEm)]
    .filter((ano) => ano !== null)
    .forEach((ano) => anos.add(ano));

  // Um jogo começado em 2022 e terminado em 2024 também foi jogado em 2023.
  if (inicio !== null) {
    const ultimo = fim ?? (ehAtivo(item.status) ? anoAtual : inicio);
    for (let ano = inicio; ano <= ultimo; ano++) anos.add(ano);
  }

  // Em andamento sem nenhuma data: conta como jogo do ano corrente.
  if (anos.size === 0 && item.status === 'NaoTerminado') anos.add(anoAtual);
  return [...anos].filter((ano) => ano >= PRIMEIRO_ANO && ano <= anoAtual).sort();
}

/** Situação do jogo dentro de um ano específico. */
export function situacaoNoAno(item, ano) {
  const fim = anoDe(dataConclusao(item));
  if (ehConcluido(item.status) && fim === ano) return item.status === 'Completo100' ? 'completo' : 'zerado';
  if (item.status === 'Dropado' && anoDe(item.dataStatus) === ano) return 'dropado';
  if (item.status === 'Pausado' && anoDe(item.dataStatus) === ano) return 'pausado';
  return 'jogando';
}

export const ehFechado = (situacao) => situacao === 'zerado' || situacao === 'completo';

export function itensDoAno(itens, ano, anoAtual) {
  return itens
    .filter((item) => anosDoItem(item, anoAtual).includes(ano))
    .map((item) => ({ ...item, situacao: situacaoNoAno(item, ano) }));
}

export function itensDoMes(itens, ano, mes, anoAtual) {
  return itensDoAno(itens, ano, anoAtual).filter((item) =>
    [dataConclusao(item), item.dataStatus, item.iniciadoEm, item.ultimaVezJogadoSteam]
      .map(partesData)
      .some((data) => data && data.ano === ano && data.mes === mes));
}

/** Itens finalizados ou abandonados sem data: não dá para saber em que ano entram. */
export function itensSemData(itens) {
  return itens.filter((item) => item.status !== 'NaoIniciado' && item.status !== 'NaoTerminado'
    && !dataConclusao(item) && !item.iniciadoEm && !item.ultimaVezJogadoSteam);
}

export function anosDisponiveis(anoAtual = new Date().getFullYear()) {
  const anos = [];
  for (let ano = anoAtual; ano >= PRIMEIRO_ANO; ano--) anos.push(ano);
  return anos;
}

function porData(campo) {
  return (a, b) => String(campo(a) || '').localeCompare(String(campo(b) || ''));
}

function definirPersona({ fechados, completos, dropados, horasTotais, plataformas, maisJogado, totalJogos }) {
  if (totalJogos === 0) {
    return { titulo: 'Página em Branco', descricao: 'Nenhum jogo registrado neste ano. Ainda dá tempo de escrever essa história.' };
  }
  if (completos >= 3) {
    return { titulo: 'Caçador de Platinas', descricao: 'Zerar é pouco. Você só larga o controle quando a última conquista aparece na tela.' };
  }
  if (fechados >= 15) {
    return { titulo: 'Finalizador Serial', descricao: 'Créditos subindo virou rotina. O backlog tem medo de você.' };
  }
  if (horasTotais > 0 && maisJogado && horas(maisJogado) / horasTotais >= 0.5) {
    return { titulo: 'Fiel a Um Só Mundo', descricao: `Mais da metade do seu tempo foi para ${maisJogado.titulo}. Quando gosta, você se muda para dentro do jogo.` };
  }
  if (dropados > fechados && dropados >= 2) {
    return { titulo: 'Provador Profissional', descricao: 'Você experimenta de tudo e só fica com o que realmente prende. Sem culpa.' };
  }
  if (plataformas >= 3) {
    return { titulo: 'Nômade das Plataformas', descricao: 'PC, console, portátil: qualquer tela serve quando o jogo é bom.' };
  }
  if (horasTotais >= 300) {
    return { titulo: 'Maratonista Lendário', descricao: 'Horas e horas de sessão. Seu sofá já tem o seu formato.' };
  }
  return { titulo: 'Explorador de Mundos', descricao: 'Você mergulha em universos diferentes e desbrava cada canto dos mapas.' };
}

function resumoBasico(lista) {
  const titulos = new Set(lista.map((item) => item.jogoId ?? item.titulo)).size;
  const fechados = lista.filter((item) => ehFechado(item.situacao));
  return { titulos, fechados: fechados.length, horas: Number(lista.reduce((soma, item) => soma + horas(item), 0).toFixed(1)) };
}

/** Todos os números de um ano, já prontos para os slides. */
export function calcularWrapped(itens, ano, anoAtual = new Date().getFullYear()) {
  const lista = itensDoAno(itens, ano, anoAtual);
  const fechados = lista.filter((item) => ehFechado(item.situacao)).sort(porData(dataConclusao));
  const completos = lista.filter((item) => item.situacao === 'completo');
  const dropados = lista.filter((item) => item.situacao === 'dropado');
  const jogando = lista.filter((item) => item.situacao === 'jogando' || item.situacao === 'pausado');
  const horasTotais = Number(lista.reduce((soma, item) => soma + horas(item), 0).toFixed(1));
  const maisJogados = [...lista].filter((item) => horas(item) > 0).sort((a, b) => horas(b) - horas(a));
  const maisJogado = maisJogados[0] ?? null;

  const mapaPlataformas = new Map();
  lista.forEach((item) => {
    const nome = chavePlataforma(item.plataforma);
    const atual = mapaPlataformas.get(nome) ?? { nome, horas: 0, titulos: 0, fechados: 0 };
    atual.horas += horas(item);
    atual.titulos += 1;
    if (ehFechado(item.situacao)) atual.fechados += 1;
    mapaPlataformas.set(nome, atual);
  });
  const plataformas = [...mapaPlataformas.values()]
    .map((item) => ({ ...item, horas: Number(item.horas.toFixed(1)) }))
    .sort((a, b) => b.horas - a.horas || b.titulos - a.titulos);

  const meses = Array.from({ length: 12 }, () => 0);
  lista.forEach((item) => {
    const marcados = new Set();
    [dataConclusao(item), item.iniciadoEm, item.ultimaVezJogadoSteam].map(partesData).forEach((data) => {
      if (data && data.ano === ano && !marcados.has(data.mes)) {
        marcados.add(data.mes);
        meses[data.mes - 1] += 1;
      }
    });
  });
  const maiorMes = Math.max(...meses);
  const mesMaisAtivo = maiorMes > 0 ? meses.indexOf(maiorMes) : null;

  const avaliados = lista.filter((item) => item.avaliacao != null);
  const notaMedia = avaliados.length
    ? Number((avaliados.reduce((soma, item) => soma + Number(item.avaliacao), 0) / avaliados.length).toFixed(1))
    : null;
  const melhorAvaliado = [...avaliados].sort((a, b) => b.avaliacao - a.avaliacao || horas(b) - horas(a))[0] ?? null;
  const fechadosComHoras = fechados.filter((item) => horas(item) > 0);
  const maisRapido = [...fechadosComHoras].sort((a, b) => horas(a) - horas(b))[0] ?? null;
  const maisLongo = [...fechadosComHoras].sort((a, b) => horas(b) - horas(a))[0] ?? null;
  const conquistas = lista.reduce((soma, item) => soma + (Number(item.conquistasObtidas) || 0), 0);
  const decididos = fechados.length + dropados.length;
  const taxaConclusao = decididos ? Math.round((fechados.length * 100) / decididos) : null;
  const daSteam = lista.filter((item) => item.sincronizadoSteam).length;

  const anterior = ano > PRIMEIRO_ANO ? resumoBasico(itensDoAno(itens, ano - 1, anoAtual)) : null;
  const totalJogos = new Set(lista.map((item) => item.jogoId ?? item.titulo)).size;

  return {
    ano,
    itens: lista,
    totalJogos,
    horasTotais,
    dias: Number((horasTotais / 24).toFixed(1)),
    filmes: Math.floor(horasTotais / 2),
    fechados,
    completos,
    dropados,
    jogando,
    maisJogado,
    maisJogados,
    plataformas,
    meses,
    mesMaisAtivo,
    notaMedia,
    melhorAvaliado,
    maisRapido,
    maisLongo,
    conquistas,
    taxaConclusao,
    daSteam,
    primeiroFechado: fechados[0] ?? null,
    ultimoFechado: fechados[fechados.length - 1] ?? null,
    anterior,
    persona: definirPersona({
      fechados: fechados.length,
      completos: completos.length,
      dropados: dropados.length,
      horasTotais,
      plataformas: plataformas.length,
      maisJogado,
      totalJogos
    })
  };
}

/** Linha do tempo desde 2020: quantos jogos foram fechados em cada ano. */
export function linhaDoTempo(itens, anoAtual = new Date().getFullYear()) {
  return anosDisponiveis(anoAtual).reverse().map((ano) => {
    const lista = itensDoAno(itens, ano, anoAtual);
    return { ano, ...resumoBasico(lista) };
  });
}

export function variacao(atual, anterior) {
  if (anterior == null) return null;
  const diferenca = Number((atual - anterior).toFixed(1));
  if (diferenca === 0) return 'o mesmo que no ano anterior';
  return diferenca > 0 ? `+${diferenca} em relação ao ano anterior` : `${diferenca} em relação ao ano anterior`;
}

export function textoCompartilhavel(wrapped, nome) {
  const top = wrapped.maisJogados.slice(0, 3).map((jogo, indice) => `${indice + 1}º ${jogo.titulo} (${horas(jogo)}h)`).join('\n');
  return [
    `🎮 MEU WRAPPED GAMELIFE ${wrapped.ano}${nome ? ` · ${nome}` : ''}`,
    '━━━━━━━━━━━━━━━━━━━━',
    `⏱️ ${wrapped.horasTotais}h registradas (${wrapped.dias} dias)`,
    `🕹️ ${wrapped.totalJogos} jogos · 🏁 ${wrapped.fechados.length} fechados · 💀 ${wrapped.dropados.length} dropados`,
    wrapped.plataformas[0] ? `🎯 Plataforma do ano: ${wrapped.plataformas[0].nome}` : null,
    `🎭 Arquétipo: ${wrapped.persona.titulo}`,
    top ? `\n👑 TOP JOGOS:\n${top}` : null,
    '━━━━━━━━━━━━━━━━━━━━',
    'Acompanhado via GameLife Desktop 🕹️'
  ].filter(Boolean).join('\n');
}

export const capaSteam = (appId) => appId ? `https://cdn.cloudflare.steamstatic.com/steam/apps/${appId}/library_600x900.jpg` : null;
