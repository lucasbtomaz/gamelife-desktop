import { ehConcluido, opcoesStatus, rotuloDataStatus, rotuloStatus } from './progresso.js';

test('oferece os seis estados de progresso na ordem do backlog à conclusão', () => {
  expect(opcoesStatus.map((item) => item.valor)).toEqual(
    ['NaoIniciado', 'NaoTerminado', 'Pausado', 'Dropado', 'Zerado', 'Completo100']);
  expect(opcoesStatus.map((item) => item.rotulo)).toEqual(
    ['Não iniciado', 'Em andamento', 'Pausado', 'Abandonado', 'Zerado', '100% concluído']);
});

test('mantém o rótulo dos estados já existentes', () => {
  expect(rotuloStatus('NaoTerminado')).toBe('Em andamento');
  expect(rotuloStatus('Zerado')).toBe('Zerado');
  expect(rotuloStatus(undefined)).toBe('Sem acompanhamento');
});

test('considera zerado e 100% concluído como jogos terminados', () => {
  expect(ehConcluido('Zerado')).toBe(true);
  expect(ehConcluido('Completo100')).toBe(true);
  expect(ehConcluido('Pausado')).toBe(false);
  expect(ehConcluido('Dropado')).toBe(false);
});

test('nomeia a data conforme o estado', () => {
  expect(rotuloDataStatus('Zerado')).toBe('Data da conclusão');
  expect(rotuloDataStatus('Completo100')).toBe('Data da conclusão');
  expect(rotuloDataStatus('Dropado')).toBe('Data do abandono');
  expect(rotuloDataStatus('Pausado')).toBe('Data da pausa');
  expect(rotuloDataStatus('NaoTerminado')).toBe('Data de atualização');
});
