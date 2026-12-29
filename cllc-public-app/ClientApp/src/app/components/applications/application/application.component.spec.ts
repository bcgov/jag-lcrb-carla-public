import { HttpClientTestingModule, HttpTestingController } from '@angular/common/http/testing';
import { NO_ERRORS_SCHEMA } from '@angular/core';
import { ComponentFixture, TestBed, fakeAsync, tick, waitForAsync } from '@angular/core/testing';
import { FormBuilder } from '@angular/forms';
import { MatDialog } from '@angular/material/dialog';
import { MatSnackBar } from '@angular/material/snack-bar';
import { By } from '@angular/platform-browser';
import { ActivatedRoute } from '@angular/router';
import { RouterTestingModule } from '@angular/router/testing';
import { AppState } from '@app/app-state/models/app-state';
import { metaReducers, reducers } from '@app/app-state/reducers/reducers';
import { ActivatedRouteStub } from '@app/testing/activated-route-stub';
import { Account } from '@models/account.model';
import { Application } from '@models/application.model';
import { FormControlState } from '@models/application-type.model';
import { FileSystemItem } from '@models/file-system-item.model';
import { StoreModule } from '@ngrx/store';
import { provideMockStore } from '@ngrx/store/testing';
import { AccountDataService } from '@services/account-data.service';
import { ApplicationDataService } from '@services/application-data.service';
import { DynamicsDataService } from '@services/dynamics-data.service';
import { PaymentDataService } from '@services/payment-data.service';
import { TiedHouseConnectionsDataService } from '@services/tied-house-connections-data.service';
import { FieldComponent } from '@shared/components/field/field.component';
import { FileUploaderComponent } from '@shared/components/file-uploader/file-uploader.component';
import { of } from 'rxjs';
import { ApplicationComponent } from './application.component';

let paymentDataServiceStub: Partial<PaymentDataService>;
let applicationDataServiceStub: Partial<ApplicationDataService>;
let dynamicsDataServiceStub: Partial<DynamicsDataService>;
let tiedHouseConnectionsDataServiceStub: Partial<TiedHouseConnectionsDataService>;
let matDialogStub: Partial<MatDialog>;
let matSnackBarStub: Partial<MatSnackBar>;
let activatedRouteStub: ActivatedRouteStub;

describe('ApplicationComponent', () => {
  let component: ApplicationComponent;
  let fixture: ComponentFixture<ApplicationComponent>;
  let applicationService: ApplicationDataService;

  const account = new Account();
  account.businessType = 'PublicCorporation';
  const initialState = {
    currentAccountState: { currentAccount: account },
    currentUserState: { currentUser: {} }
  } as AppState;

  beforeEach(waitForAsync(() => {
    paymentDataServiceStub = {};
    applicationDataServiceStub = {
      getSubmittedCannabisRetailStoreApplicationCount: () => of(0),
      cancelApplication: () => of(null),
      updateApplication: () => of(null),
      getApplicationById: () =>
        of({
          applicationType: {
            contentTypes: []
          } as any
        } as Application)
    };
    dynamicsDataServiceStub = { getRecord: () => of([]) };
    tiedHouseConnectionsDataServiceStub = {
      updateTiedHouse: () => of(null)
    };
    matDialogStub = {};
    matSnackBarStub = {};
    activatedRouteStub = new ActivatedRouteStub({ applicationId: 1 });
    TestBed.configureTestingModule({
      declarations: [ApplicationComponent, FileUploaderComponent, FieldComponent],
      imports: [RouterTestingModule, HttpClientTestingModule, StoreModule.forRoot(reducers, { metaReducers })],
      providers: [
        provideMockStore({ initialState }),
        FormBuilder,
        { provide: PaymentDataService, useValue: paymentDataServiceStub },
        { provide: AccountDataService, useValue: {} },
        { provide: ApplicationDataService, useValue: applicationDataServiceStub },
        { provide: DynamicsDataService, useValue: dynamicsDataServiceStub },
        { provide: TiedHouseConnectionsDataService, useValue: tiedHouseConnectionsDataServiceStub },
        { provide: MatDialog, useValue: matDialogStub },
        { provide: ActivatedRoute, useValue: activatedRouteStub },
        { provide: MatSnackBar, useValue: matSnackBarStub }
      ],
      schemas: [NO_ERRORS_SCHEMA]
    }).compileComponents();

    applicationService = TestBed.get(ApplicationDataService);
  }));

  beforeEach(() => {
    fixture = TestBed.createComponent(ApplicationComponent);
    component = fixture.debugElement.componentInstance;
    fixture.detectChanges();
  });

  afterEach(() => {
    fixture.destroy();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });

  it('loads both jurisdiction options only for a valid postal code and filters locally', fakeAsync(() => {
    const http = TestBed.inject(HttpTestingController);
    component.application.applicationType.lGandPoliceSelectors = FormControlState.Show;
    component.LGApprovalsFeatureIsOn = true;
    component.dataLoaded = true;
    const postal = component.form.get('establishmentAddressPostalCode');
    const police = component.form.get('policeJurisdiction');
    const localGovernment = component.form.get('indigenousNation');
    expect(police.disabled).toBeTrue();
    expect(localGovernment.disabled).toBeTrue();

    postal.setValue('V0R');
    tick(300);
    http.expectNone((request) => request.url === 'api/Jurisdiction/postal-code');
    expect(police.disabled).toBeTrue();
    expect(localGovernment.disabled).toBeTrue();

    postal.setValue('v0r 2j0');
    tick(300);
    const request = http.expectOne('api/Jurisdiction/postal-code?postalCode=V0R2J0');
    request.flush({
      policeJurisdictionOptions: [{ id: '1', name: 'Police A' }, { id: '2', name: 'Police B' }],
      localGovernmentOptions: [
        { id: '3', name: 'District A', websiteUrl: 'https://example.com' },
        { id: '4', name: 'Nation B', websiteUrl: null }
      ]
    });
    expect(police.enabled).toBeTrue();
    expect(localGovernment.enabled).toBeTrue();
    expect(component.autocompletePoliceDurisdictions.length).toBe(2);
    expect(component.autocompleteLocalGovernmemts.length).toBe(2);
    police.setValue('Police B');
    expect(component.autocompletePoliceDurisdictions).toEqual([{ id: '2', name: 'Police B' }]);
    localGovernment.setValue('district');
    expect(component.autocompleteLocalGovernmemts).toEqual([
      { id: '3', name: 'District A', websiteUrl: 'https://example.com' }
    ]);
    http.expectNone((pending) => pending.url === 'api/policejurisdictions/autocomplete');
    http.expectNone((pending) => pending.url === 'api/localgovernments/autocomplete');
  }));

  it('cancels stale postal lookups and clears the selection when the postal code becomes invalid', fakeAsync(() => {
    const http = TestBed.inject(HttpTestingController);
    component.application.applicationType.lGandPoliceSelectors = FormControlState.Show;
    component.LGApprovalsFeatureIsOn = true;
    component.dataLoaded = true;
    const postal = component.form.get('establishmentAddressPostalCode');
    const police = component.form.get('policeJurisdiction');
    const localGovernment = component.form.get('indigenousNation');
    postal.setValue('V0R2J0');
    tick(300);
    const stale = http.expectOne('api/Jurisdiction/postal-code?postalCode=V0R2J0');
    postal.setValue('V8V1X4');
    expect(stale.cancelled).toBeTrue();
    tick(300);
    http.expectOne('api/Jurisdiction/postal-code?postalCode=V8V1X4').flush({
      policeJurisdictionOptions: [{ id: '2', name: 'Police B' }],
      localGovernmentOptions: [{ id: '3', name: 'District', websiteUrl: null }]
    });
    police.setValue({ id: '2', name: 'Police B' });
    localGovernment.setValue({ id: '3', name: 'District', websiteUrl: null });

    postal.setValue('');
    expect(police.disabled).toBeTrue();
    expect(police.value).toBe('');
    expect(localGovernment.disabled).toBeTrue();
    expect(localGovernment.value).toBe('');
    expect(component.autocompletePoliceDurisdictions).toEqual([]);
    expect(component.autocompleteLocalGovernmemts).toEqual([]);
  }));

  const flushPostal = (status: number, policeOptions = [], localOptions = []) => {
    const http = TestBed.inject(HttpTestingController);
    component.application.applicationType.lGandPoliceSelectors = FormControlState.Show;
    component.LGApprovalsFeatureIsOn = true;
    component.dataLoaded = true;
    component.form.get('establishmentAddressPostalCode').setValue('V0R2J0');
    tick(300);
    const request = http.expectOne('api/Jurisdiction/postal-code?postalCode=V0R2J0');
    if (status === 200) {
      request.flush({ policeJurisdictionOptions: policeOptions, localGovernmentOptions: localOptions });
    } else {
      request.flush('timeout', { status, statusText: 'Gateway Timeout' });
    }
    return http;
  };
  const policeUrl = 'api/policejurisdictions/autocomplete?name=';
  const localUrl = 'api/localgovernments/autocomplete?name=';
  const jurisdictionErrors = () => {
    component.isValid();
    return component.validationMessages.filter((message) => /available/.test(message));
  };

  [200, 504].forEach((status) => {
    it(`searches by typed name after a postal lookup returns ${status} without options`, fakeAsync(() => {
      matSnackBarStub.open = jasmine.createSpy('open');
      const http = flushPostal(status);
      const police = component.form.get('policeJurisdiction');
      const localGovernment = component.form.get('indigenousNation');
      tick(300);
      http.expectNone((pending) => pending.url.includes('autocomplete'));
      expect(police.enabled).toBeTrue();

      police.setValue('v');
      tick(300);
      http.expectNone((pending) => pending.url.includes('autocomplete'));

      police.setValue('vic');
      tick(300);
      const stale = http.expectOne(policeUrl + 'vic');
      police.setValue('A & B');
      expect(stale.cancelled).toBeTrue();
      tick(300);
      http.expectOne(policeUrl + 'A%20%26%20B').flush([{ id: '1', name: 'A & B' }]);
      expect(component.autocompletePoliceDurisdictions).toEqual([{ id: '1', name: 'A & B' }]);
      expect(jurisdictionErrors().length).toBe(2);

      police.setValue({ id: '1', name: 'A & B' });
      localGovernment.setValue('dist');
      tick(300);
      http.expectOne(localUrl + 'dist').flush([{ id: '2', name: 'District', websiteUrl: null }]);
      localGovernment.setValue(component.autocompleteLocalGovernmemts[0]);
      tick(300);
      http.expectNone((pending) => pending.url.includes('autocomplete'));
      expect(jurisdictionErrors()).toEqual([]);
    }));
  });

  it('falls back only for the dropdown without postal results and recovers from a failed search', fakeAsync(() => {
    const http = flushPostal(200, [{ id: '1', name: 'Police A' }]);
    const police = component.form.get('policeJurisdiction');
    const localGovernment = component.form.get('indigenousNation');
    police.setValue('police');
    localGovernment.setValue('dist');
    tick(300);
    http.expectNone((pending) => pending.url.startsWith(policeUrl));
    expect(component.autocompletePoliceDurisdictions).toEqual([{ id: '1', name: 'Police A' }]);
    http.expectOne(localUrl + 'dist').flush('timeout', { status: 504, statusText: 'Gateway Timeout' });
    expect(component.localGovernmentSearchMessage).toContain('Search failed');
    expect(component.INRequestInProgress).toBeFalse();

    localGovernment.setValue('distr');
    tick(300);
    http.expectOne(localUrl + 'distr').flush([]);
    expect(component.localGovernmentSearchMessage).toContain('No matches');
    police.setValue({ id: '1', name: 'Police A' });
    expect(jurisdictionErrors()).toEqual(['Please select an available local government or Indigenous Nation.']);
  }));

  it('keeps saved selections after a 504 and drops fallback searches when the postal code changes', fakeAsync(() => {
    matSnackBarStub.open = jasmine.createSpy('open');
    const police = component.form.get('policeJurisdiction');
    const localGovernment = component.form.get('indigenousNation');
    police.setValue({ id: '1', name: 'Saved police' });
    localGovernment.setValue({ id: '2', name: 'Saved district' });
    const http = flushPostal(504);
    expect(jurisdictionErrors()).toEqual([]);

    police.setValue('vic');
    tick(300);
    const stale = http.expectOne(policeUrl + 'vic');
    component.form.get('establishmentAddressPostalCode').setValue('V8V1X4');
    expect(stale.cancelled).toBeTrue();
    expect(police.value).toBe('');
    expect(localGovernment.value).toBe('');
    tick(300);
    http.expectOne('api/Jurisdiction/postal-code?postalCode=V8V1X4').flush({
      policeJurisdictionOptions: [{ id: '3', name: 'Police C' }],
      localGovernmentOptions: [{ id: '4', name: 'District D', websiteUrl: null }]
    });
    police.setValue('police');
    tick(300);
    http.expectNone((pending) => pending.url.includes('autocomplete'));
  }));

  it('does not enable police selection on a read-only application', fakeAsync(() => {
    const http = TestBed.inject(HttpTestingController);
    component.application.applicationType.lGandPoliceSelectors = FormControlState.Show;
    component.LGApprovalsFeatureIsOn = true;
    component.dataLoaded = true;
    component.form.disable();
    component.form.get('establishmentAddressPostalCode').setValue('V0R2J0');
    tick(300);
    expect(component.form.get('policeJurisdiction').disabled).toBeTrue();
    expect(component.form.get('indigenousNation').disabled).toBeTrue();
    http.expectNone((request) => request.url === 'api/Jurisdiction/postal-code');
  }));

  it('hides the forbidden view during saves and submission navigation, but not on direct visits', () => {
    component.account = account;
    component.application = { applicationStatus: 'Submitted' } as Application;
    component.dataLoaded = true;
    fixture.detectChanges();
    expect(fixture.debugElement.query(By.css('app-forbidden-modal'))).toBeTruthy();

    component.savesInProgress = 1;
    fixture.detectChanges();
    expect(fixture.debugElement.query(By.css('app-forbidden-modal'))).toBeFalsy();

    component.savesInProgress = 0;
    component.submitApplicationInProgress = true;
    fixture.detectChanges();
    expect(fixture.debugElement.query(By.css('app-forbidden-modal'))).toBeFalsy();

    component.submitApplicationInProgress = false;
    fixture.detectChanges();
    expect(fixture.debugElement.query(By.css('app-forbidden-modal'))).toBeTruthy();
  });

  it('should have the title specified in the application type', () => {
    applicationService.getApplicationById = () =>
      of({
        applicationType: {
          title: 'Submit the Cannabis Retail Store Application',
          contentTypes: []
        } as any
      } as Application);
    fixture = TestBed.createComponent(ApplicationComponent);
    component = fixture.debugElement.componentInstance;
    fixture.detectChanges();
    expect(component.htmlContent.title).toBe('Submit the Cannabis Retail Store Application');
  });

  it('should show preamble content if enabled', () => {
    applicationService.getApplicationById = () =>
      of({
        applicantType: 'PublicCorporation',
        applicationType: {
          contentTypes: [
            {
              body: 'body1',
              category: 'Preamble',
              businessTypes: ['PublicCorporation']
            }
          ]
        } as any
      } as Application);
    fixture = TestBed.createComponent(ApplicationComponent);
    component = fixture.debugElement.componentInstance;
    // ensure the indigenous nation box is not clicked
    // component.application.indigenousNationId = null; //("applyAsIndigenousNation").setValue(false);

    fixture.detectChanges();
    expect(component.htmlContent.preamble).toBe('body1');
  });

  it('should hide preamble content if disabled', () => {
    expect(component.htmlContent.preamble).toBe('');
  });

  it('should show before starting content if enabled', () => {
    applicationService.getApplicationById = () =>
      of({
        applicantType: 'PublicCorporation',
        applicationType: {
          contentTypes: [
            {
              id: '2',
              body: 'body2',
              category: 'BeforeStarting',
              businessTypes: ['PublicCorporation']
            }
          ]
        } as any
      } as Application);
    fixture = TestBed.createComponent(ApplicationComponent);
    component = fixture.debugElement.componentInstance;
    fixture.detectChanges();
    expect(component.htmlContent.beforeStarting).toBe('body2');
  });

  it('should hide before starting content if disabled', () => {
    expect(component.htmlContent.beforeStarting).toBe('');
  });

  it('should show next steps content if enabled', () => {
    applicationService.getApplicationById = () =>
      of({
        applicantType: 'PublicCorporation',
        applicationType: {
          contentTypes: [
            {
              id: '3',
              body: 'body3',
              category: 'NextSteps',
              businessTypes: ['PublicCorporation']
            }
          ]
        } as any
      } as Application);
    fixture = TestBed.createComponent(ApplicationComponent);
    component = fixture.debugElement.componentInstance;
    fixture.detectChanges();
    expect(component.htmlContent.nextSteps).toBe('body3');
  });

  it('should hide before starting content if disabled', () => {
    expect(component.htmlContent.nextSteps).toBe('');
  });

  it('should show declarations content if enabled', () => {
    applicationService.getApplicationById = () =>
      of({
        applicationType: {
          showDeclarations: true,
          contentTypes: []
        } as any
      } as Application);
    fixture = TestBed.createComponent(ApplicationComponent);
    component = fixture.debugElement.componentInstance;
    fixture.detectChanges();

    const elem = fixture.debugElement.query(By.css('.ngtest-declarations')).nativeElement;
    expect(elem).not.toBeFalsy();
  });

  it('should hide declarations content if disabled', () => {
    const elem = fixture.debugElement.query(By.css('.ngtest-declarations'));
    expect(elem).toBeFalsy();
  });

  it('should show property details if enabled', () => {
    applicationService.getApplicationById = () =>
      of({
        applicationType: {
          showPropertyDetails: true,
          contentTypes: []
        } as any
      } as Application);
    fixture = TestBed.createComponent(ApplicationComponent);
    component = fixture.debugElement.componentInstance;
    fixture.detectChanges();
    const elem = fixture.debugElement.query(By.css('.ngtest-property-details')).nativeElement;
    expect(elem).not.toBeFalsy();
  });

  it('should hide property details if disabled', () => {
    const elem = fixture.debugElement.query(By.css('.ngtest-property-details'));
    expect(elem).toBeFalsy();
  });

  it('should show current property if enabled', () => {
    applicationService.getApplicationById = () =>
      of({
        applicationType: {
          newEstablishmentAddress: 'Yes',
          showPropertyDetails: true,
          contentTypes: []
        } as any
      } as Application);
    fixture = TestBed.createComponent(ApplicationComponent);
    component = fixture.debugElement.componentInstance;
    fixture.detectChanges();
    const elem = fixture.debugElement.query(By.css('.ngtest-new-address')).nativeElement;
    expect(elem).not.toBeFalsy();
  });

  it('should hide current property if disabled', () => {
    const elem = fixture.debugElement.query(By.css('.ngtest-new-address'));
    expect(elem).toBeFalsy();
  });

  it('should show hours of sale if enabled', () => {
    applicationService.getApplicationById = () =>
      of({
        applicationType: {
          showHoursOfSale: true,
          contentTypes: []
        } as any
      } as Application);
    fixture = TestBed.createComponent(ApplicationComponent);
    component = fixture.debugElement.componentInstance;
    fixture.detectChanges();
    const elem = fixture.debugElement.query(By.css('.ngtest-hours-of-sale')).nativeElement;
    expect(elem).not.toBeFalsy();
  });

  it('should hide hours of sale if disabled', () => {
    const elem = fixture.debugElement.query(By.css('.ngtest-hours-of-sale'));
    expect(elem).toBeFalsy();
  });

  it('should be invalid if no supporting documents are uploaded', () => {
    applicationService.getApplicationById = () =>
      of({
        id: '1',
        applicationType: {
          showSupportingDocuments: true,
          contentTypes: []
        } as any
      } as Application);
    fixture = TestBed.createComponent(ApplicationComponent);
    component = fixture.debugElement.componentInstance;
    fixture.detectChanges();

    component.isValid();

    expect(component.validationMessages).toContain('At least one supporting document is required.');
  });

  it('should be valid if supporting documents are uploaded', () => {
    applicationService.getApplicationById = () =>
      of({
        id: '1',
        applicationType: {
          showSupportingDocuments: true,
          contentTypes: []
        } as any
      } as Application);
    fixture = TestBed.createComponent(ApplicationComponent);
    component = fixture.debugElement.componentInstance;
    fixture.detectChanges();

    // fake file upload
    const file = new FileSystemItem();
    component.supportingDocuments.files.push(file);

    component.uploadedSupportingDocuments = 1;

    component.isValid();
    expect(component.validationMessages).not.toContain('At least one supporting document is required.');
  });
});
