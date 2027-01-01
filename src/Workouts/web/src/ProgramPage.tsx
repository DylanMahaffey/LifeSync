import { weekdays } from "@lifesync/shared/dates";
import { DeletePage } from "@lifesync/shared/DeletePage";
import { Choice } from "@lifesync/shared/Field";
import { NotFoundPage } from "@lifesync/shared/NotFoundPage";
import { Page } from "@lifesync/shared/Page";
import { useForm, type Errors } from "@lifesync/shared/useForm";
import { useRef, useState } from "react";
import { Link, Navigate, useLoaderData, useNavigate, useRevalidator } from "react-router";
import { dayChoices } from "./days";
import { DayTemplates } from "./DayTemplates";
import { isTimedPlan } from "./numbers";
import { addWeek, deleteWeek, mostWeeks, numbersAddress, saveChoice, setCurrentWeek, useWeek, weekAddress, type Program, type Week } from "./program";
import { switchProgram } from "./programs";
import { SuggestionMark } from "./SuggestionMark";
import { suggestionsFor, turnSuggestions, type loadSuggestedProgram, type Suggestions } from "./suggestions";

/**
 * Where people build their weeks, one at a time, out of day templates that they make on the same page. When the week has
 * been deleted, such as in another tab, it opens the current one.
 */
export function ProgramPage() {
  const { program, suggestions } = useLoaderData<typeof loadSuggestedProgram>();
  const shown = useWeek(program);
  return shown ? <WeekPage key={shown.week.id} program={program} suggestions={suggestions} {...shown} /> : <Navigate to="/program" replace />;
}

interface WeekPageProps {
  program: Program;
  suggestions: Suggestions | null;
  week: Week;
  /** The place of the week in the program, from 0. */
  index: number;
  /** The place of the week that has today. Null when this isn't the current program. */
  current: number | null;
}

function WeekPage({ program: { id: programId, name: programName, days, weeks }, suggestions, week, index, current }: WeekPageProps) {
  const [chosen, setChosen] = useState(() => week.days.map(({ dayId }) => dayId));
  const [errors, setErrors] = useState<Errors>({});
  const [news, setNews] = useState(""); // Tells people who can't see it whether a choice was saved.
  const saved = useRef(chosen);
  const title = useRef<HTMLHeadingElement>(null);
  const navigate = useNavigate();
  const { revalidate } = useRevalidator();
  const { page: { form, failure, onSubmit }, saving } = useForm({
    thing: "week",
    check: (button) => ({ content: button }),
    send: (button) => {
      switch (button) {
        case "add": return addWeek(programId, weeks.at(-1)?.id);
        case "switch": return switchProgram(programId);
        case "suggest": return turnSuggestions(!suggestions?.isOn);
        default: return setCurrentWeek(week.id);
      }
    },
    onSaved: async (answer, button) => {
      if (button === "add") {
        await navigate(weekAddress((answer as { id: string }).id));
      } else {
        await revalidate();
        if (button === "suggest") {
          setNews(`Suggestions are now ${suggestions?.isOn ? "off" : "on"}.`);
        }

        title.current?.focus(); // Because the button is gone, or can't have it while saving.
      }
    },
  });
  const choices = dayChoices("Rest", days);
  const number = String(index + 1);
  const hasMore = weeks.length > 1;
  const isWaiting = current === null; // Until the person switches to this program.
  const isCurrent = index === current;

  const choose = async (weekday: number, name: string, dayId: string) => {
    setChosen((now) => now.with(weekday, dayId));
    const problem = await saveChoice(week.id, weekday, dayId);
    setErrors((now) => ({ ...now, [name]: problem ?? undefined }));
    setNews(problem ?? `Saved. ${name} is now ${choices[dayId] ?? ""}.`);
    if (problem === null) {
      saved.current = saved.current.with(weekday, dayId);
    } else {
      // Shows what is really saved, unless the person has already chosen something else.
      setChosen((now) => (now[weekday] === dayId ? now.with(weekday, saved.current[weekday] ?? "") : now));
    }
  };

  return (
    <Page heading={hasMore ? `${programName}: week ${number}` : programName} hasErrors={failure !== "" || Object.values(errors).some(Boolean)}>
      <p><Link to="/programs">All programs</Link></p>
      {(days.length > 0 || hasMore || isWaiting) && (
        <>
          {hasMore && (
            <nav aria-label="Weeks">
              <ul className="weeks">
                {weeks.map(({ id }, place) => (
                  <li key={id}><Link to={weekAddress(id)} aria-current={place === index ? "page" : undefined}>Week {place + 1}{place === current && " (now)"}{suggestions?.days.some(({ weekId }) => weekId === id) && ", with suggestions"}</Link></li>
                ))}
              </ul>
            </nav>
          )}
          <h2 ref={title} tabIndex={-1}>{hasMore ? `Week ${number} of ${String(weeks.length)}${isCurrent ? ", the current week" : ""}` : "Your week"}</h2>
          <p>
            Choose what you do on each day. It is saved right away. Then set the numbers: sets, reps and weights.
            {hasMore ? " The next week starts every Monday, and after the last one it is week 1 again." : " The week repeats, unless you add another one."}
          </p>
          <div className="week-choices">
            {weekdays.map((name, weekday) => (
              <div key={name}>
                <Choice name={name} label={name} error={errors[name]} value={chosen[weekday] ?? ""} choices={choices} onChange={(dayId) => { void choose(weekday, name, dayId); }} />
                {chosen[weekday] && <Link to={numbersAddress(week.id, weekday)} aria-label={`Set the numbers for ${name}`}>Set the numbers</Link>}
                {suggestionsFor(suggestions, week.id, weekday, chosen[weekday] ?? "").map((suggestion, place) => suggestion && (
                  <SuggestionMark key={place} suggestion={suggestion} isTimed={isTimedPlan(week.days[weekday]?.numbers[place])} name={days.find(({ id }) => id === chosen[weekday])?.movements[place] ?? ""} />
                ))}
              </div>
            ))}
          </div>
          <span className="unseen" aria-live="polite">{news}</span>
          <form ref={form} onSubmit={onSubmit}>
            {failure && <p className="validation-summary-errors" role="alert" tabIndex={-1}>{failure}</p>}
            {isWaiting && <p>This isn't your current program. When you switch to it, it starts with week 1 this week. The other one is kept.</p>}
            <div className="actions">
              {isWaiting && <button className="button" value="switch" disabled={saving}>Switch to this program</button>}
              {!isWaiting && !isCurrent && <button className="button secondary" value="current" disabled={saving}>Make this the current week</button>}
              {weeks.length < mostWeeks && <button className="button secondary" value="add" disabled={saving}>Add a week</button>}
              {!isWaiting && suggestions && <button className="button secondary" value="suggest" disabled={saving}>Turn {suggestions.isOn ? "off" : "on"} suggestions</button>}
              {hasMore && <Link to={`${weekAddress(week.id)}/delete`}>Delete week {number}</Link>}
            </div>
            {weeks.length < mostWeeks && <p>A new week starts as a copy of {hasMore ? "the last one" : "this one"}, with its numbers.</p>}
            {!isWaiting && suggestions && <p>{suggestions.isOn ? "After" : "With suggestions on, after"} {hasMore ? "the last week" : "each week"}, your logged workouts say which movements are ready for more, and which need less.</p>}
          </form>
        </>
      )}
      <DayTemplates days={days} />
    </Page>
  );
}

export function DeleteWeekPage() {
  const program = useLoaderData<Program>();
  const shown = useWeek(program);
  if (!shown || program.weeks.length === 1) {
    return <NotFoundPage />;
  }

  const { week, index } = shown;
  const stays = program.weeks[index === 0 ? 1 : index - 1] ?? week;
  return (
    <DeletePage thing="week" title={`week ${String(index + 1)}`} send={() => deleteWeek(week.id)} next={program.isCurrent ? "/program" : weekAddress(stays.id)} back={weekAddress(week.id)}>
      <p>Its sets, reps and weights are deleted too. Any weeks after it move up. Your day templates and past workouts stay.</p>
    </DeletePage>
  );
}
