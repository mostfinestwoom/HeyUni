import { JavaRandom, hashCode } from './random.js';

/**
 * Avatar por capas en un lienzo de 200 x 200. Se guarda como seis índices ("3-0-0-0-1-0"),
 * así que las opciones nuevas se añaden siempre al final (máximo 10).
 */
const INK = '#0a0a0a', AMBER = '#f59e0b';

/** Cabello: capa trasera y flequillo. Expresión: ojo izquierdo, cejas e iris (y, alto); el ojo derecho es su reflejo. */
export const TRAITS = [
  ['Cabello', [
    ['Corto', 'M48,92 L46,58 L70,30 L130,30 L154,58 L152,92 Z', 'M46,88 L48,54 L68,30 L100,22 L134,30 L152,54 L154,88 L144,70 L58,70 Z'],
    ['Largo', 'M44,60 L66,28 L134,28 L156,60 L166,180 L140,190 L60,190 L34,180 Z', 'M46,96 L48,54 L68,28 L100,20 L134,28 L152,54 L154,96 L142,66 L112,58 L96,78 L88,60 L60,70 Z'],
    ['Coleta', 'M136,34 L172,30 L190,62 L182,128 L164,150 L160,96 L146,66 Z', 'M46,92 L48,54 L70,28 L104,20 L138,30 L154,58 L154,90 L140,62 L104,52 L62,72 Z'],
    ['Bob', 'M42,66 L66,28 L134,28 L158,66 L168,138 L142,150 L58,150 L32,138 Z', 'M44,88 L50,48 L70,26 L104,20 L138,32 L154,56 L156,88 L140,70 L118,54 L110,72 L92,56 L82,70 L64,62 L52,88 Z'],
    ['Puntas', 'M50,90 L30,84 L44,66 L30,48 L54,46 L56,22 L78,32 L98,10 L114,30 L142,18 L144,42 L170,48 L156,66 L170,84 L150,90 Z', 'M48,86 L50,52 L74,30 L126,30 L150,52 L152,86 L138,64 L126,82 L112,62 L98,84 L84,62 L70,80 L60,64 Z'],
    ['Ondulado', 'M48,50 Q100,2 152,50 Q174,70 158,92 Q178,114 158,134 Q166,156 142,160 L58,160 Q34,156 42,134 Q22,114 42,92 Q26,70 48,50 Z', 'M46,90 Q40,60 56,46 Q66,22 100,20 Q134,22 144,46 Q160,60 154,90 Q142,82 142,66 Q126,76 114,60 Q100,78 86,60 Q74,76 58,66 Q58,82 46,90 Z'],
    ['Rizado', 'M40,112 Q20,106 28,88 Q12,75 28,61 Q22,38 46,37 Q52,15 76,21 Q100,4 124,21 Q148,15 154,37 Q178,38 172,61 Q188,75 172,88 Q180,106 160,112 Z', 'M46,86 Q36,72 48,58 Q46,39 68,37 Q82,21 100,29 Q118,21 132,37 Q154,39 152,58 Q164,72 154,86 Q140,81 140,67 Q126,73 118,59 Q100,73 82,59 Q74,73 60,67 Q60,81 46,86 Z'],
    ['Moño', 'M50,92 L46,58 L70,30 L82,30 L74,22 L80,14 L92,10 L108,10 L120,14 L126,22 L118,30 L130,30 L154,58 L150,92 Z', 'M47,88 L48,54 L70,31 L100,25 L130,31 L152,54 L153,88 L141,62 L100,45 L59,62 Z'],
    ['Trenzas', 'M48,92 L46,58 L70,30 L130,30 L154,58 L152,92 Z', 'M100,24 L70,29 L46,54 L42,86 L32,96 L42,110 L31,122 L41,136 L31,148 L38,162 L50,162 L56,148 L48,136 L55,122 L48,110 L56,96 L54,74 L72,64 L100,42 L128,64 L146,74 L144,96 L152,110 L145,122 L152,136 L144,148 L150,162 L162,162 L169,148 L159,136 L169,122 L158,110 L168,96 L158,86 L154,54 L130,29 Z'],
    ['Rapado', 'M52,84 L51,54 L70,37 L130,37 L149,54 L148,84 Z', 'M50,80 L50,53 L70,37 L100,33 L130,37 L150,53 L150,80 L142,60 L122,54 L78,54 L58,60 Z']]],
  ['Expresión', [
    ['Analítica', 'M61,92 L91,92 L86,112 L66,112 Z', 'M64,84 L90,84 M110,84 L136,84', 95, 13],
    ['Neutra', 'M62,88 L90,88 L90,112 L62,112 Z', 'M66,80 L88,80 M112,80 L134,80', 93, 15],
    ['Determinada', 'M61,90 L91,97 L87,113 L66,113 Z', 'M62,79 L92,90 M108,90 L138,79', 98, 12],
    ['Cansada', 'M62,99 L91,99 L87,111 L66,111 Z M66,118 L86,118', 'M62,90 L88,83 M112,83 L138,90', 100, 9],
    ['Alerta', 'M60,84 L92,84 L89,114 L63,114 Z', 'M64,72 L88,74 M112,74 L136,72', 94, 9]]],
  ['Boca', [['Neutra', 'M90,130 L110,130'], ['Sonrisa', 'M86,126 Q100,138 114,126'], ['Seria', 'M88,133 Q100,126 112,133'], ['Sorpresa', 'M94,130 Q100,120 106,130 Q100,140 94,130 Z']]],
  ['Color del cabello', [['Platino', '#e8e8e8'], ['Carbón', '#34343c'], ['Carmesí', '#a3283a'], ['Ámbar', '#d99a2b'], ['Cobalto', '#2f5fb3'], ['Castaño', '#6b4226']]],
  ['Color del iris', [['Carbón', '#26262c'], ['Ámbar', '#d98e04'], ['Esmeralda', '#0e9f6e'], ['Carmesí', '#c81e3a'], ['Cian', '#0891b2']]],
  ['Departamento', [['Sistemas', AMBER], ['Control', '#ea580c'], ['Información', '#8b5cf6'], ['Seguridad', '#16a34a'], ['Bienestar', '#38bdf8']]]
];

export const encode = choice => choice.join('-');
export const shuffle = random => TRAITS.map(([, options]) => random.int(options.length));

/** Opciones que había al empezar. No se amplían con el catálogo: cambiarían el avatar de quien nunca eligió uno. */
const ORIGINAL = [6, 5, 4, 6, 5, 5];

/** Quien no ha creado su credencial recibe una estable, derivada de su cuenta. */
export function decode(code, accountId) {
  if (!/^[0-9](-[0-9]){5}$/.test(code ?? '')) {
    const random = new JavaRandom(hashCode(accountId));
    return ORIGINAL.map(count => random.int(count));
  }
  // Un cliente sin actualizar puede recibir una opción que todavía no conoce.
  return code.split('-').map((digit, trait) => Number(digit) < TRAITS[trait][1].length ? Number(digit) : 0);
}

export const describe = choice => choice.map((option, trait) => `${TRAITS[trait][0]}: ${TRAITS[trait][1][option][0]}`).join(', ');

/** Capas de atrás hacia delante: [trazado, relleno, borde, grosor, reflejada]. */
export function layers(choice) {
  const [hair, face, mouth, [, hairColor], [, iris], [, badge]] = choice.map((option, trait) => TRAITS[trait][1][option]);
  const grid = Array.from({ length: 9 }, (_, i) => `M${20 * (i + 1)},0 V200 M0,${20 * (i + 1)} H200`).join(' ');
  const eye = mirrored => [[face[1], '#f7f7f7', INK, 4, mirrored], [`M69,${face[3]} h14 v${face[4]} h-14 Z`, iris, INK, 2, mirrored]];
  return [
    ['M0,0 H200 V200 H0 Z', '#161616', 'none', 0], [grid, 'none', '#333333', 1], [hair[1], hairColor, INK, 5],
    ['M78,144 L122,144 L118,200 L82,200 Z', '#ececec', INK, 3], ['M93,152 L107,152 L112,184 L100,197 L88,184 Z', '#a32e38', INK, 3],
    ['M76,146 L92,200 L38,200 L48,162 Z M124,146 L108,200 L162,200 L152,162 Z', '#1f1c26', INK, 4],
    ['M50,170 L72,170 L70,184 L48,184 Z', badge, INK, 3],
    ['M58,46 L142,46 L150,62 L150,112 L138,134 L118,146 L82,146 L62,134 L50,112 L50,62 Z', '#e3b899', INK, 5],
    ...eye(false), ...eye(true), [mouth[1], choice[2] === 3 ? '#7a2a2a' : 'none', INK, 4],
    [hair[2], hairColor, INK, 5], [face[2], 'none', INK, 4], ['M3,3 H197 V197 H3 Z', 'none', AMBER, 6]
  ];
}
