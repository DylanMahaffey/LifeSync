import type { ReactNode, RefObject, SubmitEvent } from "react";
import { Page } from "./Page";

interface FormPageProps {
  heading: string;
  form: RefObject<HTMLFormElement | null>;
  /** Why it couldn't be saved. Empty when nothing went wrong. */
  failure: string;
  hasErrors: boolean;
  onSubmit: (event: SubmitEvent) => void;
  children: ReactNode;
}

/** A page with a form. What useForm returns as "page" fills in everything but the heading. */
export function FormPage({ heading, form, failure, hasErrors, onSubmit, children }: FormPageProps) {
  return (
    <Page heading={heading} hasErrors={hasErrors}>
      <form ref={form} className="form" noValidate onSubmit={onSubmit}>
        {failure && <p className="validation-summary-errors" role="alert" tabIndex={-1}>{failure}</p>}
        {children}
      </form>
    </Page>
  );
}
