import { Link } from "react-router";
import { Page } from "./Page";

export function NotFoundPage() {
  return (
    <Page heading="Page not found">
      <p>Check the address, or <Link to="/">go to the start page</Link>.</p>
    </Page>
  );
}
