// Se ejecuta con: node --test tests/web
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { decode, encode, layers, shuffle, TRAITS } from '../../src/HeyUni.Api/wwwroot/js/avatar.js';
import { hashCode, JavaRandom } from '../../src/HeyUni.Api/wwwroot/js/random.js';
import { growTree, LEVELS, TOTAL } from '../../src/HeyUni.Api/wwwroot/js/tree.js';

test('el generador reproduce los valores obtenidos con java.util.Random', () => {
  const random = new JavaRandom(7);
  assert.deepEqual([random.double(), random.double(), random.int(20), random.int(5), random.int(8), random.int(20), random.double()],
    [0.7306990420600421, 0.7491696031336331, 0, 4, 7, 9, 0.7081771577767972]);
  assert.equal(hashCode('36a4d567-f122-4dc9-84c3-0dbc01dc6394'), -964116668);
});

test('una cuenta sin credencial recibe el mismo avatar que en el prototipo', () => {
  assert.equal(encode(decode(null, '00000000-0000-0000-0000-000000000001')), '4-4-2-1-0-3');
  assert.equal(encode(decode('', '36a4d567-f122-4dc9-84c3-0dbc01dc6394')), '0-1-1-2-0-3');
  assert.equal(encode(decode('1-2-3', '9d875a36-8f0c-4983-aedb-79da26a9d1f2')), '2-0-3-2-1-3');
});

test('una opción desconocida se sustituye y todas las conocidas se dibujan', () => {
  assert.equal(encode(decode('9-0-9-0-0-9', 'x')), '0-0-0-0-0-0');
  TRAITS.forEach(([, options], trait) => {
    assert.ok(options.length <= 10, 'la base guarda un solo dígito por rasgo');
    options.forEach((_, option) => {
      const choice = [0, 0, 0, 0, 0, 0];
      choice[trait] = option;
      for (const [path, fill, stroke] of layers(choice)) assert.ok(path && fill && stroke && !path.includes('undefined'));
    });
  });
  assert.match(encode(shuffle(new JavaRandom(1))), /^[0-9](-[0-9]){5}$/);
});

test('el árbol es siempre el mismo y termina a tiempo', () => {
  const tree = growTree(1120, 740);
  assert.deepEqual(tree, growTree(1120, 740));
  assert.ok(tree.nodes.length > 10 && tree.strokes.length > 4 * LEVELS);
  for (const { d, start, duration } of tree.strokes) {
    assert.ok(!d.includes('NaN'));
    assert.ok(start + duration <= TOTAL + 1);
  }
});
