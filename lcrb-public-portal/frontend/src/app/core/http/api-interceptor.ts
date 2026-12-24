// Runs for each API call: correlation ID, progress bar, error message, and sign-in after a 401.
import { HttpErrorResponse, type HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { toast } from '@spartan-ng/brain/sonner';
import { catchError, finalize, throwError } from 'rxjs';
import { errorMessage } from '@core/errors/error-messages';
import { pagePath } from '@core/navigation/route-page';
import { RouteErrorState } from '@core/errors/route-error';
import { doneRequest, startRequest } from '@core/progress/progress-bus';
import { SessionProvider } from '@core/session/session-provider';
import { ApiError } from '@domain/models/api-error';
import { path, routePath } from '@/app/route-registry';

/** No leading slash, so it also works under a base href such as /lcrb-sandbox/. */
export const API_ROOT = 'api';

export const apiInterceptor: HttpInterceptorFn = (req, next) => {
  if (!req.url.startsWith(`${API_ROOT}/`)) {
    return next(req);
  }
  const router = inject(Router);
  const session = inject(SessionProvider);
  const errorPage = inject(RouteErrorState);
  const id = newId();

  startRequest();
  return next(req.clone({ setHeaders: { 'X-Correlation-Id': id } })).pipe(
    catchError((response: HttpErrorResponse) => {
      const error = toApiError(response, id);
      showMessage(error);
      if (error.status === 401) {
        session.logout();
        // It would hide the login page.
        errorPage.error.set(null);
        openLogin(router);
      }
      return throwError(() => error);
    }),
    finalize(doneRequest),
  );
};

// Not crypto.randomUUID, which does not exist on plain HTTP addresses.
function newId(): string {
  return Array.from(crypto.getRandomValues(new Uint8Array(16)), (byte) =>
    byte.toString(16).padStart(2, '0'),
  ).join('');
}

// The body is not problem details when nginx answers or when there is no response.
function toApiError(response: HttpErrorResponse, requestId: string): ApiError {
  const body = response.error as {
    detail?: string;
    correlationId?: string;
    errors?: Record<string, string[]>;
  } | null;
  return new ApiError(
    response.status,
    body?.correlationId ?? requestId,
    body?.detail,
    body?.errors,
  );
}

// The title is the message ID, so calls that fail together show one message.
function showMessage(error: ApiError): void {
  const { title, text } = errorMessage(error);
  // The toaster closes a message with no time limit when it is updated, so replace it.
  toast.dismiss(title);
  toast.error(title, {
    id: title,
    description: `${text}\nReference ID: ${error.correlationId}`,
    descriptionClass: 'whitespace-pre-line break-words',
    duration: Number.POSITIVE_INFINITY,
    closeButton: true,
  });
}

function openLogin(router: Router): void {
  const returnUrl = (router.currentNavigation()?.finalUrl ?? router.url).toString();
  if (pagePath(router, returnUrl) !== routePath('account.login')) {
    void router.navigate([path('account.login')], { queryParams: { returnUrl } });
  }
}
