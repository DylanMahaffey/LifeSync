// @vitest-environment jsdom
import { renderHook } from "@testing-library/react";
import { afterEach, expect, test, vi } from "vitest";
import { newId, useNewId } from "./ids";

afterEach(() => {
  vi.useRealTimers();
});

test("makes version 7 IDs that start with the time", () => {
  const before = Date.now();
  const ids = [newId(), newId()];
  const after = Date.now();

  expect(ids[0]).not.toBe(ids[1]);
  for (const id of ids) {
    expect(id).toMatch(/^[0-9a-f]{8}-[0-9a-f]{4}-7[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/);
    const time = parseInt(id.slice(0, 13).replace("-", ""), 16);
    expect(time).toBeGreaterThanOrEqual(before);
    expect(time).toBeLessThanOrEqual(after);
  }
});

test("keeps an ID until the clock turns out to have been more than a day ahead", () => {
  vi.useFakeTimers({ toFake: ["Date"], now: new Date(2026, 11, 30, 12) });
  const { result: { current: getId } } = renderHook(() => useNewId());
  const first = getId();
  vi.setSystemTime(new Date(2026, 11, 29, 12)); // The server still accepts an ID that is a day ahead.
  expect(getId()).toBe(first);

  vi.setSystemTime(new Date(2026, 11, 28, 12));
  const second = getId();
  expect(second).not.toBe(first);
  vi.setSystemTime(new Date(2027, 0, 30, 12));
  expect(getId()).toBe(second);
});

test("keeps an ID for each key", () => {
  const { result: { current: getId } } = renderHook(() => useNewId());
  const [first, other] = [getId(), getId("other")];
  expect(other).not.toBe(first);
  expect([getId(), getId("other")]).toEqual([first, other]);
});
