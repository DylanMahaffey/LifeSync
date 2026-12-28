import { Page } from "./Page";

export function ErrorPage() {
  return (
    <Page heading="Something went wrong">
      <p role="alert">Reload the page to try again.</p>
    </Page>
  );
}
