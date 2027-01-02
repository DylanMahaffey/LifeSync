/** For someone whose access ended. The form leaves the page, because Google asks for permission on its own. */
export const ConnectAgain = () => (
  <form method="post" action="/google/connect" className="actions">
    <button className="button">Connect Google Calendar again</button>
  </form>
);
