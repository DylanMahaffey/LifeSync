import { Page } from "@lifesync/shared/Page";
import { useForm } from "@lifesync/shared/useForm";
import { getOwnJson } from "@lifesync/shared/user";
import { useLayoutEffect, useRef, useState } from "react";
import { Link, useLoaderData, useRevalidator, useSearchParams, type LoaderFunctionArgs } from "react-router";
import { ConnectAgain } from "./ConnectAgain";
import { ChooseCalendars, useCalendars } from "./GoogleCalendars";

interface GoogleState {
  /** Whether this server can connect to Google. */
  isAvailable: boolean;
  isConnected: boolean;
}

export const loadGoogle = ({ context }: LoaderFunctionArgs) => getOwnJson(context, "/api/google");

/** Connects Google Calendar, chooses which calendars show in the week, or disconnects it. */
export function GooglePage() {
  const { isAvailable, isConnected } = useLoaderData<GoogleState>();
  const [search] = useSearchParams();
  const [message, setMessage] = useState<"" | "withdrawn" | "not withdrawn">("");
  const { revalidate } = useRevalidator();
  const calendars = useCalendars(isConnected);
  const calendarStatus = typeof calendars === "object" ? calendars.status : calendars;
  const status = useRef<HTMLDivElement>(null);
  const showDisconnected = async (isWithdrawn: boolean) => {
    setMessage(isWithdrawn ? "withdrawn" : "not withdrawn");
    await revalidate();
    if (status.current) { // Google can be slow, and the person may have left the page.
      document.querySelector("h1")?.focus(); // Because the button is gone.
    }
  };

  // The server adds "failed" when the person comes back from Google without a connection, and "unreachable" when they tried
  // to connect again, but Google couldn't say whether the old connection still works. Neither counts once it works.
  const hasFailed = message === "" && (isConnected
    ? ["Expired", "unavailable"].includes(calendarStatus) && (search.has("failed") || search.has("unreachable"))
    : search.has("failed"));
  return (
    <Page heading="Google Calendar" hasErrors={hasFailed}>
      {hasFailed && <Failure isUnreachable={search.has("unreachable")} />}
      <div ref={status} role="status">
        {isConnected && <CalendarMessage status={calendarStatus} />}
        {!isConnected && message !== "" && <p>Google Calendar is disconnected.</p>}
        {!isConnected && message === "not withdrawn" && (
          <p>Google didn't confirm that LifeSync's access is withdrawn. To be sure, remove LifeSync from the <a href="https://myaccount.google.com/connections">connections of your Google Account</a>.</p>
        )}
      </div>
      {isConnected && calendarStatus === "Expired" && <ConnectAgain />}
      {isConnected && typeof calendars === "object" && calendars.status === "Connected" && <ChooseCalendars {...calendars} />}
      {isConnected ? <Disconnect onDisconnected={showDisconnected} /> : isAvailable ? <Connect /> : <p>Connecting to Google isn't set up here yet.</p>}
      <p><Link to="/">Back to your week</Link></p>
    </Page>
  );
}

function CalendarMessage({ status }: { status: string }) {
  switch (status) {
    case "loading":
      return <p>Loading your calendars…</p>;
    case "signed out":
      return <p>Your calendars don't show until you sign in again. <a href="/sign-in">Sign in</a></p>;
    case "Expired":
      return <p>LifeSync can no longer read your Google Calendar. Connect again to see your events.</p>;
    case "NotAvailable":
      return <p>Connecting to Google isn't set up here any more, so your events don't show.</p>;
    case "Connected":
      return <p>Google Calendar is connected.</p>;
    default:
      return <p>Your calendars can't be shown right now. Reload the page in a moment to try again.</p>;
  }
}

function Failure({ isUnreachable }: { isUnreachable: boolean }) {
  const alert = useRef<HTMLParagraphElement>(null);

  // A layout effect, so that the message never shows without having focus.
  useLayoutEffect(() => { alert.current?.focus(); }, []);

  return (
    <p ref={alert} className="validation-summary-errors" role="alert" tabIndex={-1}>
      {isUnreachable
        ? "Google couldn't be reached, so you aren't connected again yet. Try again in a moment."
        : "Google Calendar isn't connected. To connect it, try again, and allow LifeSync to see your events and your list of calendars."}
    </p>
  );
}

/** The form leaves the page, because Google asks for permission on its own. */
const Connect = () => (
  <>
    <p>Connect Google Calendar to see your events in your week. At first, only those of your main calendar show. After you connect, you can choose others, such as calendars that people share with you. LifeSync can only read your events and your list of calendars. It can't add, change or delete anything in Google.</p>
    <p>LifeSync stores its access to Google Calendar, encrypted, and which calendars you choose. It stores none of your events. You can disconnect at any time, which deletes all of this.</p>
    <form method="post" action="/google/connect" className="actions">
      <button className="button">Connect Google Calendar</button>
    </form>
  </>
);

function Disconnect({ onDisconnected }: { onDisconnected: (isWithdrawn: boolean) => Promise<void> }) {
  const { page: { form, failure, onSubmit }, saving } = useForm({
    thing: "choice",
    check: () => ({ content: null }),
    send: () => fetch("/api/google", { method: "DELETE" }),
    onSaved: (answer) => onDisconnected((answer as { isWithdrawn: boolean }).isWithdrawn),
  });
  return (
    <form ref={form} onSubmit={onSubmit}>
      {failure && <p className="validation-summary-errors" role="alert" tabIndex={-1}>{failure}</p>}
      <div className="actions">
        <button className="button secondary" disabled={saving}>{saving ? "Disconnecting…" : "Disconnect Google Calendar"}</button>
      </div>
    </form>
  );
}
