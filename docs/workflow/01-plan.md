# 1. Plan: agree on the change before making it

One job: a plan that the user approves. Rules 1, 2 and 8.

## Read first

- The request, and the `CONTEXT.md` of each area that it touches
- For a new feature: [the roadmap](../roadmap/CONTEXT.md), and the page of its app or topic there
- Before changing course on a big choice: the matching [decision](../decisions/README.md)

## Steps

1. Hold a planning session (rule 1). Claude proposes the changes and we discuss them.
2. Give each change a score, with the reason (rule 2). When unsure, use the higher score.
   - **Small:** documents, tests, or one contained change that is easy to undo
   - **Medium:** something users would notice, a new package or tool, or a check that can block merging
   - **High:** sign-in, tokens, permissions, stored data, or anything that is hard to undo
3. Say what the proposed changes could affect:
   - **Files:** what is added, changed or deleted
   - **Behavior:** what users, or apps that sign in through the login server, would notice
   - **Data:** database migrations, and any risk to existing data
   - **Security:** effects on sign-in, tokens, secrets or permissions
   - **Dependencies:** packages or tools added, removed or upgraded
   - **Tests:** which ones cover the change, and which need adding or changing
   - **Undo:** how to reverse it, and anything that can't be reversed
4. Ask for approval of every new dependency (rule 8). Say what it is for and what the alternatives are.

## Check

The user approves the plan. No code is edited before that. Next: [build](02-build.md).
