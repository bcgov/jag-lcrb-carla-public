import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';
import { provideApiConfiguration } from '@data-access/api/api-configuration';
import { ReferenceDataRepository } from './reference-data.repository';

describe('ReferenceDataRepository', () => {
  it.each([true, false])('reads the flags from the API (%s)', async (aiAssistant) => {
    TestBed.configureTestingModule({
      providers: [provideHttpClientTesting(), provideApiConfiguration('api')],
    });
    const flags = TestBed.inject(ReferenceDataRepository).featureFlags();
    // A field that our model does not have stays out of the app.
    TestBed.inject(HttpTestingController)
      .expectOne({ method: 'GET', url: 'api/v1/features' })
      .flush({ aiAssistant, other: true });
    expect(await flags).toEqual({ aiAssistant });
  });
});
