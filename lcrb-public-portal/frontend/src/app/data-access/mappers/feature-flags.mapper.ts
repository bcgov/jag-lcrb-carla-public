import type { FeatureFlagsResponse } from '@data-access/api/models/feature-flags-response';
import type { FeatureFlags } from '@domain/models/feature-flags';

export function toFeatureFlags(response: FeatureFlagsResponse): FeatureFlags {
  return { aiAssistant: response.aiAssistant };
}
