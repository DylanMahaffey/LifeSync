/** One row of a list in a form. The key stays the same when other rows are added, moved or removed. */
export type Row<T> = T & { key: string };

export const newRow = <T extends object>(content: T): Row<T> => ({ ...content, key: crypto.randomUUID() });

/** Changes one row of a list. */
export const changeRow = <T extends { key: string }>(rows: T[], key: string, changes: Partial<T>) =>
  rows.map((row) => (row.key === key ? { ...row, ...changes } : row));

export const withoutRow = <T extends { key: string }>(rows: T[], key: string) => rows.filter((row) => row.key !== key);
