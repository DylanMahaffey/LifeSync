# 12. Keep a copy of the Free Exercise DB's names in the workout app

**Status:** in use since 27 December 2026

## Why

People shouldn't have to type every movement themselves. The
[Free Exercise DB](https://github.com/yuhonas/free-exercise-db) has 897 of them, and its license, the Unlicense, puts the
data in the public domain.

- The copy is [movements.json](../../src/Workouts/web/src/movements.json), made by
  [make-movements.mjs](../../src/Workouts/web/make-movements.mjs). It has every name, stretches included, and nothing else.
- The list is part of the page, so suggestions appear while typing without asking the server.
- A movement that someone uses is also saved in the database, once for each person, with an ID of its own. That way, a
  movement they typed themselves works the same as one from the list, and is suggested the next time.
- The pictures are left out. The project itself warns that those may not be in the public domain.

## Other options

- **[wger](https://wger.de):** has 989 exercises, but most of them have to be credited and shared under the same license.
- **A short list of our own:** cleaner names, but people would have to type far more movements themselves.
- **Asking a service for each search:** always up to date, but suggestions would stop working whenever it does.

## What it costs

- The list adds 25 KB to the page, before compression.
- Some common movements are missing, such as the Bulgarian split squat.
- Some names are clumsy, such as "Barbell Bench Press - Medium Grip".
- Counting sets for each muscle needs more of the data than the names. The script can add that later.
