import { HttpClientTestingModule } from '@angular/common/http/testing';
import { NO_ERRORS_SCHEMA } from '@angular/core';
import { ComponentFixture, TestBed, waitForAsync } from '@angular/core/testing';
import { ReactiveFormsModule } from '@angular/forms';
import { MatDialog } from '@angular/material/dialog';
import { MatSnackBar } from '@angular/material/snack-bar';
import { Router } from '@angular/router';
import { AppState } from '@app/app-state/models/app-state';
import { Account } from '@models/account.model';
import { ApplicationLicenseSummary } from '@models/application-license-summary.model';
import { Store } from '@ngrx/store';
import { MockStore, provideMockStore } from '@ngrx/store/testing';
import { ApplicationDataService } from '@services/application-data.service';
import { FeatureFlagService } from '@services/feature-flag.service';
import { LicenceEventsService } from '@services/licence-events.service';
import { LicenseDataService } from '@services/license-data.service';
import { PaymentDataService } from '@services/payment-data.service';
import { of } from 'rxjs';
import { LicencesComponent } from './licences.component';

const applicationDataServiceStub: Partial<ApplicationDataService> = {
  getAllCurrentApplications: () => of([])
};
const licenceDataServiceStub: Partial<LicenseDataService> = {
  getAllOperatedLicenses: () => of([]),
  getAllCurrentLicenses: () => of([]),
  getAllProposedLicenses: () => of([]),
  getOutstandingBalancePriorInvoices: () => of([])
};
const routerStub: Partial<Router> = {};
const paymentServiceStub: Partial<PaymentDataService> = {};
const snackBarStub: Partial<MatSnackBar> = {};
const featureFlagServiceStub: Partial<FeatureFlagService> = { featureOn: () => of(true) };
const dialogStub: Partial<MatDialog> = {};

describe('LicencesComponent', () => {
  let component: LicencesComponent;
  let fixture: ComponentFixture<LicencesComponent>;

  let store: MockStore<AppState>;

  const account = new Account();
  account.businessType = 'PublicCorporation';
  const initialState = {
    currentAccountState: { currentAccount: account },
    currentUserState: { currentUser: {} },
    indigenousNationState: { indigenousNationModeActive: false }
  } as AppState;

  beforeEach(waitForAsync(() => {
    TestBed.configureTestingModule({
      declarations: [LicencesComponent],
      imports: [HttpClientTestingModule, ReactiveFormsModule],
      schemas: [NO_ERRORS_SCHEMA],
      providers: [
        { provide: ApplicationDataService, useValue: applicationDataServiceStub },
        { provide: LicenseDataService, useValue: licenceDataServiceStub },
        { provide: LicenceEventsService, useValue: {} },
        { provide: PaymentDataService, useValue: paymentServiceStub },
        { provide: MatSnackBar, useValue: snackBarStub },
        { provide: FeatureFlagService, useValue: featureFlagServiceStub },
        { provide: MatDialog, useValue: dialogStub },
        { provide: Router, useValue: routerStub },
        provideMockStore({ initialState })
      ]
    }).compileComponents();
    store = TestBed.get(Store);
  }));

  beforeEach(() => {
    fixture = TestBed.createComponent(LicencesComponent);
    component = fixture.componentInstance;
  });

  afterEach(() => {
    fixture.destroy();
  });

  it('should create', () => {
    fixture.detectChanges();
    expect(component).toBeTruthy();
  });

  it('hides outgoing deemed licences and duplicates while retaining other and incoming licences', () => {
    const licence = (licenseId: string, transferApplicationConclusivelyDeemed = false) =>
      Object.assign(new ApplicationLicenseSummary(), {
        licenseId,
        licenceTypeName: 'Cannabis Retail Store',
        transferApplicationConclusivelyDeemed
      });
    spyOn(TestBed.get(LicenseDataService), 'getAllCurrentLicenses').and.returnValue(
      of([licence('outgoing', true), licence('not-deemed'), licence('no-transfer')])
    );
    spyOn(TestBed.get(LicenseDataService), 'getAllOperatedLicenses').and.returnValue(of([licence('outgoing')]));
    spyOn(TestBed.get(LicenseDataService), 'getAllProposedLicenses').and.returnValue(
      of([Object.assign(licence('incoming'), { checklistConclusivelyDeem: true })])
    );

    fixture.detectChanges();

    expect(component.licenceMappings['Cannabis Retail Store'].map((item) => item.licenseId)).toEqual([
      'not-deemed',
      'no-transfer'
    ]);
    expect(component.licenceMappings['Operated - Cannabis Retail Store']).toBeUndefined();
    expect(component.licenceMappings['Deemed - Cannabis Retail Store'].map((item) => item.licenseId)).toEqual([
      'incoming'
    ]);
  });
});
