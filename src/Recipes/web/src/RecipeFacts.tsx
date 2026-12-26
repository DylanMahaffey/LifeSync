/** What kind of recipe it is, for example "Savory · Baking · Italian". */
export function RecipeFacts({ tags }: { tags: string[] }) {
  return tags.length > 0 && <p className="facts">{tags.join(" · ")}</p>;
}
