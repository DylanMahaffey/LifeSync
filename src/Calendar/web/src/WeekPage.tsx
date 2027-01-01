import { useToday } from "@lifesync/shared/dates";
import { Page } from "@lifesync/shared/Page";
import { Week } from "@lifesync/shared/Week";

/** This week, from Monday to Sunday. */
export function WeekPage() {
  const today = useToday();
  return (
    <Page heading="Your week">
      <p>Your workouts and meals don't show here yet.</p>
      <Week today={today} />
    </Page>
  );
}
