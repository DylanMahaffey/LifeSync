export function HomePage({ name }: { name: string }) {
  return (
    <main>
      <h1>Hello, {name}</h1>
      <p>Your recipes will appear here.</p>
      <form className="actions" method="post" action="/sign-out">
        <button className="button secondary">Sign out</button>
      </form>
    </main>
  );
}
