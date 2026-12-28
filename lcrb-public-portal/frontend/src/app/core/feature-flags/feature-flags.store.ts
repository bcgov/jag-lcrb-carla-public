// Feature flags, read one time when the app starts. A flag hides a feature; the backend protects it.
import { inject, Injectable, signal } from '@angular/core';
import type { CanMatchFn } from '@angular/router';
import { ReferenceDataRepository } from '@data-access/repositories/reference-data/reference-data.repository';
import type { FeatureFlags } from '@domain/models/feature-flags';

@Injectable({ providedIn: 'root' })
export class FeatureFlagsStore {
  private readonly flags = signal<FeatureFlags | null>(null);

  /** Ends when the answer is here, also after a failed call: then all flags stay off. */
  readonly loaded: Promise<void> = inject(ReferenceDataRepository)
    .featureFlags()
    .then(
      (flags) => this.flags.set(flags),
      // The API interceptor already shows the message.
      () => undefined,
    );

  isOn(flag: keyof FeatureFlags): boolean {
    return this.flags()?.[flag] ?? false;
  }
}

/** For `canMatch`: a route of a disabled feature does not exist, and its page does not load. */
export function requireFeature(flag: keyof FeatureFlags): CanMatchFn {
  return async () => {
    const flags = inject(FeatureFlagsStore);
    await flags.loaded;
    return flags.isOn(flag);
  };
}
