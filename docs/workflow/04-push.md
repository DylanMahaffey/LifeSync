# 4. Push: commit the change and open a pull request

One job: a pull request that is easy to review. Rules 4, 5, 6 and 15.

## Read first

- The change that passed [review and test](03-review-and-test.md), what the agent found, and which tests were run

## Steps

1. Commit in small steps (rule 5). Each commit has one purpose, so it is easy to review and undo.
2. Describe the diff in detail in each commit message (rule 4): a short summary line, why the change was made, then what
   changed in each file.

       Lock accounts after repeated wrong codes

       Wrong authenticator codes were not counted, so they could be guessed without limit.

       - src/LoginServer/Pages/Account/LoginMfa.cshtml.cs: count each wrong code towards lockout
       - tests/LoginServer.Tests/AccountTests.cs: check that five wrong codes lock the account

3. Push the branch and open a pull request (rule 6). It says what the agent found, which tests were run, and the date of
   the browser check with what was seen, or that it is left for the next one.
4. When the feature is finished, make sure that what was decided is in the roadmap, the decisions or Claude's memories.
   Then suggest starting the next feature in a new session (rule 15).

## Check

[GitHub's checks](../reference/github-checks.md) pass, the review there has finished, every comment on a line is resolved, and the user merges it.
