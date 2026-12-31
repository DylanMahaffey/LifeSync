import { fireEvent, render, screen, within } from "@testing-library/react";
import { createMemoryRouter, RouterProvider } from "react-router";
import { vi } from "vitest";
import type { Numbers } from "./numbers";
import { routes } from "./routes";

type Answer = (request?: RequestInit) => Response;

export const push = { id: "1", title: "Push A", movements: ["Bench Press", "Dips", "Pushups"], updatedAtUtc: "2026-12-27T10:00:00Z" };

export const signedIn = () => Response.json({ name: "Ada Lovelace", username: "ada" });
export const signedOut = () => Response.json({ name: null, username: null });

interface SavedDay { weekday: number; dayId: string; numbers?: Numbers[] }

/** What the server says about the current program, apart from its weeks. */
export const myProgram = { id: "p1", name: "My program", isCurrent: true, usesKilograms: false, start: "2026-12-28", since: null as string | null, skippedUntil: null as string | null, changedDates: [] as { date: string; dayId: string }[] };

/** What the server answers about a program that started on a Monday. The IDs of its weeks are w1, w2 and so on. */
export const savedWeeks = (start: string, ...weeks: SavedDay[][]) => () =>
  Response.json({ ...myProgram, start, weeks: weeks.map((days, index) => ({ id: `w${String(index + 1)}`, days: days.map((day) => ({ numbers: [], ...day })) })) });

/** A program with one week. Numbers can be left out when a test isn't about them. */
export const savedProgram = (...days: SavedDay[]) => savedWeeks("2026-01-05", days);

/** The current program, when it has the week that was asked for. */
async function findWeek(url: string, program: Response | undefined) {
  const saved = (await program?.clone().json().catch(() => null)) as { weeks: { id: string }[] } | null | undefined;
  return saved?.weeks.some(({ id }) => url === `/api/program/weeks/${id}`) ? program : undefined;
}

/** Opens the app at an address, with what its server answers. */
export function open(address: string, me: Answer, answers: Record<string, Answer> = {}) {
  const all: Record<string, Answer> = { "/api/me": me, "/api/movements": () => Response.json(["Bulgarian split squat"]), "/api/days": () => Response.json([push]), "/api/program": savedProgram(), "/api/programs": () => Response.json([]), "/api/workouts": () => Response.json([]), "/api/days/1": () => Response.json(push), ...answers };
  vi.stubGlobal("fetch", vi.fn((url: string, request?: RequestInit) =>
    Promise.resolve().then(async () => all[url]?.(request) ?? (request ? undefined : await findWeek(url, all["/api/program"]?.())) ?? new Response(null, { status: 404 }))));
  const router = createMemoryRouter(routes, { initialEntries: [address] });
  render(<RouterProvider router={router} />);
  return router;
}

export const heading = (name: string) => screen.findByRole("heading", { level: 1, name });
export const press = (name: string) => { fireEvent.click(screen.getByRole("button", { name })); };
export const field = (label: string) => screen.getByLabelText<HTMLInputElement>(label);
export const type = (label: string, value: string) => { fireEvent.change(field(label), { target: { value } }); };

/** The card in the center of the start page. The others can't be used. */
export const card = () => within(document.querySelector<HTMLElement>(".carousel > ol > li:not([inert])") as HTMLElement);

/** What was sent to be added each time, with the ID that the page made for it. */
export const added = () => vi.mocked(fetch).mock.calls.filter(([, request]) => request?.method === "POST")
  .map(([, request]) => JSON.parse(request?.body as string) as { id: string } & Record<string, unknown>);

/** What was sent with this method: the address, and the content. */
export function sent(method: string) {
  const call = vi.mocked(fetch).mock.calls.find(([, request]) => request?.method === method);
  return call && [call[0], JSON.parse(call[1]?.body as string)];
}

/** The simulated browser can't open or close a popup yet. */
export function simulatePopups() {
  HTMLDialogElement.prototype.showModal = function showModal() { this.open = true; };
  HTMLDialogElement.prototype.close = function close() { this.open = false; this.dispatchEvent(new Event("close")); };
}
