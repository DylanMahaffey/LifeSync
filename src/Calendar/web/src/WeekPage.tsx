import { useToday } from "@lifesync/shared/dates";
import { Page } from "@lifesync/shared/Page";
import { Week } from "@lifesync/shared/Week";
import { sessionAddress, useWorkouts, type SessionDay, type Workouts } from "./workouts";

/** This week, from Monday to Sunday, with what the person planned and did in the workout app. */
export function WeekPage() {
  const today = useToday();
  const answer = useWorkouts(today);
  const workouts = typeof answer === "object" && "days" in answer ? answer : null;
  return (
    <Page heading="Your week">
      <div role="status"><Message answer={answer} /></div>
      <Week today={today}>
        {(date) => {
          const day = workouts?.days.find((found) => found.date === date);
          return workouts && day && <Sessions day={day} url={workouts.url} />;
        }}
      </Week>
    </Page>
  );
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

function Sessions({ day, url }: { day: SessionDay; url: Workouts["url"] }) {
  if (day.sessions.length === 0) {
    return <p className="summary">{day.isBeforeProgram ? "Nothing logged" : "Rest"}</p>;
  }

  return day.sessions.map((session, index) => (
    <p key={index} className="summary">{labels[session.status]}: <a href={sessionAddress(url, session)}>{session.title}</a></p>
  ));
}
