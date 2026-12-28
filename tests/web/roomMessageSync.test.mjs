import test from 'node:test';
import assert from 'node:assert/strict';
import { drainAfter, mergeById } from '../../web/src/roomMessageSync.ts';

test('catch-up drains multiple pages and preserves locally sent messages', async () => {
  const history = Array.from({ length: 121 }, (_, i) => ({ id: i + 1 }));
  let visible = [{ id: 121 }];
  const cursors = [];
  const cursor = await drainAfter(0, async after => {
    cursors.push(after);
    return history.filter(x => x.id > after).slice(0, 50);
  }, page => { visible = mergeById(visible, page); }, () => false);
  assert.equal(cursor, 121);
  assert.deepEqual(cursors, [0, 50, 100]);
  assert.equal(visible.length, 121);
  assert.equal(visible[0].id, 1);
});

test('a non-advancing page fails instead of looping forever', async () => {
  await assert.rejects(drainAfter(10, async () => [{ id: 10 }], () => {}, () => false));
});

test('cancellation leaves the cursor unchanged', async () => {
  let cancelled = false;
  const cursor = await drainAfter(4, async () => {
    cancelled = true;
    return [{ id: 5 }];
  }, () => assert.fail('cancelled page accepted'), () => cancelled);
  assert.equal(cursor, 4);
});

test('merging deduplicates and orders older history', () => {
  assert.deepEqual(mergeById([{ id: 4 }, { id: 6 }], [{ id: 2 }, { id: 4 }]).map(x => x.id), [2, 4, 6]);
});
