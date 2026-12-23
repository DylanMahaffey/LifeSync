import { render, screen } from "@testing-library/react";
import { expect, test } from "vitest";
import { LandingPage } from "./LandingPage";

test("says what the app is and what it does", () => {
  render(<LandingPage />);

  expect(screen.getByRole("heading", { level: 1 }).textContent).toBe("LifeSync Recipes");
  expect(screen.getByRole("main").textContent).toContain("Keep your recipes in one place");
});
