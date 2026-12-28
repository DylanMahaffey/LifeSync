import { Choice } from "@lifesync/shared/Field";
import { Page } from "@lifesync/shared/Page";
import type { Errors } from "@lifesync/shared/useForm";
import { useRef, useState } from "react";
import { Link, useLoaderData } from "react-router";
import { dayChoices } from "./days";
import { DayTemplates } from "./DayTemplates";
import { numbersAddress, saveChoice, weekdays, type Program } from "./program";

/** Where people build their week, out of day templates that they make on the same page. */
export function ProgramPage() {
  const { days, week } = useLoaderData<Program>();
  const [chosen, setChosen] = useState(week);
  const [errors, setErrors] = useState<Errors>({});
  const [news, setNews] = useState(""); // Tells people who can't see it whether a choice was saved.
  const saved = useRef(week);
  const choices = dayChoices("Rest", days);

  const choose = async (index: number, name: string, dayId: string) => {
    setChosen((now) => now.with(index, dayId));
    const problem = await saveChoice(index, dayId);
    setErrors((now) => ({ ...now, [name]: problem ?? undefined }));
    setNews(problem ?? `Saved. ${name} is now ${choices[dayId] ?? ""}.`);
    if (problem === null) {
      saved.current = saved.current.with(index, dayId);
    } else {
      // Shows what is really saved, unless the person has already chosen something else.
      setChosen((now) => (now[index] === dayId ? now.with(index, saved.current[index] ?? "") : now));
    }
  };

  return (
    <Page heading="Your program" hasErrors={Object.values(errors).some(Boolean)}>
      {days.length > 0 && (
        <>
          <h2>Your week</h2>
          <p>Choose what you do on each day. It is saved right away, and the week repeats until you change it. Then set the numbers: sets, reps and weights.</p>
          <div className="week-choices">
            {weekdays.map((name, index) => (
              <div key={name}>
                <Choice name={name} label={name} error={errors[name]} value={chosen[index] ?? ""} choices={choices} onChange={(dayId) => { void choose(index, name, dayId); }} />
                {chosen[index] && <Link to={numbersAddress(index)} aria-label={`Set the numbers for ${name}`}>Set the numbers</Link>}
              </div>
            ))}
          </div>
          <span className="unseen" aria-live="polite">{news}</span>
        </>
      )}
      <DayTemplates days={days} />
    </Page>
  );
}
