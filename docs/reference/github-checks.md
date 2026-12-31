# GitHub checks: what GitHub checks, and how to run it yourself

On every pull request, [ci.yml](../../.github/workflows/ci.yml) builds, lints, runs every test, and checks the formatting,
copied code, secrets and npm packages. To check the formatting yourself:

    dotnet format Platform.slnx --verify-no-changes

The other checks have [workflows](../../.github/workflows) of their own.

## Copied code

GitHub checks every pull request for copied code. To run that check yourself:

    npx jscpd@5.4.4 .

It fails on any copied block of 75 or more tokens (words and symbols), which is roughly 10 to 15 lines. The limits
are in `.jscpd.json`.

## Page quality

GitHub runs [Lighthouse](https://github.com/GoogleChrome/lighthouse-ci) on every pull request. Accessibility or best
practices below 95 fails the check. Performance below 90 only warns, because GitHub's shared computers give uneven
scores. The pages and limits are in `lighthouserc.json`. To run it yourself (needs Chrome):

    node tests/temporary-apps.mjs npx @lhci/cli@0.18.0 autorun

## Load test

GitHub runs a [k6](https://k6.io) load test every Monday, or when you choose **Actions > Load test > Run workflow**. For
30 seconds, 20 people open the sign-in page over and over while 5 others keep signing in. It fails if more than 1% of
either goes wrong, or if 95% of requests aren't answered within 0.2 seconds (page) or 1.5 seconds (password). To run it
yourself, install k6, then:

    node tests/temporary-apps.mjs --for-load-tests k6 run tests/load/sign-in.js

## Code review

A separate Claude agent reviews each change before it is pushed. [Review and test](../workflow/03-review-and-test.md) says how.

Claude also reviews every pull request when it is opened, and comments on the lines it questions. It can only read the
code and comment. It can miss problems, so a person still reads every change. Close and reopen the pull request to get
another review.

GitHub blocks merging until every comment on a line of code is resolved. Click **Resolve conversation** once the problem
is fixed, or if you disagree with it. Nothing blocks merging before the review has finished, so wait for the check named
**Claude reviews the changes**.

Reviews use the owner's Claude subscription, through a token that lasts a year. To replace it, run `claude setup-token`
and save the result on GitHub as the secret `CLAUDE_CODE_OAUTH_TOKEN`, under
**Settings > Secrets and variables > Actions**.

## Security checks

- **Code:** the build rejects unsafe Entity Framework SQL and broken cryptography. On GitHub,
  [CodeQL](https://codeql.github.com) also follows user input through the C# and TypeScript code to find
  SQL injection, command injection, unsafe file paths and cross-site scripting. Results are in the repository's
  **Security** tab.
- **Packages:** every build fails if a .NET package, direct or indirect, has a known vulnerability, and GitHub runs
  `npm audit` for the React ones. npm packages can't run their own code when they are installed.
  All checks also run every Monday, to catch newly announced ones.
- **Secrets:** GitHub runs [Gitleaks](https://github.com/gitleaks/gitleaks) over the full history. It runs after a push,
  when a secret is already public, so replace any secret it finds. Deleting it isn't enough.
