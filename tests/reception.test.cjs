const test = require('node:test');
const assert = require('node:assert/strict');
const R = require('../src/Clinica.Crm/wwwroot/reception.js');

const n = (kind, extra = {}) => ({ id: kind + ':1', kind, name: 'Maria José Silva', startsAt: '2026-10-23T17:00:00Z', professional: 'Dra. Ana', ...extra });

test('o sino conta só o que pede ação da recepção', () => {
  assert.equal(R.pending([n('not-coming'), n('no-answer'), n('confirmed')]), 2);
});

test('rascunho para quem não vem pede para remarcar, com dia, hora e quem atende', () => {
  const t = R.draft(n('not-coming'));
  assert.match(t, /^Ola, Maria!/);
  assert.match(t, /23\/10 as 14:00 com Dra\. Ana/);
  assert.match(t, /remarcar/);
});

test('rascunho vai sem acento: SMS com acento custa o triplo', () => {
  for (const k of ['not-coming', 'no-answer', 'confirmed']) assert.doesNotMatch(R.draft(n(k, { name: 'João', professional: 'Dr. Inácio' })), /[^\x00-\x7F]/);
});

test('aviso sem regra não vira mensagem', () => {
  assert.equal(R.draft(n('outro')), '');
});
