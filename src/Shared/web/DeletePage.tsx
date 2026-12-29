import { useLayoutEffect, useRef, useState, type ReactNode } from "react";
import { Link, useNavigate } from "react-router";
import { Page } from "./Page";
import { readReason } from "./server";

interface DeletePageProps {
  /** What is being deleted, such as "recipe". The messages use this word. */
  thing: string;
  title: string;
  send: () => Promise<Response>;
  /** Where to go once it is gone. */
  next: string;
  /** Where to go when the person changes their mind. */
  back: string;
  /** What else the person should know first. */
  children?: ReactNode;
}

/** Returns what went wrong, or null when it is gone. */
async function remove(thing: string, send: () => Promise<Response>) {
  try {
    const response = await send();
    if (response.ok || response.status === 404) { // Not found means that it was already deleted.
      return null;
    }

    return response.status === 401
      ? `You've been signed out. Sign in again in another tab, then delete the ${thing} here.`
      : `The ${thing} wasn't deleted. ${await readReason(response)}`;
  } catch {
    return `The ${thing} wasn't deleted, because the server can't be reached. Check your connection and try again.`;
  }
}

/** Asks before deleting something, because it can't be brought back. */
export function DeletePage({ thing, title, send, next, back, children }: DeletePageProps) {
  const [failure, setFailure] = useState("");
  const [deleting, setDeleting] = useState(false);
  const alert = useRef<HTMLParagraphElement>(null);
  const navigate = useNavigate();

  // A layout effect, so that the message never shows without having focus.
  useLayoutEffect(() => { alert.current?.focus(); }, [failure]);

  const confirm = async () => {
    setFailure("");
    setDeleting(true);
    const problem = await remove(thing, send);
    if (problem === null) {
      await navigate(next, { replace: true });
    } else {
      setFailure(problem);
      setDeleting(false);
    }
  };

  return (
    <Page heading={`Delete ${title}?`} hasErrors={failure !== ""}>
      {failure && <p ref={alert} className="validation-summary-errors" role="alert" tabIndex={-1}>{failure}</p>}
      <p>The {thing} will be gone for good. This can't be undone.</p>
      {children}
      <div className="actions">
        <button type="button" className="button danger" disabled={deleting} onClick={() => { void confirm(); }}>
          {deleting ? "Deleting…" : `Delete ${thing}`}
        </button>
        <Link to={back} replace>Cancel</Link>
      </div>
    </Page>
  );
}
