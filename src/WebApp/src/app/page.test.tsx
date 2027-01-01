import { render, screen, waitFor } from "@testing-library/react";
import { expect, test } from "vitest";
import { fakeApi, loggedInAs, problem } from "@/testing/fakeApi";
import { router } from "@/testing/router";
import HomePage from "./page";

test.each([
  [loggedInAs("01012345678", "Customer"), "/customer"],
  [loggedInAs("Cairo-1", "Branch"), "/branch"],
  [loggedInAs("admin", "Admin"), "/admin"],
  [problem(401, "unauthorized"), "/login"],
])("How 4: the web app's own address leads to the right place (%#)", async (me, place) => {
  fakeApi({ "GET /api/me": me });

  render(<HomePage />);

  await waitFor(() => expect(router.replace).toHaveBeenCalledWith(place));
});

test("the web app's own address says so when the wallet can't be reached", async () => {
  fakeApi({});

  render(<HomePage />);

  expect((await screen.findByRole("alert")).textContent).toBe("The wallet can't be reached. Try again in a minute.");
});
