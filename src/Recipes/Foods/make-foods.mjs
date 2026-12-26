// Makes foods.json from the USDA's food data. It only has to run again if what is kept changes, because this data set is
// final. Download "SR Legacy" as CSV from https://fdc.nal.usda.gov/download-datasets/, unzip it, and run:
//
//     node src/Recipes/Foods/make-foods.mjs <unzipped folder>

import { readFileSync, writeFileSync } from "node:fs";
import { join } from "node:path";

const nutrients = { 1008: "calories", 1003: "protein", 1005: "carbs", 1004: "fat" };
const notIngredients = ["Baby Foods", "Fast Foods", "Restaurant Foods"];

/** Every value in these files is in quotes, and none contains a line break. */
function read(file) {
  const [names, ...rows] = readFileSync(join(process.argv[2], file), "utf8").replace("\uFEFF", "").trim().split(/\r?\n/)
    .map((line) => line.slice(1, -1).split('","').map((value) => value.replaceAll('""', '"')));
  return rows.map((row) => Object.fromEntries(names.map((name, index) => [name, row[index]])));
}

const skipped = new Set(read("food_category.csv").filter((row) => notIngredients.includes(row.description)).map((row) => row.id));
const foods = new Map(read("food.csv").filter((row) => !skipped.has(row.food_category_id)).map((row) => [row.fdc_id, {
  id: Number(row.fdc_id),
  name: row.description.replace(/\s*\(Includes foods for USDA's Food Distribution Program\)/, ""),
  weights: {},
}]));

for (const { fdc_id, nutrient_id, amount } of read("food_nutrient.csv")) {
  if (foods.has(fdc_id) && nutrient_id in nutrients) {
    foods.get(fdc_id)[nutrients[nutrient_id]] = Number(amount);
  }
}

// What one of something weighs. Ounces and pounds are left out because they are weights already, and so are the few
// rows whose amount is 0, because they don't say how much was weighed.
for (const { fdc_id, amount, modifier, gram_weight } of read("food_portion.csv")) {
  if (foods.has(fdc_id) && Number(amount) > 0 && !["oz", "lb"].includes(modifier)) {
    foods.get(fdc_id).weights[modifier] ??= Math.round(Number(gram_weight) / Number(amount) * 100) / 100;
  }
}

const lines = [...foods.values()].map(({ id, name, calories, protein, carbs, fat, weights }) =>
  JSON.stringify({ id, name, calories, protein, carbs, fat, weights }));
writeFileSync(new URL("foods.json", import.meta.url), `[\n${lines.join(",\n")}\n]\n`);
console.log(`${lines.length} foods`);
