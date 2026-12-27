import { useApp } from "./app";
import { Page } from "./Page";

export function LandingPage() {
  const app = useApp();
  return (
    <Page heading={app.name}>
      <p>{app.description}</p>
      <div className="actions">
        <a className="button" href="/sign-in">Sign in</a>
        <a className="button secondary" href="/create-account">Create an account</a>
      </div>
    </Page>
  );
}
