# 3. Review and test: find what the author overlooked

One job: a change that a separate agent has reviewed and that passes its tests. Rules 3 and 13.

## Read first

- The diff from `origin/main`
- On a day when a push changes what an app does or shows: the [browser check](../../.claude/skills/browser-check/SKILL.md)

## Review

Before every push that changes code or what a document means, a separate agent reviews the diff. It starts
without knowing how the change was made, so it sees what its author overlooks. Its instructions are in
[change-reviewer.md](../../.claude/agents/change-reviewer.md).

1. Save the diff from `origin/main`, with new files and what isn't committed yet, to a file outside the repository.
2. Give the agent that path and what the change is meant to do, and nothing else. It has no tools to change files or run
   commands, so a text in the diff can't make it do that.
3. Check what the agent reports, and fix the real problems before the tests run. The pull request says what the agent
   found.
4. Judge each possible fault in its last list too: those that it considers harmless, couldn't confirm, or that are older
   than the change. Tell the user which ones stay as they are and why.
5. After fixes, tell the agent what was fixed. It only looks at that, not at everything again. Rule 12 limits the rounds.

For a change that takes input or changes how it is checked, the agent compares every value in the form and on the server
in a table.

Documents need a review when their meaning changes, such as a new decision, rule or order in the roadmap. Small fixes to
wording, spelling or links don't.

## Test

Every test that a change can affect passes before it is committed:

| Change | Tests |
|---|---|
| One app | Its React tests, its test project, its browser tests, and the accessibility tests of its pages |
| Shared code, sign-in, packages, settings, or test helpers | Everything |
| Only documents | None |

When unsure, run everything:

    dotnet test --solution Platform.slnx
    npm test

For one app, such as the workout app:

    npm test --workspace src/Workouts/web
    dotnet test --project tests/Workouts.Tests
    dotnet test --project tests/EndToEnd.Tests --filter-method "*.WorkoutsTests.*" "*.Workout_*"

Docker must be running for the `dotnet` tests. GitHub runs every test on each pull request, and nothing is merged until
they all pass. The pull request says which tests were run before the push.

## Use it in a browser once a day

On a day when a push changes what an app does or shows, Claude uses the apps in a real browser once, as a person would. The
check comes before the first such push, and covers everything that changed since the last one. Later pushes that day don't
wait for it: the next check covers them. The pull request gives the date of the check and what was seen, or says that it is
left for the next one.

What a script can check gets an automatic browser test instead, which runs every time.

## Check

The agent has no real problems left, the tests pass, and the browser check is done or left for the next one. Next: [push](04-push.md).
