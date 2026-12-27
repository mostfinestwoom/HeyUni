/**
 * Mismo generador que java.util.Random: con la misma semilla da la misma secuencia que el prototipo.
 * Es un generador congruencial lineal de 48 bits; un Number no los multiplica sin perder precisión, por eso BigInt.
 */
const MULTIPLIER = 0x5DEECE66Dn, MASK = (1n << 48n) - 1n;

export class JavaRandom {
  #seed;
  constructor(seed) { this.#seed = (BigInt(seed) ^ MULTIPLIER) & MASK; }

  #next(bits) {
    this.#seed = (this.#seed * MULTIPLIER + 0xBn) & MASK;
    return Number(BigInt.asIntN(32, this.#seed >> BigInt(48 - bits)));
  }

  /** Entero entre 0 y bound - 1. */
  int(bound) {
    if ((bound & -bound) === bound) return Number((BigInt(bound) * BigInt(this.#next(31))) >> 31n);
    let bits, value;
    // Se descarta el tramo final incompleto; sin esto, los números bajos saldrían más.
    do { bits = this.#next(31); value = bits % bound; } while (bits - value + (bound - 1) > 0x7FFFFFFF);
    return value;
  }

  double() { return (this.#next(26) * 2 ** 27 + this.#next(27)) / 2 ** 53; }
}

/** Igual que String.hashCode de Java. */
export function hashCode(text) {
  let hash = 0;
  for (let i = 0; i < text.length; i++) hash = (Math.imul(31, hash) + text.charCodeAt(i)) | 0;
  return hash;
}
