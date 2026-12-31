# 2. Build: make the approved change

One job: code and tests that do what the plan says, on a branch. Rules 6, 7, 9, 10, 11, 12 and 14.

## Read first

- The approved plan, and the `CONTEXT.md` of each area that it touches
- For a page: [accessibility](../reference/accessibility.md) (rule 14)
- For stored data: [database](../reference/database.md)

## Steps

1. Make a branch from the latest `main` (rule 6). Nothing goes straight to `main`. The only exception is the first commit,
   because there is nothing to branch from yet.
2. Look for existing code before writing new code (rule 10). Share logic that must change together, but don't force short,
   similar-looking code into one place.
3. Add tests with the change (rule 7). New behavior comes with new tests. Every bug fix comes with a test that would have
   caught the bug.
4. Remove code that nothing uses (rule 9). Don't keep it "for later"; Git has the history. The build rejects most unused
   code, but it can't detect public or internal methods that nothing calls. Look for those when writing and reviewing a
   change.
5. Keep it safe (rule 11):
   - Never commit passwords, keys or tokens. If one is pushed, replace it immediately, because deleting it isn't enough.
   - Fix vulnerable packages instead of silencing the warning.
   - Never build SQL, commands, file paths or HTML by joining in user input.
6. If the same thing fails 4 times, stop, say what was tried, and ask how to go on (rule 12). Changing small details and
   trying again counts as another try. Code that retries by itself needs a limit too.

## Check

The build passes, the formatting is right, and there is no copied code. GitHub rejects larger copied blocks:

    dotnet build Platform.slnx
    npm run lint
    dotnet format Platform.slnx --verify-no-changes
    npx jscpd@5.4.4 .

Next: [review and test](03-review-and-test.md).
