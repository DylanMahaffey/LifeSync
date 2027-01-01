import { useAnswer } from "./useAnswer";

/** An event in Google Calendar, with the dates and times where the person is. */
export interface GoogleEvent {
  title: string | null;
  url: string | null;
  firstDate: string;
  /** Such as 09:30:00. Null when it lasts whole days. Then there is no end time either. */
  startTime: string | null;
  lastDate: string;
  /** Midnight is the one after the last day. */
  endTime: string | null;
}

export interface GoogleWeek {
  /** Expired means that the person connected, but that the access no longer works. */
  status: "NotAvailable" | "NotConnected" | "Expired" | "Connected";
  events: GoogleEvent[];
}

async function load(address: string): Promise<GoogleWeek | "signed out" | "unavailable"> {
  try {
    const response = await fetch(address);
    return response.ok ? (await response.json()) as GoogleWeek : response.status === 401 ? "signed out" : "unavailable";
  } catch {
    return "unavailable";
  }
}

/** The events of the week that starts on a Monday. */
export const useGoogleEvents = (monday: string) =>
  useAnswer(`/api/google/events?from=${monday}&zone=${encodeURIComponent(Intl.DateTimeFormat().resolvedOptions().timeZone)}`, load);

const midnight = "00:00:00";
const describeTime = (time: string) => new Intl.DateTimeFormat("en", { timeStyle: "short" }).format(new Date(`2000-01-01T${time}`));

/** When an event is on, on one of its days, and what to sort it by. */
function describeDay({ firstDate, startTime, lastDate, endTime }: GoogleEvent, date: string) {
  if (startTime !== null && endTime !== null) {
    if (firstDate === lastDate) {
      const start = describeTime(startTime);
      return { time: startTime === endTime ? start : `${start} to ${describeTime(endTime)}`, order: startTime };
    }

    if (date === firstDate) {
      return { time: `From ${describeTime(startTime)}`, order: startTime };
    }

    if (date === lastDate && endTime !== midnight) {
      return { time: `Until ${describeTime(endTime)}`, order: midnight };
    }
  }

  return { time: "All day", order: "" };
}

/** The events of one day, with those of the whole day first. */
export const eventsOn = (events: GoogleEvent[], date: string) =>
  events.filter(({ firstDate, lastDate }) => firstDate <= date && date <= lastDate)
    .map((event) => ({ title: event.title ?? "No title", url: event.url, ...describeDay(event, date) }))
    .sort((one, other) => one.order < other.order ? -1 : one.order > other.order ? 1 : 0);
