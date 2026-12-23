import { useState } from 'react';

const fontesSteam = (appId) => [
  `https://cdn.cloudflare.steamstatic.com/steam/apps/${appId}/library_hero.jpg`,
  `https://cdn.cloudflare.steamstatic.com/steam/apps/${appId}/header.jpg`
];

/** Arte larga de fundo. Sem AppID ou sem conexão, some e deixa o azul do app. Use key={appIdSteam}. */
export default function ArteJogo({ appIdSteam, className = '' }) {
  const [indice, setIndice] = useState(0);
  const fontes = appIdSteam ? fontesSteam(appIdSteam) : [];
  if (indice >= fontes.length) return null;
  return <div className={`arte-jogo ${className}`} aria-hidden="true">
    <img src={fontes[indice]} alt="" onError={() => setIndice((atual) => atual + 1)} />
  </div>;
}
