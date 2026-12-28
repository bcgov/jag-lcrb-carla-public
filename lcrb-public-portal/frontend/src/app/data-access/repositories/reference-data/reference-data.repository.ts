import { inject, Injectable } from '@angular/core';
import { Api } from '@data-access/api/api';
import { v1FeaturesGet } from '@data-access/api/functions';
import { toFeatureFlags } from '@data-access/mappers/feature-flags.mapper';
import type { FeatureFlags } from '@domain/models/feature-flags';

@Injectable({ providedIn: 'root' })
export class ReferenceDataRepository {
  private readonly api = inject(Api);

  async featureFlags(): Promise<FeatureFlags> {
    return toFeatureFlags(await this.api.invoke(v1FeaturesGet));
  }
}
