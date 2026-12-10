import { useState } from 'react';

const PALETAS = [
  ['#1e3a8a', '#7c3aed'], ['#7f1d1d', '#f59e0b'], ['#064e3b', '#06b6d4'], ['#4c1d95', '#ec4899'],
  ['#0f172a', '#22c55e'], ['#78350f', '#ef4444'], ['#164e63', '#a855f7'], ['#1f2937', '#f97316']
];

function paletaDe(titulo) {
  let soma = 0;
  for (const letra of String(titulo || '')) soma = (soma * 31 + letra.charCodeAt(0)) % 9973;
  return PALETAS[soma % PALETAS.length];
}

const fontesSteam = (appId) => [
  `https://cdn.cloudflare.steamstatic.com/steam/apps/${appId}/library_600x900.jpg`,
  `https://cdn.cloudflare.steamstatic.com/steam/apps/${appId}/header.jpg`
];

/** Capa vertical: arte da Steam quando há AppID, senão uma capa gerada com o título. */
export default function CapaJogo({ titulo, appIdSteam, plataforma, className = '' }) {
  const fontes = appIdSteam ? fontesSteam(appIdSteam) : [];
  const [indice, setIndice] = useState(0);
  const [inicio, fim] = paletaDe(titulo);

  if (indice < fontes.length) {
    return <div className={`capa-jogo ${className}`}>
      <img src={fontes[indice]} alt={`Capa de ${titulo}`} loading="lazy" onError={() => setIndice((atual) => atual + 1)} />
    </div>;
  }

  return <div className={`capa-jogo capa-gerada ${className}`} style={{ background: `linear-gradient(155deg, ${inicio}, ${fim})` }} role="img" aria-label={`Capa de ${titulo}`}>
    <span className="capa-gerada-titulo">{titulo}</span>
    {plataforma && <span className="capa-gerada-plataforma">{plataforma}</span>}
  </div>;
}
