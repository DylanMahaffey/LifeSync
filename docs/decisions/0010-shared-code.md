# 10. Share the code that every app needs

**Status:** in use since 27 December 2026

## Why

The workout app needs the same sign-in, security headers, page serving and readable addresses as the recipe app. With a
copy in each app, a security fix could reach one and be forgotten in the other. So this code is in
[src/Shared](../../src/Shared), and each app includes it when it is built.

This fits [decision 6](0006-one-repository.md): apps still never call each other's code or read each other's data. Each
one gets its own copy of the shared code when it is built, so it can still be started, updated and stopped on its own.

These rules keep the shared code small:

- Code goes there only when a second app needs the same thing, and both should change together.
- It knows nothing about recipes, workouts or any app's database. An app passes in what is different, such as the name of
  its cookie.
- The login server doesn't use it. It signs people in itself, and its security headers are different on purpose.
- The sample app doesn't use it either, because it shows the smallest app that can sign in without our own code.

## Other options

- **A copy in each app:** apps could change freely, but every fix has to be made twice. The check for duplicate code
  refuses it too.
- **A package with version numbers:** each app could upgrade when it is ready. That helps when apps are in separate
  repositories, but here it adds a publishing step to every change.

## What it costs

- A mistake in the shared code affects every app that uses it, so the tests of all of them have to pass.
- An app that moves to its own repository has to take a copy, or the shared code has to become a package then.
