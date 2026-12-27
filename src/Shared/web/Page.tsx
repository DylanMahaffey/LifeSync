import { useLayoutEffect, type ReactNode } from "react";
import { useApp } from "./app";

interface PageProps {
  heading: string;
  /** Whether a form on the page has errors. The title then says so first, for people who can't see them. */
  hasErrors?: boolean;
  children: ReactNode;
}

/** What every page has: a title in the browser tab, and one main heading. */
export function Page({ heading, hasErrors = false, children }: PageProps) {
  const { name } = useApp();

  // A layout effect, so that the title and the heading always change together.
  useLayoutEffect(() => {
    const title = heading === name ? heading : `${heading} - ${name}`;
    document.title = hasErrors ? `Error: ${title}` : title;
  }, [name, heading, hasErrors]);

  return (
    <main id="content">
      <h1 tabIndex={-1}>{heading}</h1>
      {children}
    </main>
  );
}
