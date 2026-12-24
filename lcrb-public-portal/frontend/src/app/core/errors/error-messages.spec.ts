import { describe, expect, it } from 'vitest';
import { ApiError } from '@domain/models/api-error';
import { errorMessage } from './error-messages';

const message = (status: number, detail?: string) =>
  errorMessage(new ApiError(status, 'id-1', detail));

describe('errorMessage', () => {
  for (const [status, title] of [
    [0, 'We could not connect'],
    [400, 'Some information is not valid'],
    [401, 'Your session ended'],
    [403, 'You do not have access'],
    [404, 'We could not find this item'],
    [409, 'This item changed'],
    [500, 'Something went wrong'],
    [502, 'The service is not available'],
    [503, 'The service is not available'],
    [504, 'The service is not available'],
    [418, 'Something went wrong'],
  ] as const) {
    it(`has a title and a text for ${status}`, () => {
      expect(message(status).title).toBe(title);
      expect(message(status).text).toBeTruthy();
    });
  }

  it('shows the backend reason only for 403, 404 and 409', () => {
    for (const status of [403, 404, 409]) {
      expect(message(status, 'The reason.').text).toBe('The reason.');
    }
    for (const status of [400, 401, 500, 502]) {
      expect(message(status, 'The reason.').text).not.toContain('The reason.');
    }
  });
});
