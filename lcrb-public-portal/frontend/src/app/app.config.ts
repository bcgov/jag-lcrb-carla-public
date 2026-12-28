import {
  ApplicationConfig,
  ErrorHandler,
  inject,
  provideAppInitializer,
  provideEnvironmentInitializer,
} from '@angular/core';
import {
  provideRouter,
  TitleStrategy,
  withComponentInputBinding,
  withInMemoryScrolling,
} from '@angular/router';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { routes } from './app.routes';
import { FeatureFlagsStore } from '@core/feature-flags/feature-flags.store';
import { roundOverlayPositions } from '@core/overlay/overlay-pixel-rounding';
import { RouteErrorHandler } from '@core/errors/route-error';
import { API_ROOT, apiInterceptor } from '@core/http/api-interceptor';
import { PortalTitleStrategy } from '@core/navigation/title-strategy';
import { provideApiConfiguration } from '@data-access/api/api-configuration';

export const appConfig: ApplicationConfig = {
  // No provideBrowserGlobalErrorListeners(): the route error page only shows for errors Angular catches.
  providers: [
    provideRouter(
      routes,
      withComponentInputBinding(),
      // Scroll to top on navigation; restore on back/forward.
      withInMemoryScrolling({ scrollPositionRestoration: 'enabled', anchorScrolling: 'enabled' }),
    ),
    provideHttpClient(withInterceptors([apiInterceptor])),
    provideApiConfiguration(API_ROOT),
    // Starts the call for the flags, and does not wait for it.
    provideAppInitializer(() => void inject(FeatureFlagsStore)),
    { provide: TitleStrategy, useClass: PortalTitleStrategy },
    { provide: ErrorHandler, useClass: RouteErrorHandler },
    // Round overlay positions to whole pixels.
    provideEnvironmentInitializer(roundOverlayPositions),
  ],
};
