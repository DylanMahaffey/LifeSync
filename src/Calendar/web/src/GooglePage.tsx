import { Page } from "@lifesync/shared/Page";
import { useForm } from "@lifesync/shared/useForm";
import { getOwnJson } from "@lifesync/shared/user";
import { useLayoutEffect, useRef, useState } from "react";
import { Link, useLoaderData, useRevalidator, useSearchParams, type LoaderFunctionArgs } from "react-router";

interface GoogleState {
  /** Whether this server can connect to Google. */
  isAvailable: boolean;
  isConnected: boolean;
}

export const loadGoogle = ({ context }: LoaderFunctionArgs) => getOwnJson(context, "/api/google");

/** Connects the person's Google calendar, or disconnects it. */
export function GooglePage() {
  const { isAvailable, isConnected } = useLoaderData<GoogleState>();
  const [search] = useSearchParams();
  const [message, setMessage] = useState<"" | "withdrawn" | "not withdrawn">("");
  const { revalidate } = useRevalidator();
  const status = useRef<HTMLDivElement>(null);
  const showDisconnected = async (isWithdrawn: boolean) => {
    setMessage(isWithdrawn ? "withdrawn" : "not withdrawn");
    await revalidate();
    if (status.current) { // Google can be slow, and the person may have left the page.
      document.querySelector("h1")?.focus(); // Because the button is gone.
    }
  };

  // The server adds "failed" when the person comes back from Google without a connection, and "unreachable" when they tried
  // to connect again, but Google couldn't say whether the old connection still works.
  const hasFailed = message === "" && search.has(isConnected ? "unreachable" : "failed");
  return (
    <Page heading="Google Calendar" hasErrors={hasFailed}>
      {hasFailed && <Failure isConnected={isConnected} />}
      <div ref={status} role="status">
        {!isConnected && message !== "" && <p>Google Calendar is disconnected.</p>}
        {!isConnected && message === "not withdrawn" && (
          <p>Google didn't confirm that LifeSync's access is withdrawn. To be sure, remove LifeSync from the <a href="https://myaccount.google.com/connections">connections of your Google Account</a>.</p>
        )}
      </div>
      {isConnected ? <Connected onDisconnected={showDisconnected} /> : isAvailable ? <Connect /> : <p>Connecting to Google isn't set up here yet.</p>}
      <p><Link to="/">Back to your week</Link></p>
    </Page>
  );
}

function Failure({ isConnected }: { isConnected: boolean }) {
  const alert = useRef<HTMLParagraphElement>(null);

  // A layout effect, so that the message never shows without having focus.
  useLayoutEffect(() => { alert.current?.focus(); }, []);

  return (
    <p ref={alert} className="validation-summary-errors" role="alert" tabIndex={-1}>
      {isConnected
        ? "Google can't be reached, so you can't connect again right now. Try again from your week in a moment."
        : "Google Calendar isn't connected. To connect it, try again and allow LifeSync to see your events."}
    </p>
  );
}

/** The form leaves the page, because Google asks for permission on its own. */
const Connect = () => (
  <>
    <p>Connect Google Calendar to see the events of your main calendar in your week. LifeSync can only read them. It can't add, change or delete anything in Google.</p>
    <p>LifeSync stores its access to your calendar, encrypted, and none of your events. You can disconnect at any time, which deletes that access.</p>
    <form method="post" action="/google/connect" className="actions">
      <button className="button">Connect Google Calendar</button>
    </form>
  </>
);

function Connected({ onDisconnected }: { onDisconnected: (isWithdrawn: boolean) => Promise<void> }) {
  const { page: { form, failure, onSubmit }, saving } = useForm({
    thing: "choice",
    check: () => ({ content: null }),
    send: () => fetch("/api/google", { method: "DELETE" }),
    onSaved: (answer) => onDisconnected((answer as { isWithdrawn: boolean }).isWithdrawn),
  });
  return (
    <form ref={form} onSubmit={onSubmit}>
      <p>Google Calendar is connected. Your week shows the events of your main calendar, or says why it can't.</p>
      {failure && <p className="validation-summary-errors" role="alert" tabIndex={-1}>{failure}</p>}
      <div className="actions">
        <button className="button secondary" disabled={saving}>{saving ? "Disconnecting…" : "Disconnect Google Calendar"}</button>
      </div>
    </form>
  );
}
