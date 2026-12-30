/**
 * Makes a version 7 UUID: the time in milliseconds, then random digits. A form that adds something makes the ID itself, so
 * that trying again after a lost answer doesn't add it twice.
 */
export function newId() {
  const time = Date.now().toString(16).padStart(12, "0");
  return `${time.slice(0, 8)}-${time.slice(8)}-7${crypto.randomUUID().slice(15)}`;
}
