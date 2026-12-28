import { useRef, useState, type SubmitEvent } from "react";
import { flushSync } from "react-dom";
import { readReasons } from "./server";

/** Messages by the name of the field they are about. */
export type Errors = Partial<Record<string, string>>;

interface FormOptions<T> {
  /** What is being saved, such as "recipe". The messages use this word. */
  thing: string;
  /** Returns what to save, or what is wrong with the fields. */
  check: () => { content: T } | { errors: Errors };
  send: (content: T) => Promise<Response>;
  /** Goes on with what the server answered. */
  onSaved: (answer: unknown) => void | Promise<void>;
}

/** Returns what the server answered, or a message about what went wrong. */
async function save(thing: string, send: () => Promise<Response>): Promise<{ answer: unknown } | string> {
  try {
    const response = await send();
    if (response.ok) {
      return { answer: await response.json() };
    }

    if (response.status === 409) {
      return `This ${thing} was changed somewhere else after you opened it, so your changes weren't saved. Open the ${thing} in another tab to see the newer version, and make your changes there.`;
    }

    if (response.status === 404) {
      return `This ${thing} has been deleted, so your changes can't be saved.`;
    }

    if (response.status === 401) {
      return `You've been signed out. Sign in again in another tab, then save the ${thing} here.`;
    }

    const reasons = response.status === 400 ? await readReasons(response) : [];
    return `The ${thing} wasn't saved. ${reasons.length > 0 ? reasons.join(" ") : "Try again in a moment."}`;
  } catch {
    return `The ${thing} wasn't saved, because the server can't be reached. Check your connection and try again.`;
  }
}

/** Checks and saves a form, and moves focus to the first problem. The page keeps what was typed until it is saved. */
export function useForm<T>({ thing, check, send, onSaved }: FormOptions<T>) {
  const [errors, setErrors] = useState<Errors>({});
  const [failure, setFailure] = useState("");
  const [saving, setSaving] = useState(false);
  const form = useRef<HTMLFormElement>(null);

  /** Makes a change, then moves focus to where the person will go on. */
  const changeAndFocus = (update: () => void, selector: string) => {
    flushSync(update);
    form.current?.querySelector<HTMLElement>(selector)?.focus();
  };

  const submit = async (event: SubmitEvent) => {
    event.preventDefault();
    const checked = check();
    if ("errors" in checked) {
      changeAndFocus(() => { setFailure(""); setErrors(checked.errors); }, "[aria-invalid]");
      return;
    }

    setErrors({});
    setFailure("");
    setSaving(true);
    const result = await save(thing, () => send(checked.content));
    if (typeof result === "string") {
      changeAndFocus(() => { setFailure(result); setSaving(false); }, "[role=alert]");
    } else {
      await onSaved(result.answer);
    }
  };

  const page = {
    form,
    failure,
    hasErrors: failure !== "" || Object.keys(errors).length > 0,
    onSubmit: (event: SubmitEvent) => { void submit(event); },
  };
  return { page, errors, saving, changeAndFocus };
}
