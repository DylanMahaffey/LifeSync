import { useRef } from "react";

const day = 24 * 60 * 60 * 1000;

/** Makes a version 7 UUID: the time in milliseconds, then random digits. */
export function newId() {
  const time = Date.now().toString(16).padStart(12, "0");
  return `${time.slice(0, 8)}-${time.slice(8)}-7${crypto.randomUUID().slice(15)}`;
}

const readTime = (id: string) => parseInt(id.slice(0, 13).replace("-", ""), 16);

/**
 * For a form that adds something. Gives the same ID for every try to save, so that trying again after a lost answer doesn't
 * add it twice. The server refuses IDs from more than a day in the future, see src/Workouts/NewIdAttribute.cs. So there is a
 * new one when the person has corrected the clock of their device.
 */
export function useNewId() {
  const kept = useRef<string>(undefined);
  return () => {
    if (kept.current === undefined || readTime(kept.current) > Date.now() + day) {
      kept.current = newId();
    }

    return kept.current;
  };
}
