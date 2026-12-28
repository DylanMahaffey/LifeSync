import { fireEvent, render, screen } from "@testing-library/react";
import { createMemoryRouter, RouterProvider } from "react-router";
import { vi } from "vitest";
import type { Numbers } from "./numbers";
import { routes } from "./routes";

type Answer = (request?: RequestInit) => Response;

export const push = { id: "1", title: "Push A", movements: ["Bench Press", "Dips", "Pushups"], updatedAtUtc: "2026-12-27T10:00:00Z" };

export const signedIn = () => Response.json({ name: "Ada Lovelace", username: "ada" });
export const signedOut = () => Response.json({ name: null, username: null });

/** What the server answers about the week. Numbers can be left out when a test isn't about them. */
export const savedProgram = (...days: { weekday: number; dayId: string; numbers?: Numbers[] }[]) => () =>
  Response.json({ usesKilograms: false, days: days.map((day) => ({ numbers: [], ...day })) });

/** Opens the app at an address, with what its server answers. */
export function open(address: string, me: Answer, answers: Record<string, Answer> = {}) {
  const all: Record<string, Answer> = { "/api/me": me, "/api/movements": () => Response.json(["Bulgarian split squat"]), "/api/days": () => Response.json([push]), "/api/program": savedProgram(), "/api/workouts": () => Response.json([]), "/api/days/1": () => Response.json(push), ...answers };
  vi.stubGlobal("fetch", vi.fn((url: string, request?: RequestInit) =>
    Promise.resolve().then(() => all[url]?.(request) ?? new Response(null, { status: 404 }))));
  render(<RouterProvider router={createMemoryRouter(routes, { initialEntries: [address] })} />);
}

export const heading = (name: string) => screen.findByRole("heading", { level: 1, name });
export const press = (name: string) => { fireEvent.click(screen.getByRole("button", { name })); };
export const field = (label: string) => screen.getByLabelText<HTMLInputElement>(label);
export const type = (label: string, value: string) => { fireEvent.change(field(label), { target: { value } }); };

/** What was sent with this method: the address, and the content. */
export function sent(method: string) {
  const call = vi.mocked(fetch).mock.calls.find(([, request]) => request?.method === method);
  return call && [call[0], JSON.parse(call[1]?.body as string)];
}
