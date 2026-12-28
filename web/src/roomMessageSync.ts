export function mergeById<T extends { id: number }>(current: T[], incoming: T[]): T[] {
  const byId = new Map(current.map(item => [item.id, item]));
  for (const item of incoming) byId.set(item.id, item);
  return Array.from(byId.values()).sort((a, b) => a.id - b.id);
}

// The cursor advances only through server history, never through a locally sent message.
export async function drainAfter<T extends { id: number }>(
  cursor: number, read: (after: number) => Promise<T[]>,
  accept: (page: T[]) => void, cancelled: () => boolean
): Promise<number> {
  while (!cancelled()) {
    const page = await read(cursor);
    if (cancelled() || !page.length) break;
    const next = Math.max(...page.map(item => item.id));
    if (next <= cursor) throw new Error('History cursor did not advance.');
    accept(page);
    cursor = next;
    if (page.length < 50) break;
  }
  return cursor;
}
