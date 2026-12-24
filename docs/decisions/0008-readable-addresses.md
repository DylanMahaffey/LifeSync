# 8. Build web addresses from usernames and titles

**Status:** in use since 24 December 2026

## Why

People will share links to recipes, so the address should say whose recipe it is and what it is:
`/recipes/dylan/tomato-soup`. The version 7 UUID from [decision 7](0007-version-7-ids.md) is still the recipe's ID in
the database and for saving changes. The readable name is only for finding a recipe by its address.

- The name is made from the title. If the same person already used it, it gets a number: `tomato-soup-2`.
- When the title changes, the address follows it. Earlier addresses keep leading to the recipe, and none of that person's
  other recipes can take them over.
- Accents are left out of Latin letters. Titles in other alphabets keep their own letters.
- Usernames belong to the login server, so that every app uses the same one. Each app keeps a copy, updated when someone
  signs in. The email address stays private.
- People choose a username after their first sign-in, not while registering. Otherwise anyone could register with someone
  else's email address, and tell from whether the username was taken if that address already had an account.

## Other options

- **Only the UUID:** never changes, but says nothing, and is awkward to read out or type.
- **A name with a short code,** such as `tomato-soup-k3f9`: needs no list of earlier names, but is harder to read.
- **Only a short code:** short, but says nothing.
- **Display names instead of usernames:** two people can have the same one.

## What it costs

- Every address that a recipe has had is stored until the recipe is deleted.
- Usernames can't be changed yet. That would need the same list of earlier names, in every app.
- An address shows the recipe's title to anyone who sees the link, even while the recipe itself is private.
