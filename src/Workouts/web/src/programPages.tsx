import { DeletePage } from "@lifesync/shared/DeletePage";
import { Choice, Field } from "@lifesync/shared/Field";
import { FormPage } from "@lifesync/shared/FormPage";
import { useNewId } from "@lifesync/shared/ids";
import { NotFoundPage } from "@lifesync/shared/NotFoundPage";
import { Page } from "@lifesync/shared/Page";
import { useForm } from "@lifesync/shared/useForm";
import { useState, type ReactNode } from "react";
import { Link, useLoaderData, useNavigate } from "react-router";
import { weekAddress } from "./program";
import { addProgram, countWeeks, deleteProgram, longestName, renameProgram, type ProgramSummary } from "./programs";

/** Every program that someone made, with what they can do with each. */
export function ProgramsPage() {
  const programs = useLoaderData<ProgramSummary[]>();
  return (
    <Page heading="All programs">
      <p>Open a program to change it, or to switch to it. The current one says what you do on each day.</p>
      <p><Link className="button" to="/programs/new">Create a program</Link></p>
      <ul className="cards">
        {programs.map(({ id, name, isCurrent, weeks, firstWeekId }) => (
          <li key={id}>
            <h2><Link to={weekAddress(firstWeekId)}>{name}</Link></h2>
            <p>{isCurrent && "Current program, "}{countWeeks(weeks)}</p>
            <div className="links">
              <Link to={`/programs/${id}/edit`} aria-label={`Rename ${name}`}>Rename</Link>
              {!isCurrent && <Link to={`/programs/${id}/delete`} aria-label={`Delete ${name}`}>Delete</Link>}
            </div>
          </li>
        ))}
      </ul>
    </Page>
  );
}

interface NameFormProps {
  heading: string;
  startName?: string;
  send: (name: string) => Promise<Response>;
  /** Where to go once it is saved. */
  next: (answer: unknown) => string;
  /** What else the form asks for. */
  children?: ReactNode;
}

function NameForm({ heading, startName = "", send, next, children }: NameFormProps) {
  const [name, setName] = useState(startName);
  const navigate = useNavigate();
  const { page, errors, saving } = useForm({
    thing: "program",
    check: () => name.trim() === "" ? { errors: { name: "Enter a name." } } : { content: name },
    send,
    onSaved: (answer) => navigate(next(answer), { replace: true }), // So that Back doesn't lead to the form.
  });

  return (
    <FormPage heading={heading} {...page}>
      <Field name="name" label="Name" error={errors["name"]}>
        {(attributes) => <input {...attributes} required maxLength={longestName} value={name} onChange={(event) => { setName(event.target.value); }} />}
      </Field>
      {children}
      <div className="actions">
        <button className="button" disabled={saving}>{saving ? "Saving…" : "Save program"}</button>
        <Link to="/programs" replace>Cancel</Link>
      </div>
    </FormPage>
  );
}

export function AddProgramPage() {
  const programs = useLoaderData<ProgramSummary[]>();
  const [copyOf, setCopyOf] = useState("");
  const getId = useNewId();
  const choices = { "": "Don't copy", ...Object.fromEntries(programs.map(({ id, name }) => [id, name])) };
  return (
    <NameForm heading="Create a program" send={(name) => addProgram(getId(copyOf), name, copyOf)} next={(answer) => weekAddress((answer as { id: string }).id)}>
      <Choice name="copy" label="Copy another program" hint="Starts with all of its weeks and numbers, for you to change." error={undefined} value={copyOf} choices={choices} onChange={setCopyOf} />
    </NameForm>
  );
}

export function RenameProgramPage() {
  const program = useLoaderData<ProgramSummary | null>();
  return program ? (
    <NameForm key={program.id} heading={`Rename ${program.name}`} startName={program.name} send={(name) => renameProgram(program.id, name)} next={() => "/programs"} />
  ) : <NotFoundPage />;
}

export function DeleteProgramPage() {
  const program = useLoaderData<ProgramSummary | null>();
  return program ? (
    <DeletePage thing="program" title={program.name} send={() => deleteProgram(program.id)} next="/programs" back="/programs">
      <p>It has {countWeeks(program.weeks)}. The sets, reps and weights in it are deleted too. Your day templates and past workouts stay.</p>
    </DeletePage>
  ) : <NotFoundPage />;
}
