import { useLayoutEffect, type ReactNode } from "react";

interface PageProps {
  heading: string;
  /** Whether a form on the page has errors. The title then says so first, for people who can't see them. */
  hasErrors?: boolean;
  children: ReactNode;
}

/** What every page has: a title in the browser tab, and one main heading. */
export function Page({ heading, hasErrors = false, children }: PageProps) {
  // A layout effect, so that the title and the heading always change together.
  useLayoutEffect(() => {
    const title = heading === "LifeSync Recipes" ? heading : `${heading} - LifeSync Recipes`;
    document.title = hasErrors ? `Error: ${title}` : title;
  }, [heading, hasErrors]);

  return (
    <main id="content">
      <h1 tabIndex={-1}>{heading}</h1>
      {children}
    </main>
  );
}
