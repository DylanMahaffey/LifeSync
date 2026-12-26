/** Leaves out what people often type differently: capitals, apostrophes, and accents on Latin letters, as in Slugs.cs. */
export const simplify = (text: string) =>
  text.normalize("NFD").toLowerCase().replace(/['’]/g, "").replace(/([a-z])\p{M}+/gu, "$1").normalize();

/** Whether a text has every word, in any order. Parts of words count, so "tomato" finds "tomatoes". */
export function hasWords(text: string, words: string) {
  const simplified = simplify(text);
  return simplify(words).split(/\s+/).every((word) => simplified.includes(word));
}
