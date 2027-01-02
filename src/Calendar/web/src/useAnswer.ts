import { useEffect, useState } from "react";

/**
 * What the server answers at an address, which can take long. Never shows the answer of an earlier address.
 * The function has to stay the same one each time.
 */
export function useAnswer<T>(address: string, load: (address: string) => Promise<T>): T | "loading" {
  const [loaded, setLoaded] = useState<{ address: string; answer: T }>();
  useEffect(() => {
    let isCurrent = true;
    void load(address).then((answer) => {
      if (isCurrent) {
        setLoaded({ address, answer });
      }
    });
    return () => { isCurrent = false; };
  }, [address, load]);
  return loaded?.address === address ? loaded.answer : "loading";
}
