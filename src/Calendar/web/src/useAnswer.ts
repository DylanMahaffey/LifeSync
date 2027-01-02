import { useEffect, useState } from "react";

/** What the server answers at an address, or why there is no answer. */
export async function loadAnswer<T>(address: string): Promise<T | "signed out" | "unavailable"> {
  try {
    const response = await fetch(address);
    return response.ok ? (await response.json()) as T : response.status === 401 ? "signed out" : "unavailable";
  } catch {
    return "unavailable";
  }
}

/**
 * What the server answers at an address, which can take long. Never shows the answer of an earlier address. Without an
 * address, nothing is asked.
 * The function has to stay the same one each time.
 */
export function useAnswer<T>(address: string | null, load: (address: string) => Promise<T>): T | "loading" {
  const [loaded, setLoaded] = useState<{ address: string; answer: T }>();
  useEffect(() => {
    if (address === null) {
      return;
    }

    let isCurrent = true;
    void load(address).then((answer) => {
      if (isCurrent) {
        setLoaded({ address, answer });
      }
    });
    return () => { isCurrent = false; };
  }, [address, load]);
  return loaded !== undefined && loaded.address === address ? loaded.answer : "loading";
}
