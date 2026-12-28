---
name: browser-check
description: Use the apps in a real browser, as a person would, before committing a change to what an app does or shows. Not needed for changes to documents, tests or GitHub checks alone.
---

# Browser check

The scripted browser tests only find what they were written to look for. This check looks for what they miss:
confusing wording, broken layout, dead ends.

1. Start a temporary copy of the apps in a terminal the user can see, and wait for `Ready`. It has its own empty
   database, so never use the user's running copy or their data.

       node tests/temporary-apps.mjs

2. In the browser, start at https://localhost:7211 (recipes), https://localhost:7311 (workouts) or
   https://localhost:7111 (sample app) and do what the change affects from start to finish. Make up a name,
   a password and an address ending in `@example.test`. Emails, with their links, are printed in the terminal.
3. Then try to break it: leave fields empty, enter wrong values, go back, reload, and open a link twice.
4. Go through each changed page with the keyboard only, including its errors. Check that you can always see where you
   are, and that nothing traps you (rule 14 in `CLAUDE.md`).
5. Look at each changed page at desktop and phone width. Check the browser console for new errors.
6. Press Ctrl+C in the terminal. Check that it removed its database: `docker ps` should not list it.
7. Say in the pull request which steps were done and what was seen, including anything that looked wrong.

If something is wrong, stop before committing. Add a scripted test that catches it, fix it, and check again. Rule 12
in `CLAUDE.md` limits the tries. If no browser is available, say that the check was not done.
