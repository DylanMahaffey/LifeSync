// Makes src/movements.json from the Free Exercise DB, which is in the public domain. Only the names are kept. To use a
// newer version, download dist/exercises.json from https://github.com/yuhonas/free-exercise-db and run:
//
//     node src/Workouts/web/make-movements.mjs <exercises.json>
//
// The list in use was made on 27 December 2026, from version a304abf2afcf2d2e89db658431f2a1ae52b5ebf1.

import console from "node:console";
import { readFileSync, writeFileSync } from "node:fs";
import { join } from "node:path";
import process from "node:process";

const names = JSON.parse(readFileSync(process.argv[2], "utf8")).map(({ name }) => name).toSorted((a, b) => a.localeCompare(b, "en"));
writeFileSync(join(import.meta.dirname, "src/movements.json"), `${JSON.stringify(names, null, 2)}\n`);
console.log(`${names.length} movements`);
