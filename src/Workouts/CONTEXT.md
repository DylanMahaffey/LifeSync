# Workout app: a .NET server, with React pages in `web`

What it should do is in the [roadmap](../../docs/roadmap/workouts.md). On the server, each area has `...Endpoints.cs` for
requests and `...Input.cs` for limits.

| To change | Pages, in [web/src](web/src) | Server |
|---|---|---|
| Which address shows which page | `routes.tsx` | [Program.cs](Program.cs) |
| The start page, its cards and the calendar | `DashboardPage.tsx`, `DayCarousel.tsx`, `CalendarPage.tsx`, with the shared [Week.tsx](../Shared/web/Week.tsx) | |
| Changing one date, and what is planned on a date | `ChangeDayPage.tsx`, `sessions.ts`, `plannedDayId` in `program.ts` | [ChangedDateEndpoints.cs](ChangedDateEndpoints.cs) |
| Day templates | `DayForm.tsx`, `dayDraft.ts`, `days.ts`, `dayPages.tsx` | [DayEndpoints.cs](DayEndpoints.cs) |
| A program's weeks, and which week it is now | `ProgramPage.tsx`, `program.ts` | [ProgramEndpoints.cs](ProgramEndpoints.cs) |
| Listing, copying and switching programs | `programPages.tsx`, `programs.ts` | [SavedProgramEndpoints.cs](SavedProgramEndpoints.cs) |
| Sets, reps and weights | `NumbersPage.tsx`, `numbers.ts` | [NumbersInput.cs](NumbersInput.cs) |
| Which workouts someone can begin | `BeginPage.tsx`, `planWorkout` in `workouts.ts` | |
| Logging set by set | `LogPage.tsx`, `logging.ts` | [WorkoutEndpoints.cs](WorkoutEndpoints.cs) |
| Logging afterwards, correcting, showing | `WorkoutForm.tsx`, `workoutPages.tsx` | [WorkoutInput.cs](WorkoutInput.cs) |
| Progress on a movement | `ProgressCard.tsx`, `progressPages.tsx`, `progress.ts` | [ProgressEndpoints.cs](ProgressEndpoints.cs), with the rule for the best set in [BestSet.cs](BestSet.cs) |
| Missed sessions | `missed.ts`, `MissedCard.tsx`, `MissedPage.tsx` | [MissedEndpoints.cs](MissedEndpoints.cs) |
| The plus or minus after a program | `SuggestionMark.tsx`, `SuggestionPopup.tsx` | Rules in [Progression.cs](Progression.cs), when a program is finished in [Rounds.cs](Rounds.cs), logs in [SuggestionEndpoints.cs](SuggestionEndpoints.cs) |
| Goals | `GoalForm.tsx`, `goal.ts`, `goalPages.tsx` | [GoalEndpoints.cs](GoalEndpoints.cs) |
| Calories and protein | | [Nutrition.cs](Nutrition.cs), after [decision 13](../../docs/decisions/0013-calories-and-protein.md) |
| Body weight | `WeightCard.tsx`, `WeightPage.tsx`, `weight.ts` | [WeightEndpoints.cs](WeightEndpoints.cs), with the limits in [Weights.cs](Weights.cs) |
| What other apps can ask, such as the calendar | | [SessionEndpoints.cs](SessionEndpoints.cs), and the check of their tokens in [ServiceTokens.cs](ServiceTokens.cs) |
| Suggested movements | `movements.ts`, `MovementField.tsx`, `days.ts` | The person's own, in [DayEndpoints.cs](DayEndpoints.cs) |
| What is stored | | [Data](Data), then [add a migration](../../docs/reference/database.md) |

**Tests:** pages next to their file, the server in [tests/Workouts.Tests](../../tests/Workouts.Tests), and
`WorkoutsTests.cs` in the browser tests.

## Change these together

- **Limits:** the form and the server have the same ones, such as `goal.ts` and `GoalInput.cs`, or `weight.ts` and
  `Weights.cs`.
- **How many days ahead can be changed:** `daysAround` in `sessions.ts` and [ChangedDateInput.cs](ChangedDateInput.cs).
- **What other apps get:** `SessionDay` in [SessionEndpoints.cs](SessionEndpoints.cs), and `workouts.ts` in
  [the calendar](../Calendar/web/src/workouts.ts).
- **What is planned on a date, and from which day on:** `findSessions` in `sessions.ts`, `findMissed` in `missed.ts`, and
  [SessionEndpoints.cs](SessionEndpoints.cs).
- **How a weight is shown in the other unit:** `convertWeight` in `numbers.ts` and `Show` in [Weights.cs](Weights.cs).
- **What people agree to before anything about their body is stored:** `GoalForm.tsx` and `WeightPage.tsx`. Then raise
  the version in [agreement.ts](web/src/agreement.ts) and [Agreement.cs](Agreement.cs).

## Easy to get wrong

- A date can be changed without its program. To know what is planned on a date, use `findSessions` or `plannedDayId`, and
  not the weeks of the program.
- The build makes `wwwroot`. Change `web` instead.
- Each new address in `routes.tsx` must also be listed in `Program.cs`, and its page in the
  [accessibility tests](../../tests/CONTEXT.md).
- `web/src/movements.json` is made by a script. Search it instead of reading it whole.
