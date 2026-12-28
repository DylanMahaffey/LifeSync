import { Outlet } from "react-router";
import { LandingPage } from "./LandingPage";
import { useUser } from "./user";

/** Shows the landing page in place of any page that needs someone to be signed in. */
export function SignedIn() {
  return useUser().name === null ? <LandingPage /> : <Outlet />;
}
