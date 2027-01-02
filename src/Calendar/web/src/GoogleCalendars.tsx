import { sendJson } from "@lifesync/shared/server";
import { useForm } from "@lifesync/shared/useForm";
import { useLayoutEffect, useRef, useState } from "react";
import type { GoogleStatus } from "./googleEvents";
import { loadAnswer, useAnswer } from "./useAnswer";

interface CalendarChoice {
  id: string;
  name: string | null;
  isMain: boolean;
}

interface CalendarChoices {
  status: GoogleStatus;
  /** Empty unless the person is connected. */
  calendars: CalendarChoice[];
  /** Those that show in the week. Google can have stopped listing one of them. */
  chosenIds: string[];
}

/** The server has the same limit, in GoogleCalendars.cs. */
const most = 20;

/** The person's calendars at Google. Only asked for when they are connected. */
export const useCalendars = (isConnected: boolean) =>
  useAnswer(isConnected ? "/api/google/calendars" : null, loadAnswer<CalendarChoices>);

/** Takes focus, because the button can't have it while saving. */
function Saved({ children }: { children: string }) {
  const message = useRef<HTMLParagraphElement>(null);
  useLayoutEffect(() => { message.current?.focus(); }, []);
  return <p ref={message} tabIndex={-1}>{children}</p>;
}

/** Boxes to choose which calendars show in the week. */
export function ChooseCalendars({ calendars, chosenIds }: Omit<CalendarChoices, "status">) {
  const [chosen, setChosen] = useState(() => chosenIds.filter((chosenId) => calendars.some(({ id }) => id === chosenId)));
  const [stored, setStored] = useState(chosenIds);
  const [saved, setSaved] = useState("");
  const { page: { form, failure, onSubmit }, errors, saving } = useForm<{ ids: string[]; previousIds: string[] }>({
    thing: "choice",
    check: () => {
      setSaved("");
      return chosen.length > most
        ? { errors: { calendars: `Choose at most ${String(most)} calendars. You chose ${String(chosen.length)}.` } }
        : { content: { ids: chosen, previousIds: stored } };
    },
    send: (content) => sendJson("PUT", "/api/google/calendars", content),
    onSaved: (_, { ids }) => {
      setStored(ids);
      setSaved(ids.length === 0 ? "Saved. Your week shows no Google events." : "Saved. Your week shows the events of these calendars.");
    },
  });
  const choose = (id: string, isChosen: boolean) => {
    setSaved("");
    setChosen((before) => isChosen ? [...before, id] : before.filter((other) => other !== id));
  };

  return (
    <form ref={form} onSubmit={onSubmit}>
      {failure && <p className="validation-summary-errors" role="alert" tabIndex={-1}>{failure}</p>}
      {stored.some((chosenId) => calendars.every(({ id }) => id !== chosenId)) && (
        <p>A calendar you chose is no longer in your list at Google. Save your calendars to take it out of your week.</p>
      )}
      <fieldset>
        <legend>Calendars to show in your week</legend>
        {errors.calendars && <span id="calendars-error" className="field-validation-error">{errors.calendars}</span>}
        {calendars.map(({ id, name, isMain }) => (
          <label key={id} className="check">
            <input
              type="checkbox"
              checked={chosen.includes(id)}
              disabled={saving}
              onChange={(event) => { choose(id, event.target.checked); }}
              {...(errors.calendars && { "aria-invalid": true, "aria-describedby": "calendars-error" })}
            />
            <span>{name ?? "No name"}{isMain && " (your main calendar)"}</span>
          </label>
        ))}
      </fieldset>
      <div className="actions">
        <button className="button" disabled={saving}>{saving ? "Saving…" : "Save calendars"}</button>
      </div>
      {saved && <Saved>{saved}</Saved>}
    </form>
  );
}
