import { distinct, simplify } from "@lifesync/shared/text";
import listed from "./movements.json";

const mostSuggestions = 50;

/** Every movement to suggest: first those that the person has used, then the rest of the app's list. */
export function knownMovements(used: string[]) {
  const keys = new Set(used.map(simplify));
  return [...distinct(used), ...listed.filter((name) => !keys.has(simplify(name)))];
}

/**
 * The movements that have every word, in any order. People write these names in many ways, so "pushups", "push-up" and
 * "push up" all find the same ones.
 */
export function suggestMovements(typed: string, known: string[]) {
  const words = simplify(typed.trim()).split(/[\s-]+/).map((word) => word.replace(/s$/, ""));
  return known.filter((name) => {
    const joined = simplify(name).replace(/[\s-]/g, "");
    return name !== typed.trim() && words.every((word) => joined.includes(word));
  }).slice(0, mostSuggestions);
}
