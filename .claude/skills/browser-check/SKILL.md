---
name: browser-check
description: Use the apps in a real browser, as a person would. Once a day, before the first push that changes what an app does or shows. Not needed for changes to documents, tests or GitHub checks alone.
---

# Browser check

The scripted browser tests only find what they were written to look for. This check looks for what they miss:
confusing wording, broken layout, dead ends.

It is done once a day (rule 13 in `AGENTS.md`). To see what to check, look in the latest pull requests for the date of the
last check, and at what changed in the apps since then. If the last one was today, stop here.

The automatic tests already check on every page that the keyboard reaches everything, that the focus is visible, and that
nothing is wider than 320 pixels. They also lose the server's answer when someone adds something. Don't repeat that by
hand.

1. Start a temporary copy of the apps in a terminal the user can see, and wait for `Ready`. It has its own empty
   database, so never use the user's running copy or their data.

       node tests/temporary-apps.mjs

2. In the browser, start at https://localhost:7211 (recipes), https://localhost:7311 (workouts),
   https://localhost:7411 (calendar) or https://localhost:7111 (sample app) and do what the changes affect from start to finish. Sign in with the
   account that the terminal shows next to `Ready`. Only make a new one to check signing up. Emails are printed there too.
   Do several steps in one call, and read the text of a page instead of taking a screenshot when the layout doesn't matter.
3. Then try to break it: leave fields empty, enter wrong values, go back, reload, and open a link twice.
4. Go through each changed page with the keyboard only, including its errors. Check that the order makes sense and that
   the focus goes where a person would look next (rule 14 in `AGENTS.md`).
5. Look at each page with a changed layout once at desktop and once at phone width, with text enlarged to 200%.
   Read the browser console at the end, because the tests ignore files that fail to load.
6. Press Ctrl+C in the terminal. Check that it removed its database: `docker ps` should not list it.
7. Say in the pull request on which date the check was done, which steps were done and what was seen, including anything
   that looked wrong.

If something is wrong, stop before pushing. Add a scripted test that catches it, fix it, and check again. Rule 12
in `AGENTS.md` limits the tries. If no browser is available, say that the check was not done.
