/** Why the server refused something, in its own words. Or else what to do, when it gives no reason that can be read. */
export async function readReason(response: Response) {
  const answer = (response.status === 400 ? await response.json().catch(() => null) : null) as { errors?: Record<string, string[]> } | null;
  return Object.values(answer?.errors ?? {}).flat().join(" ") || "Try again in a moment.";
}

/** Reads data from the app's own server. Null when nothing is found at the address. */
export async function getJson(address: string): Promise<unknown> {
  const response = await fetch(address);
  if (response.status === 404) {
    return null;
  }

  if (!response.ok) {
    throw new Error(`The server answered ${String(response.status)}.`);
  }

  return response.json();
}

/** Sends data to the app's own server. Only the server's answer says whether it was accepted. */
export const sendJson = (method: "POST" | "PUT", address: string, content: unknown) =>
  fetch(address, { method, headers: { "Content-Type": "application/json" }, body: JSON.stringify(content) });
