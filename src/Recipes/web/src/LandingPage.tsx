import { Page } from "./Page";

export function LandingPage() {
  return (
    <Page heading="LifeSync Recipes">
      <p>Keep your recipes in one place and plan when to cook them.</p>
      <div className="actions">
        <a className="button" href="/sign-in">Sign in</a>
        <a className="button secondary" href="/create-account">Create an account</a>
      </div>
    </Page>
  );
}
