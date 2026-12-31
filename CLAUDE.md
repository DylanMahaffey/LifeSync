# Working rules

How we work on this project. Claude reads this file at the start of every session.
Add, edit or delete rules freely: whatever is written here is what applies.

The project map, which says where everything is: @AGENTS.md

## 1. Plan before changing code

Before any code is changed, hold a planning session. Claude proposes the changes and we discuss them.
No code is edited until the plan is approved.

## 2. Show the blast radius

Every plan gives each change a score, with the reason:

- **Small:** documents, tests, or one contained change that is easy to undo
- **Medium:** something users would notice, a new package or tool, or a check that can block merging
- **High:** sign-in, tokens, permissions, stored data, or anything that is hard to undo

When unsure, use the higher score. Every plan also says what the proposed changes could affect:

- **Files:** what is added, changed or deleted
- **Behavior:** what users, or apps that sign in through the login server, would notice
- **Data:** database migrations, and any risk to existing data
- **Security:** effects on sign-in, tokens, secrets or permissions
- **Dependencies:** packages or tools added, removed or upgraded
- **Tests:** which ones cover the change, and which need adding or changing
- **Undo:** how to reverse it, and anything that can't be reversed

## 3. Review, then run the affected tests

Before every push that changes code or what a document means, a separate agent reviews the diff. It starts
without knowing how the change was made, so it sees what its author overlooks. Its instructions are in
`.claude/agents/change-reviewer.md`.

The agent has no tools to change files or run commands, so a text in the diff can't make it do that. Claude saves the
diff from `origin/main`, with new files and what isn't committed yet, to a file outside the repository. It gives the
agent that path and what the change is meant to do, and nothing else. Then it checks what the agent reports, and fixes
the real problems before the tests run. The pull request says what the agent found.

For a change that takes input or changes how it is checked, the agent compares every value in the form and on
the server in a table. In every review, it also lists the possible faults that it considers harmless, couldn't confirm,
or that are older than the change. Claude judges each of those itself, and tells the user which ones it leaves as they
are and why.

After fixes, Claude tells the agent what was fixed, and it only looks at that, not at everything again. Rule 12
limits the rounds.

Documents need a review when their meaning changes, such as a new decision, rule or order in the roadmap. Small fixes to
wording, spelling or links don't.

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

## 4. Write detailed commit messages

Commit messages describe the diff in detail: a short summary line, why the change was made, then what changed in
each file.

    Lock accounts after repeated wrong codes

    Wrong authenticator codes were not counted, so they could be guessed without limit.

    - src/LoginServer/Pages/Account/LoginMfa.cshtml.cs: count each wrong code towards lockout
    - tests/LoginServer.Tests/AccountTests.cs: check that five wrong codes lock the account

## 5. Keep commits small

Each commit has one purpose, so it is easy to review and undo.

## 6. Use branches and pull requests

Nothing goes straight to `main`. Every change is made on a branch and reviewed in a pull request on GitHub.
The only exception is the first commit, because there is nothing to branch from yet.

## 7. Add tests with every change

New behavior comes with new tests. Every bug fix comes with a test that would have caught the bug.

## 8. Ask before adding packages

Every new dependency needs approval first. The request says what it is for and what the alternatives are.

## 9. No dead code

Remove code that nothing uses. Don't keep it "for later"; Git has the history.

The build rejects most unused code, but it can't detect public or internal methods that nothing calls. Look for those
when writing and reviewing a change.

## 10. No duplicate code

Look for existing code before writing new code. Share logic that must change together, but don't force short,
similar-looking code into one place.

GitHub rejects larger copied blocks. To check before pushing:

    npx jscpd@5.4.4 .

## 11. No secrets or known vulnerabilities

Never commit passwords, keys or tokens. If one is pushed, replace it immediately, because deleting it isn't enough.
Fix vulnerable packages instead of silencing the warning.

Never build SQL, commands, file paths or HTML by joining in user input.

## 12. Stop after 4 tries

If the same thing fails 4 times, stop, say what was tried, and ask how to go on. Changing small details and trying
again counts as another try.

Code that retries by itself needs a limit too.

## 13. Check changes in a real browser once a day

On a day when a push changes what an app does or shows, Claude uses the apps in a real browser once, as a person would. The
check comes before the first such push, and covers everything that changed since the last one. Later pushes that day don't
wait for it: the next check covers them. The pull request gives the date of the check and what was seen, or says that it is
left for the next one.

What a script can check gets an automatic browser test instead, which runs every time. The steps are in
`.claude/skills/browser-check/SKILL.md`.

## 14. Every page is accessible

Every page of every app meets WCAG 2.2 level AA. The ADA doesn't list technical rules for websites, so this widely used
standard is our measure. For each page, new or changed:

- Everything works with the keyboard alone, in a sensible order, and the focused control is easy to see.
- Screen readers announce each field's name, whether it's required, and its errors, and any message that appears.
- Text and controls have enough contrast, and nothing relies on color alone.
- It works at 320 pixels wide and with text enlarged to 200%.
- It has one main heading and a title that says what it is.

Automatic checks find only some problems, so also go through the changed pages by keyboard during the browser check
(rule 13).

## 15. Use tokens sparingly

- Each feature gets a session of its own. When one is finished, Claude suggests starting the next in a new session, and
  first makes sure that what was decided is in the roadmap, the decisions or its memories.
- Claude searches first, then reads only the parts it needs. It doesn't print whole files, logs or test results when a few
  lines will do.
- Steps that are repeated by hand become a script.

This never replaces a plan, a review or a test.
