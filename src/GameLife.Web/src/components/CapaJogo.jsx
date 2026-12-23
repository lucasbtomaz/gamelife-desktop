import { useState } from 'react';

// Sem arte oficial, a capa fica nos azuis do app para não competir com as capas reais.
const PALETAS = ['#1b2a5c', '#26366b', '#2c4080', '#34498c', '#223a78'];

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
  const cor = paletaDe(titulo);

  if (indice < fontes.length) {
    return <div className={`capa-jogo ${className}`}>
      <img src={fontes[indice]} alt={`Capa de ${titulo}`} loading="lazy" onError={() => setIndice((atual) => atual + 1)} />
    </div>;
  }

  return <div className={`capa-jogo capa-gerada ${className}`} style={{ background: cor }} role="img" aria-label={`Capa de ${titulo}`}>
    <span className="capa-gerada-titulo">{titulo}</span>
    {plataforma && <span className="capa-gerada-plataforma">{plataforma}</span>}
  </div>;
}
