import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { toast } from '@spartan-ng/brain/sonner';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { ApiError } from '@domain/models/api-error';
import { RouteErrorHandler, RouteErrorState } from './route-error';

let state: RouteErrorState;
let handler: RouteErrorHandler;

beforeEach(() => {
  TestBed.configureTestingModule({ providers: [provideRouter([]), RouteErrorHandler] });
  state = TestBed.inject(RouteErrorState);
  handler = TestBed.inject(RouteErrorHandler);
  vi.spyOn(console, 'log').mockImplementation(() => {});
  vi.spyOn(console, 'error').mockImplementation(() => {});
});

describe('RouteErrorHandler', () => {
  it('opens the full error page for a code error', () => {
    handler.handleError(new Error('broken'));
    expect(state.error()?.message).toBe('broken');
  });

  it('keeps the page for an API error, which already has a message', () => {
    handler.handleError(new ApiError(500, 'id-1'));
    expect(state.error()).toBeNull();
  });
});

describe('RouteErrorState.showApiError', () => {
  it('opens the full error page with the ID and closes the message', () => {
    const dismiss = vi.spyOn(toast, 'dismiss');
    state.showApiError(new ApiError(500, 'id-1'));
    expect(state.error()?.digest).toBe('id-1');
    expect(dismiss).toHaveBeenCalledWith('Something went wrong');
  });

  it('does nothing for a 401, so the login page and its message stay', () => {
    const dismiss = vi.spyOn(toast, 'dismiss').mockClear();
    state.showApiError(new ApiError(401, 'id-1'));
    expect(state.error()).toBeNull();
    expect(dismiss).not.toHaveBeenCalled();
  });
});
