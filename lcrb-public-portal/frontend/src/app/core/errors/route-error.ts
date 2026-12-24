// Global ErrorHandler: records the error so the shell shows the error page; "Try again" re-runs the navigation.
import { ErrorHandler, inject, Injectable, signal } from '@angular/core';
import { Router } from '@angular/router';
import { toast } from '@spartan-ng/brain/sonner';
import { ApiError } from '@domain/models/api-error';
import { errorMessage } from './error-messages';

@Injectable({ providedIn: 'root' })
export class RouteErrorState {
  readonly error = signal<(Error & { digest?: string }) | null>(null);
  private readonly router = inject(Router);

  /** For a page that cannot load its data: the full error page replaces the message. */
  showApiError(error: ApiError): void {
    // The login page opens for a 401, and the error page would hide it.
    if (error.status === 401) {
      return;
    }
    toast.dismiss(errorMessage(error).title);
    this.error.set(Object.assign(new Error(error.message), { digest: error.correlationId }));
  }

  reset(): void {
    this.error.set(null);
    void this.router.navigateByUrl(this.router.url, { onSameUrlNavigation: 'reload' });
  }
}

@Injectable()
export class RouteErrorHandler implements ErrorHandler {
  private readonly state = inject(RouteErrorState);

  handleError(error: unknown): void {
    // The API interceptor already shows a message for it.
    if (error instanceof ApiError) {
      return;
    }
    const err = (error instanceof Error ? error : new Error(String(error))) as Error & {
      digest?: string;
    };
    // Surface for debugging / server logs without breaking the UI.
    console.log('[v0] Route error boundary caught:', err?.message, err?.digest ?? '');
    console.error(error);
    this.state.error.set(err);
  }
}
