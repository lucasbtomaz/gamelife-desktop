import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { describe, expect, it } from 'vitest';

// No checkout do Windows o Git pode gravar CRLF; o teste compara sempre com LF.
const css = readFileSync(resolve(__dirname, 'App.css'), 'utf8').replace(/\r\n/g, '\n');

const regra = (seletor) => {
  const inicio = css.indexOf(`\n${seletor} {`);
  expect(inicio, `regra ${seletor} ausente`).toBeGreaterThanOrEqual(0);
  return css.slice(inicio, css.indexOf('}', inicio));
};

describe('espaçamento entre rótulos e valores', () => {
  it('separa rótulo e valor nos detalhes de Jogos concluídos', () => {
    expect(regra('.tracking-details span')).toMatch(/flex-direction: column/);
    expect(regra('.achievement-progress > div')).toMatch(/justify-content: space-between/);
  });

  it('dá respiro aos painéis de assinaturas e Steam nas Configurações', () => {
    expect(regra('.minhas-assinaturas,\n.steam-integracao')).toMatch(/padding: 28px/);
    expect(regra('#configuracoes > section')).toMatch(/max-width/);
    expect(regra('.minha-assinatura')).toMatch(/display: grid/);
  });
});
