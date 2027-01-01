import { expect, test } from "vitest";

test("T009-AC-07: fails on purpose, to see that GitHub blocks the merge. Reverted in the next commit", () => {
  expect("this pull request").toBe("blocked");
});
