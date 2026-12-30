# 7. Give every item a version 7 UUID

**Status:** in use since 23 December 2026

## Why

IDs are hard to change once data is stored and links are shared, so they should already work when an app runs on many
servers behind a load balancer.

A version 7 UUID is the current time followed by a large random part. That means:

- Any server can make one by itself. Nothing has to be shared or set up, and duplicates are too unlikely to plan for.
- New IDs sort after older ones, which keeps database indexes fast as tables grow.
- .NET and PostgreSQL support them without another package. User accounts already have them.

The rules:

- Every item that people create, such as a recipe or a workout, gets a version 7 UUID from the app that owns it.
- A page that adds an item may make its ID, and sends the same one when it tries again. So a lost answer doesn't lead to a
  second item. The server checks that it is a version 7 UUID from at most a day in the future, and that no one else's item
  has it. Recipes, logged workouts, day templates and programs work this way.
- The weeks of a program are the exception: the server makes their IDs, because the order of the IDs is the order of the
  weeks. The page says which week it shows as the last one. If there is already one after it, no week is added.
- Entity Framework makes one when a new item's `Guid` ID is left empty. Elsewhere, use `Guid.CreateVersion7()` and not
  `Guid.NewGuid()`, which is fully random.
- An ID is not a secret. Every request still checks that the person may see or change the item.
- To show items in order of time, store the time. IDs made in the same moment can sort either way.

Tables that belong to a library, such as OpenIddict's, keep the IDs that the library gives them.

## Other options

- **Snowflake IDs:** half the size, and also in order of time. But every running server needs its own number, and two
  servers with the same number can make the same ID. Clocks that jump back need handling too. JavaScript also rounds
  numbers that large, so they must be sent as text.
- **A service that hands out IDs:** no app could save anything while it is down, and every save would wait for it.
- **Numbers counted by the database:** small and simple, but anyone can guess the next one and see how many items exist.
- **Random UUIDs (version 4):** also unique without setup, but new rows land all over the index, which slows large
  tables.

## What it costs

- Each ID takes 16 bytes instead of 8, in its own table and wherever another table refers to it.
- When a page makes the ID, its time comes from that device's clock. A wrong clock can change the order of two workouts on
  the same day, and of the lists of day templates and programs. And when someone tries again after a lost answer, what they
  send replaces the item, also when they changed it somewhere else in between. Of a program it only replaces the name.
- An ID shows when its item was created. If that must stay private, the item needs a separate public ID.
- The IDs are long and awkward to read out or type.
