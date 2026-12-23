import { useEffect, useState } from "react";
import { HomePage } from "./HomePage";
import { LandingPage } from "./LandingPage";

type State = { status: "loading" } | { status: "failed" } | { status: "ready"; name: string | null };

async function getName() {
  const response = await fetch("/api/me");
  if (!response.ok) {
    throw new Error(`The server answered ${String(response.status)}.`);
  }

  const user = (await response.json()) as { name: string | null };
  return user.name;
}

export function App() {
  const [state, setState] = useState<State>({ status: "loading" });

  useEffect(() => {
    getName().then(
      (name) => {
        setState({ status: "ready", name });
      },
      () => {
        setState({ status: "failed" });
      },
    );
  }, []);

  switch (state.status) {
    case "loading":
      return null;
    case "failed":
      return (
        <main>
          <div role="alert">
            <h1>Something went wrong</h1>
            <p>Reload the page to try again.</p>
          </div>
        </main>
      );
    case "ready":
      return state.name === null ? <LandingPage /> : <HomePage name={state.name} />;
  }
}
