import { Component } from '@angular/core';
import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { toast } from '@spartan-ng/brain/sonner';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { RouteErrorState } from '@core/errors/route-error';
import { SessionProvider } from '@core/session/session-provider';
import { ApiError } from '@domain/models/api-error';
import { Toaster } from '@shared/ui/primitives/sonner';
import { apiInterceptor } from './api-interceptor';

@Component({ template: '' })
class Blank {}

let http: HttpClient;
let backend: HttpTestingController;
let show: ReturnType<typeof vi.spyOn>;

beforeEach(() => {
  localStorage.clear();
  TestBed.configureTestingModule({
    providers: [
      provideHttpClient(withInterceptors([apiInterceptor])),
      provideHttpClientTesting(),
      provideRouter([
        { path: 'sign-in', component: Blank },
        { path: 'licences', component: Blank },
      ]),
    ],
  });
  http = TestBed.inject(HttpClient);
  backend = TestBed.inject(HttpTestingController);
  show = vi.spyOn(toast, 'error').mockReturnValue('id');
  show.mockClear();
});

/** Sends a save, answers it, and returns the error that the caller gets. */
function fail(status: number, body: unknown, statusText = 'Error') {
  let error: unknown;
  http.post('api/v1/samples', {}).subscribe({ error: (e: unknown) => (error = e) });
  const call = backend.expectOne('api/v1/samples');
  call.flush(body as object, { status, statusText });
  backend.verify();
  return { error: error as ApiError, id: call.request.headers.get('X-Correlation-Id')! };
}

describe('apiInterceptor', () => {
  it('sends a new correlation ID with each API request', () => {
    http.get('api/v1/a').subscribe();
    http.get('api/v1/b').subscribe();
    const ids = ['api/v1/a', 'api/v1/b'].map((url) => {
      const call = backend.expectOne(url);
      // An open request would stay in the shared progress count of the next tests.
      call.flush({});
      return call.request.headers.get('X-Correlation-Id');
    });
    expect(ids[0]).toMatch(/^[0-9a-f]{32}$/);
    expect(ids[1]).not.toBe(ids[0]);
  });

  it('does not change other requests', () => {
    http.get('assets/data.json').subscribe();
    const { request } = backend.expectOne('assets/data.json');
    expect(request.headers.has('X-Correlation-Id')).toBe(false);
  });

  it('gives the caller the fields of a 400 and shows a message', () => {
    const { error } = fail(400, {
      detail: 'Some fields are not valid.',
      errors: { name: ['Enter the name.'] },
      correlationId: 'backend-id',
    });
    expect(error).toBeInstanceOf(ApiError);
    expect(error.fields).toEqual({ name: ['Enter the name.'] });
    expect(error.correlationId).toBe('backend-id');
    expect(show).toHaveBeenCalledOnce();
  });

  it('shows a message that has the ID, stays, and has a close button', () => {
    fail(409, { detail: 'This licence is already renewed.', correlationId: 'backend-id' });
    expect(show).toHaveBeenCalledWith(
      'This item changed',
      expect.objectContaining({
        id: 'This item changed',
        description: 'This licence is already renewed.\nReference ID: backend-id',
        duration: Number.POSITIVE_INFINITY,
        closeButton: true,
      }),
    );
  });

  it('uses the ID of the request when an HTML page answers', () => {
    const { error, id } = fail(502, '<html>502 Bad Gateway</html>');
    expect(error.correlationId).toBe(id);
    expect(error.detail).toBeUndefined();
    expect(show.mock.calls[0][0]).toBe('The service is not available');
  });

  it('uses the ID of the request when there is no network, and does not send again', () => {
    let error: ApiError | undefined;
    http.post('api/v1/samples', {}).subscribe({ error: (e: ApiError) => (error = e) });
    const call = backend.expectOne('api/v1/samples');
    call.error(new ProgressEvent('error'));
    backend.verify();
    expect(error?.status).toBe(0);
    expect(error?.correlationId).toBe(call.request.headers.get('X-Correlation-Id'));
    expect(show.mock.calls[0][0]).toBe('We could not connect');
  });
});

describe('the message on the screen', () => {
  it('stays when calls fail together, with the last ID', async () => {
    show.mockRestore();
    const fixture = TestBed.createComponent(Toaster);
    fail(500, { correlationId: 'first-id' });
    await fixture.whenStable();
    fail(500, { correlationId: 'last-id' });
    await fixture.whenStable();
    await new Promise((r) => setTimeout(r, 500));
    await fixture.whenStable();
    const text = (fixture.nativeElement as HTMLElement).textContent;
    expect(text).toContain('Reference ID: last-id');
    expect(text).not.toContain('first-id');
    toast.dismiss();
  });
});

describe('a 401', () => {
  const login = () => TestBed.inject(Router).url;
  const settle = () => new Promise((r) => setTimeout(r));

  it('clears the session and opens the login page with the current page', async () => {
    const session = TestBed.inject(SessionProvider);
    session.login({ role: 'licensee', firstName: 'A', lastName: 'B', organization: 'C' });
    await TestBed.inject(Router).navigateByUrl('/licences?status=active&page=2');
    fail(401, { correlationId: 'x' });
    await settle();
    expect(session.session()).toBeNull();
    expect(TestBed.inject(Router).parseUrl(login()).queryParams).toEqual({
      returnUrl: '/licences?status=active&page=2',
    });
    expect(login()).toMatch(/^\/sign-in\?/);
  });

  it('keeps the first page when two calls fail', async () => {
    await TestBed.inject(Router).navigateByUrl('/licences');
    fail(401, null);
    fail(401, null);
    await settle();
    fail(401, null);
    await settle();
    expect(login()).toBe('/sign-in?returnUrl=%2Flicences');
  });

  for (const url of [
    '/sign-in;mode=demo?returnUrl=%2Flicences',
    '/sign-in?returnUrl=%2Flicences#help',
  ]) {
    it(`keeps the return address on ${url}`, async () => {
      await TestBed.inject(Router).navigateByUrl(url);
      fail(401, null);
      await settle();
      expect(login()).toBe(url);
    });
  }

  it('closes the full error page, which would hide the login page', async () => {
    const errorPage = TestBed.inject(RouteErrorState);
    errorPage.showApiError(new ApiError(500, 'id-1'));
    fail(401, null);
    await settle();
    expect(errorPage.error()).toBeNull();
  });

  it('opens the login page from the home address', async () => {
    fail(401, null);
    await settle();
    expect(login()).toMatch(/^\/sign-in\?/);
  });
});
