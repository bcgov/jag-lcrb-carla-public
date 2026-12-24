import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { doneProgress, doneRequest, startRequest, subscribeProgress } from './progress-bus';

let events: string[];
let unsubscribe: () => void;

beforeEach(() => {
  events = [];
  unsubscribe = subscribeProgress((event) => events.push(event));
});
afterEach(() => unsubscribe());

describe('request progress', () => {
  it('starts with the first request and ends after the last one', async () => {
    startRequest();
    startRequest();
    doneRequest();
    await Promise.resolve();
    expect(events).toEqual(['start']);
    doneRequest();
    await Promise.resolve();
    expect(events).toEqual(['start', 'done']);
  });

  it('stays on when a page change ends during a request', async () => {
    startRequest();
    doneProgress();
    await Promise.resolve();
    expect(events).toEqual(['start']);
    doneRequest();
    await Promise.resolve();
    expect(events).toEqual(['start', 'done']);
  });
});
