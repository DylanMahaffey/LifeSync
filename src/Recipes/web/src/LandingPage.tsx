export function LandingPage() {
  return (
    <main>
      <h1>LifeSync Recipes</h1>
      <p>Keep your recipes in one place and plan when to cook them.</p>
      <div className="actions">
        <a className="button" href="/sign-in">Sign in</a>
        <a className="button secondary" href="/create-account">Create an account</a>
      </div>
    </main>
  );
}
