import { DeletePage } from "@lifesync/shared/DeletePage";
import { Field } from "@lifesync/shared/Field";
import { FormPage } from "@lifesync/shared/FormPage";
import { NotFoundPage } from "@lifesync/shared/NotFoundPage";
import { Page } from "@lifesync/shared/Page";
import { useForm } from "@lifesync/shared/useForm";
import { useState } from "react";
import { Link, useLoaderData, useNavigate, useRevalidator } from "react-router";
import { checkOwnNumbers, deleteGoal, goals, hideGoal, numbersOf, saveOwnNumbers, writeCount, type Goal, type GoalState, type OwnDraft } from "./goal";

const describeProtein = ({ proteinFrom, proteinTo }: { proteinFrom: number; proteinTo: number }) =>
  proteinFrom === proteinTo ? `${String(proteinFrom)} g` : `${String(proteinFrom)} to ${String(proteinTo)} g`;

/** What the goal does to the calories, after the ones that are burned. */
const changes = {
  LoseWeight: (pace: Goal["pace"]) => `To lose weight at this pace, you eat ${pace === "Gentle" ? "250" : "500"} fewer.`,
  LoseFatBuildMuscle: () => "To lose fat and build muscle together, you eat about as much, with enough protein and regular training.",
  Maintain: () => "To stay as you are, you eat about as much.",
  BuildMuscle: () => "To build muscle, you eat about 10% more. Eating much more than that mostly adds fat.",
};

/** The numbers of someone's goal, and how they were calculated. */
export function GoalPage() {
  const goal = useLoaderData<Goal | null>();
  if (!goal) {
    return <NotFoundPage />;
  }

  const { kind, pace, calculated, lowestCalories, own } = goal;
  const { calories, ...protein } = numbersOf(goal);
  return (
    <Page heading={`Your goal: ${goals[kind]}`}>
      <ul className="cards">
        <li><h2>{writeCount(calories)} calories a day</h2></li>
        <li><h2>{describeProtein(protein)} of protein a day</h2></li>
      </ul>
      {(own.calories !== null || own.proteinFrom !== null) && (
        <p>You chose your own numbers. Calculated for you: {writeCount(calculated.calories)} calories and {describeProtein(calculated)} of protein.</p>
      )}
      <h2>How this is calculated</h2>
      <ul>
        <li>At rest, a body like yours burns about {writeCount(calculated.resting)} calories a day. With your activity, it's about {writeCount(calculated.burned)}.</li>
        <li>{changes[kind](pace)}{calculated.isLowest && ` That would be less than ${writeCount(lowestCalories)} calories, which needs a doctor's advice, so you get ${writeCount(lowestCalories)}.`}</li>
        <li>
          Protein is {calculated.proteinPerKilogramFrom} to {calculated.proteinPerKilogramTo} g for each kilogram of body weight, for {calculated.proteinWeight} kg.
          {calculated.isProteinWeightLower && " You weigh more, but at your height, that doesn't need more protein."}
        </li>
      </ul>
      <p>These are estimates, and not medical advice. Your weight over a few weeks says more. If it doesn't change as you want, change the numbers.</p>
      <div className="actions">
        <Link className="button secondary" to="/goal/numbers">Change the numbers</Link>
        <Link className="button secondary" to="/goal/edit">Change your goal</Link>
        <Link to="/goal/delete">Delete your goal</Link>
      </div>
    </Page>
  );
}

const text = (number: number | null) => String(number ?? "");

/** Lets people choose their own numbers, such as those from a dietitian. */
export function OwnNumbersPage() {
  const goal = useLoaderData<Goal | null>();
  return goal ? <OwnNumbersForm goal={goal} /> : <NotFoundPage />;
}

function OwnNumbersForm({ goal }: { goal: Goal }) {
  const { calculated, lowestCalories, own } = goal;
  const [draft, setDraft] = useState<OwnDraft>({ calories: text(own.calories), proteinFrom: text(own.proteinFrom), proteinTo: text(own.proteinTo) });
  const navigate = useNavigate();
  const { page, errors, saving } = useForm({
    thing: "goal",
    check: () => checkOwnNumbers(draft, lowestCalories),
    send: (numbers) => saveOwnNumbers(goal, numbers),
    onSaved: () => navigate("/goal", { replace: true }),
  });

  const numberField = (name: keyof OwnDraft, label: string) => (
    <Field name={name} label={label} hint={`Calculated: ${writeCount(calculated[name])}`} error={errors[name]}>
      {(attributes) => <input {...attributes} inputMode="numeric" value={draft[name]} onChange={(event) => { setDraft({ ...draft, [name]: event.target.value }); }} />}
    </Field>
  );

  return (
    <FormPage heading="Change your numbers" {...page}>
      <p>Leave a field empty to use the calculated number.</p>
      {numberField("calories", "Calories a day")}
      <div className="row">
        {numberField("proteinFrom", "Protein from (g)")}
        {numberField("proteinTo", "Protein to (g)")}
      </div>
      <div className="actions">
        <button className="button" disabled={saving}>{saving ? "Saving…" : "Save numbers"}</button>
        <Link to="/goal" replace>Cancel</Link>
      </div>
    </FormPage>
  );
}

export const DeleteGoalPage = () => (
  <DeletePage thing="goal" title="your goal" send={deleteGoal} next="/" back="/goal">
    <p>Your answers are deleted too: your year of birth, height, weight, activity, formula, and any numbers that you chose yourself. So is every weight that you logged. Your programs and workouts stay.</p>
  </DeletePage>
);

/** On the start page: the numbers of the goal, or else a question that goes away for good with "Not now". */
export function GoalCard({ state: { isHidden, goal } }: { state: GoalState }) {
  const { revalidate } = useRevalidator();
  const { page: { form, failure, onSubmit }, saving } = useForm({
    thing: "choice",
    check: () => ({ content: null }),
    send: hideGoal,
    onSaved: async () => {
      await revalidate();
      document.querySelector("h1")?.focus(); // Because the button is gone.
    },
  });
  if (goal) {
    const { calories, ...protein } = numbersOf(goal);
    return <p className="goal"><Link to="/goal">{goals[goal.kind]}</Link>: {writeCount(calories)} calories and {describeProtein(protein)} of protein a day</p>;
  }

  return isHidden ? null : (
    <section className="ask" aria-labelledby="ask-goal">
      <h2 id="ask-goal">What's your goal?</h2>
      <p>Get a number of calories and a range of protein that fit it.</p>
      <ul className="choices">
        {Object.entries(goals).map(([kind, name]) => <li key={kind}><Link className="button secondary" to={`/goal/edit?goal=${kind}`}>{name}</Link></li>)}
      </ul>
      <form ref={form} onSubmit={onSubmit}>
        {failure && <p className="validation-summary-errors" role="alert" tabIndex={-1}>{failure}</p>}
        <button className="button secondary" disabled={saving}>Not now</button>
      </form>
    </section>
  );
}
