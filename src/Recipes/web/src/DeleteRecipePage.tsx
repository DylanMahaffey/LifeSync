import { NotFoundPage } from "@lifesync/shared/NotFoundPage";
import { Page } from "@lifesync/shared/Page";
import { useLayoutEffect, useRef, useState } from "react";
import { Link, useLoaderData, useNavigate } from "react-router";
import { deleteRecipe, recipeAddress, recipesAddress, type Recipe } from "./recipes";

/** Returns what went wrong, or null when the recipe is gone. */
async function remove(id: string) {
  try {
    const response = await deleteRecipe(id);
    if (response.ok || response.status === 404) { // Not found means that it was already deleted.
      return null;
    }

    return response.status === 401
      ? "You've been signed out. Sign in again in another tab, then delete the recipe here."
      : "The recipe wasn't deleted. Try again in a moment.";
  } catch {
    return "The recipe wasn't deleted, because the server can't be reached. Check your connection and try again.";
  }
}

/** Asks before deleting, because a deleted recipe can't be brought back. */
export function DeleteRecipePage() {
  const recipe = useLoaderData<Recipe | null>();
  const [failure, setFailure] = useState("");
  const [deleting, setDeleting] = useState(false);
  const alert = useRef<HTMLParagraphElement>(null);
  const navigate = useNavigate();

  // A layout effect, so that the message never shows without having focus.
  useLayoutEffect(() => { alert.current?.focus(); }, [failure]);

  if (!recipe) {
    return <NotFoundPage />;
  }

  const { usedIn } = recipe;
  const confirm = async () => {
    setFailure("");
    setDeleting(true);
    const problem = await remove(recipe.id);
    if (problem === null) {
      await navigate(recipesAddress(recipe.username), { replace: true });
    } else {
      setFailure(problem);
      setDeleting(false);
    }
  };

  return (
    <Page heading={`Delete ${recipe.title}?`} hasErrors={failure !== ""}>
      {failure && <p ref={alert} className="validation-summary-errors" role="alert" tabIndex={-1}>{failure}</p>}
      <p>The recipe will be gone for good. This can't be undone.</p>
      {usedIn.length > 0 && (
        <>
          <p>{usedIn.length === 1 ? "1 of your recipes uses" : `${String(usedIn.length)} of your recipes use`} it as an ingredient. Its name will stay there, but without a link:</p>
          <ul>{usedIn.map(({ id, slug, title }) => <li key={id}><Link to={recipeAddress({ username: recipe.username, slug })}>{title}</Link></li>)}</ul>
        </>
      )}
      <div className="actions">
        <button type="button" className="button danger" disabled={deleting} onClick={() => { void confirm(); }}>
          {deleting ? "Deleting…" : "Delete recipe"}
        </button>
        <Link to={recipeAddress(recipe)} replace>Cancel</Link>
      </div>
    </Page>
  );
}
