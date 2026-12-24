import { useLayoutEffect, useRef } from "react";
import { Link, Outlet, useLocation } from "react-router";
import { useUser } from "./user";

export function Layout() {
  const { name } = useUser();
  const { pathname } = useLocation();
  const previousPathname = useRef(pathname);

  // Browsers do this when they load a page, but not when the router changes it. Without it, people using a keyboard or
  // a screen reader wouldn't know that the page changed.
  useLayoutEffect(() => {
    if (previousPathname.current !== pathname) {
      previousPathname.current = pathname;
      document.querySelector("h1")?.focus();
    }
  }, [pathname]);

  return (
    <>
      {name !== null && (
        <>
          <a className="skip" href="#content">Skip to content</a>
          <header>
            <Link to="/">LifeSync Recipes</Link>
            <form method="post" action="/sign-out">
              <span>{name}</span>
              <button className="button secondary">Sign out</button>
            </form>
          </header>
        </>
      )}
      <Outlet />
    </>
  );
}
