# 11. Use one list of npm packages for every React app

**Status:** in use since 27 December 2026

## Why

The apps share React code, as [decision 10](0010-shared-code.md) says for the servers. React stops working when a page
has two copies of it, which happens when the shared code finds another one than the app does. So there is one list of
packages, in [package.json](../../package.json), and one `node_modules` folder, both at the top of the repository.

- This uses npm's own workspaces, so it needs no extra tool.
- Each app's `web` folder is a workspace. So is [src/Shared/web](../../src/Shared/web), which apps import as
  `@lifesync/shared`. It is never published.
- An app passes in its name, its description and its own pages. The shared code knows nothing about them.
- Every app gets the same version of React and of the tools, and an upgrade is made in one place.

## Other options

- **A list for each app:** apps could upgrade one at a time. But the shared code would need a trick to find the right copy
  of React, and the versions could drift apart.
- **Publishing the shared code as a package:** adds a step to every change, as decision 10 says.

## What it costs

- An upgrade reaches every app at once, so all their tests have to pass.
- An app that moves to its own repository needs its own list again.
