# 9. Keep a copy of the USDA's food data in the recipe app

**Status:** in use since 26 December 2026

## Why

Calculating a recipe's macros needs the calories, protein, carbs and fat of each ingredient, and what a cup or a clove of
it weighs. The US Department of Agriculture publishes this for free, without copyright.

- We use the data set **SR Legacy**. It is final since April 2018, so a copy never gets out of date.
- The copy is [foods.json](../../src/Recipes/Foods/foods.json), made by
  [make-foods.mjs](../../src/Recipes/Foods/make-foods.mjs). Baby food, fast food and restaurant dishes are left out,
  because they aren't ingredients. That leaves 7,027 foods.
- The app keeps the foods in memory and searches them there. They aren't in the database, because nobody changes them.
- A food keeps the USDA's number as its ID, and not a UUID as in [decision 7](0007-version-7-ids.md), because the food is
  theirs and not something that we store.

## Other options

- **Asking the USDA's service for each search:** always has their newest data. But it limits how often we may ask, needs
  a key, and macros would stop working whenever it does.
- **The USDA's newer set, Foundation:** measured more recently, but much smaller, and it had no values for olive oil.
- **The USDA's list of branded products:** has packaged foods, but it is far larger and changes all the time.

## What it costs

- The file adds 1.2 MB to the repository and to the app.
- Some foods are missing, such as mascarpone, and there are few branded products. People have to copy the macros
  of those from their label.
- The names are written for experts, such as "Oil, olive, salad or cooking", so the search has to make up for that.
