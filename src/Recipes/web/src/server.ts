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
