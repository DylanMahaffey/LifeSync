import { addDays, describeDate, isDate, mondayOf, useToday } from "@lifesync/shared/dates";
import { NotFoundPage } from "@lifesync/shared/NotFoundPage";
import { Page } from "@lifesync/shared/Page";
import { Week } from "@lifesync/shared/Week";
import { Link, useParams } from "react-router";
import { ConnectAgain } from "./ConnectAgain";
import { eventsOn, useGoogleEvents, type GoogleEvent } from "./googleEvents";
import { sessionAddress, useWorkouts, type SessionDay, type Workouts } from "./workouts";

/**
 * Whether the workout app answers for a week. Its limits are in src/Shared/DateLimits.cs and src/Workouts/WeekInput.cs.
 * Change them together. It allows one day more, because it counts from its own date, and it can already be tomorrow where
 * the person is.
 */
const canShow = (monday: string, today: string) => monday >= "2000-01-01" && monday <= addDays(today, 365);

export function ThisWeekPage() {
  const today = useToday();
  return <WeekPage monday={mondayOf(today)} today={today} />;
}

/** The week of the date in the address. */
export function OtherWeekPage() {
  const today = useToday();
  const { date = "" } = useParams();
  const monday = mondayOf(date);
  return isDate(date) && canShow(monday, today) ? <WeekPage monday={monday} today={today} /> : <NotFoundPage />;
}

interface WeekPageProps {
  monday: string;
  today: string;
}

/** A week from Monday to Sunday, with what the person planned and did in the workout app, and their events in Google Calendar. */
function WeekPage({ monday, today }: WeekPageProps) {
  const isThisWeek = monday === mondayOf(today);
  const answer = useWorkouts(monday, today);
  const google = useGoogleEvents(monday);
  const googleStatus = typeof google === "object" ? google.status : google;
  const workouts = typeof answer === "object" && "days" in answer ? answer : null;
  return (
    <Page heading={isThisWeek ? "Your week" : `Week of ${describeDate(monday, "medium")}`}>
      <nav className="actions" aria-label="Weeks">
        <WeekLink monday={addDays(monday, -7)} today={today}>Previous week</WeekLink>
        {!isThisWeek && <WeekLink monday={mondayOf(today)} today={today}>This week</WeekLink>}
        <WeekLink monday={addDays(monday, 7)} today={today}>Next week</WeekLink>
      </nav>
      <div role="status">
        <Message answer={answer} />
        {googleStatus === "loading" && <p>Loading your events…</p>}
        {googleStatus === "unavailable" && <p>Your Google events can't be shown right now. Reload the page in a moment to try again.</p>}
        {googleStatus === "Expired" && <p>Your Google events don't show, because LifeSync can no longer read them. Connect again to see them.</p>}
        {typeof google === "object" && google.isIncomplete && (
          <p>Google can't find one of the calendars you chose, so its events don't show. <Link to="/google">Choose your calendars again</Link></p>
        )}
      </div>
      {googleStatus === "NotConnected" && (
        <p className="actions"><Link className="button" to="/google">Connect Google Calendar</Link></p>
      )}
      {googleStatus === "Expired" && <ConnectAgain />}
      <Week today={today} monday={monday}>
        {(date) => {
          const day = workouts?.days.find((found) => found.date === date);
          return (
            <>
              {workouts && day && <Sessions day={day} url={workouts.url} isThisWeek={isThisWeek} />}
              {typeof google === "object" && <Events events={google.events} date={date} />}
            </>
          );
        }}
      </Week>
      {["Connected", "Expired", "unavailable"].includes(googleStatus) && <p><Link to="/google">Google Calendar</Link></p>}
    </Page>
  );
}

/** Nothing for a week that can't be shown. This week has no date in its address, so that it stays this week. */
function WeekLink({ monday, today, children }: WeekPageProps & { children: string }) {
  return canShow(monday, today) && (
    <Link className="button secondary" to={monday === mondayOf(today) ? "/" : `/weeks/${monday}`}>{children}</Link>
  );
}

function Events({ events, date }: { events: GoogleEvent[]; date: string }) {
  return eventsOn(events, date).map(({ title, url, time }, index) => (
    <p key={index} className="summary">{time}: {url === null ? title : <a href={url}>{title}</a>}</p>
  ));
}

function Message({ answer }: { answer: ReturnType<typeof useWorkouts> }) {
  switch (answer) {
    case "loading":
      return <p>Loading your workouts…</p>;
    case "signed out":
      return <p>Your workouts don't show until you sign in again. <a href="/sign-in">Sign in</a></p>;
    case "unavailable":
      return <p>Your workouts can't be shown right now. Reload the page in a moment to try again.</p>;
    default:
      return "reason" in answer ? <p>Your workouts can't be shown. {answer.reason}</p>
        : answer.days.length === 0 ? <p>Your workouts show here once you plan them in the <a href={answer.url}>workout app</a>.</p>
        : null;
  }
}

const labels = { Planned: "Planned", Open: "Not finished", Done: "Done" };

interface SessionsProps {
  day: SessionDay;
  url: Workouts["url"];
  isThisWeek: boolean;
}

function Sessions({ day, url, isThisWeek }: SessionsProps) {
  if (day.sessions.length === 0) {
    return <p className="summary">{day.isBeforeProgram ? "Nothing logged" : "Rest"}</p>;
  }

  return day.sessions.map((session, index) => (
    <p key={index} className="summary">
      {labels[session.status]}:{" "}
      {/* The workout app has no page with the plan of another week. */}
      {session.workoutId === null && !isThisWeek ? session.title : <a href={sessionAddress(url, session)}>{session.title}</a>}
    </p>
  ));
}
