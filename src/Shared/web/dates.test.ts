import { expect, test } from "vitest";
import { addDays, countDays, describeDate, describeTime, isDate, mondayOf, writeDate } from "./dates";

test("reads and writes dates where the person is", () => {
  expect(writeDate(new Date(2026, 0, 5, 23, 59))).toBe("2026-01-05");
  expect(["2026-12-28", "2027-01-03"].map((date) => countDays("2026-12-28", date))).toEqual([0, 6]);
  expect(countDays("2026-12-28", "2026-12-20")).toBe(-8);
  expect(countDays("2026-01-05", "2026-11-09")).toBe(308); // The clocks change twice in between in many places.
  expect([addDays("2026-12-28", 7), addDays("2026-03-01", -1)]).toEqual(["2027-01-04", "2026-02-28"]);
  expect(describeDate("2026-12-28")).toBe("Monday, December 28, 2026");
  expect(["00:05", "18:30:00"].map((time) => describeTime(time).replace(/\s/, " "))).toEqual(["12:05 AM", "6:30 PM"]); // The space differs.
});

test("knows which texts are dates", () => {
  expect(["2026-12-28", "2028-02-29"].every(isDate)).toBe(true);
  expect(["", "tomorrow", "2026-2-3", "2026-02-30", "2027-02-29", "2026-12-28T10:00"].some(isDate)).toBe(false);
});

test("finds the Monday of a week, also from its last day and in another year", () => {
  expect(["2026-12-28", "2026-12-31", "2027-01-03", "2027-01-04"].map(mondayOf)).toEqual(["2026-12-28", "2026-12-28", "2026-12-28", "2027-01-04"]);
});
