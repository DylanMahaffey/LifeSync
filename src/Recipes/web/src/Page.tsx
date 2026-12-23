import { useEffect, type ReactNode } from "react";

/** What every page has: a title in the browser tab, and one main heading. */
export function Page({ heading, children }: { heading: string; children: ReactNode }) {
  useEffect(() => {
    document.title = heading === "LifeSync Recipes" ? heading : `${heading} - LifeSync Recipes`;
  }, [heading]);

  return (
    <main id="content">
      <h1 tabIndex={-1}>{heading}</h1>
      {children}
    </main>
  );
}
