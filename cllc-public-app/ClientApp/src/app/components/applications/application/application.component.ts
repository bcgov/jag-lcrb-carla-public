import { KeyValue } from '@angular/common';
import { ChangeDetectorRef, Component, EventEmitter, Input, OnInit, Output, ViewChild } from '@angular/core';
import { AbstractControl, FormBuilder, FormControl, FormGroup, ValidatorFn, Validators } from '@angular/forms';
import { MatAutocompleteTrigger } from '@angular/material/autocomplete';
import { MatDialog } from '@angular/material/dialog';
import { MatSnackBar } from '@angular/material/snack-bar';
import { ActivatedRoute, Router } from '@angular/router';
import * as currentApplicationActions from '@app/app-state/actions/current-application.action';
import { AppState } from '@app/app-state/models/app-state';
import { ConnectionToNonMedicalStoresComponent } from '@components/applications/application/tabs/connection-to-non-medical-stores/connection-to-non-medical-stores.component';
import { ApplicationCancellationDialogComponent } from '@components/dashboard/applications-and-licences/applications-and-licences.component';
import { INCOMPLETE, UPLOAD_FILES_MODE } from '@components/licences/licences.component';
import { faCreditCard, faIdCard, faSave } from '@fortawesome/free-regular-svg-icons';
import { faExclamationCircle, faTrashAlt, faUniversity } from '@fortawesome/free-solid-svg-icons';
import { Account, TransferAccount } from '@models/account.model';
import {
  ApplicationStatuses,
  ApplicationType,
  ApplicationTypeNames,
  FormControlState
} from '@models/application-type.model';
import { Application } from '@models/application.model';
import { RelatedLicence } from '@models/related-licence';
import { AreaCategory, ServiceArea } from '@models/service-area.model';
import { TiedHouseConnection } from '@models/tied-house-connection.model';
import { Store } from '@ngrx/store';
import { ApplicationDataService } from '@services/application-data.service';
import { DynamicsDataService } from '@services/dynamics-data.service';
import { EstablishmentWatchWordsService } from '@services/establishment-watch-words.service';
import { FeatureFlagService } from '@services/feature-flag.service';
import { LocalGovernmentDataService } from '@services/local-government-data.service';
import { PaymentDataService } from '@services/payment-data.service';
import {
  LocalGovernmentOption,
  PoliceJurisdictionDataService,
  PoliceJurisdictionOption,
  PostalCodeJurisdictions
} from '@services/police-jurisdiction-data.service';
import { TiedHouseConnectionsDataService } from '@services/tied-house-connections-data.service';
import { FileUploaderComponent } from '@shared/components/file-uploader/file-uploader.component';
import { ApplicationHTMLContent, CanadaPostalRegex, FormBase } from '@shared/form-base';
import { defer, EMPTY, forkJoin, merge, Observable, of, Subject, Subscription, timer } from 'rxjs';
import {
  catchError,
  debounceTime,
  delay,
  distinctUntilChanged,
  filter,
  finalize,
  map,
  mergeMap,
  startWith,
  switchMap,
  takeWhile,
  tap
} from 'rxjs/operators';
import { DynamicsForm } from '../../../models/dynamics-form.model';
import { Address, AddressService } from '../../../services/geocoder.service'; // Adjust the import path as necessary
import { ProofOfZoningComponent } from './tabs/proof-of-zoning/proof-of-zoning.component';

const ServiceHours = [
  '00:00',
  '00:15',
  '00:30',
  '00:45',
  '01:00',
  '01:15',
  '01:30',
  '01:45',
  '02:00',
  '02:15',
  '02:30',
  '02:45',
  '03:00',
  '03:15',
  '03:30',
  '03:45',
  '04:00',
  '04:15',
  '04:30',
  '04:45',
  '05:00',
  '05:15',
  '05:30',
  '05:45',
  '06:00',
  '06:15',
  '06:30',
  '06:45',
  '07:00',
  '07:15',
  '07:30',
  '07:45',
  '08:00',
  '08:15',
  '08:30',
  '08:45',
  '09:00',
  '09:15',
  '09:30',
  '09:45',
  '10:00',
  '10:15',
  '10:30',
  '10:45',
  '11:00',
  '11:15',
  '11:30',
  '11:45',
  '12:00',
  '12:15',
  '12:30',
  '12:45',
  '13:00',
  '13:15',
  '13:30',
  '13:45',
  '14:00',
  '14:15',
  '14:30',
  '14:45',
  '15:00',
  '15:15',
  '15:30',
  '15:45',
  '16:00',
  '16:15',
  '16:30',
  '16:45',
  '17:00',
  '17:15',
  '17:30',
  '17:45',
  '18:00',
  '18:15',
  '18:30',
  '18:45',
  '19:00',
  '19:15',
  '19:30',
  '19:45',
  '20:00',
  '20:15',
  '20:30',
  '20:45',
  '21:00',
  '21:15',
  '21:30',
  '21:45',
  '22:00',
  '22:15',
  '22:30',
  '22:45',
  '23:00',
  '23:15',
  '23:30',
  '23:45'
];

@Component({
  selector: 'app-application',
  templateUrl: './application.component.html',
  styleUrls: ['./application.component.scss']
})
export class ApplicationComponent extends FormBase implements OnInit {
  faSave = faSave;
  faIdCard = faIdCard;
  faUniversity = faUniversity;
  faCreditCard = faCreditCard;
  faExclamationCircle = faExclamationCircle;
  faTrashAlt = faTrashAlt;

  establishmentWatchWords: KeyValue<string, boolean>[];
  application: Application;
  @Input() skipPayment: boolean = false;
  @Output() saveComplete: EventEmitter<boolean> = new EventEmitter<boolean>();
  @ViewChild('mainForm') mainForm: FileUploaderComponent;
  @ViewChild(ConnectionToNonMedicalStoresComponent) connectionToNonMedicalStores: ConnectionToNonMedicalStoresComponent;
  @ViewChild(ProofOfZoningComponent) proofOfZoning: ProofOfZoningComponent;
  @ViewChild('lgAutoCompleteTrigger', { read: MatAutocompleteTrigger }) lgAutoComplete: MatAutocompleteTrigger;
  @ViewChild('pdAutoCompleteTrigger', { read: MatAutocompleteTrigger }) pdAutoComplete: MatAutocompleteTrigger;

  form: FormGroup;
  savedFormData: any;
  applicationId: string;
  busy: Subscription;
  busyPromise: Promise<any>;
  accountId: string;
  payMethod: string;
  validationMessages: any[];
  showValidationMessages: boolean;
  submittedApplications = 8;
  ServiceHours = ServiceHours;
  tiedHouseFormData: TiedHouseConnection;
  possibleProblematicNameWarning = false;
  htmlContent: ApplicationHTMLContent = <ApplicationHTMLContent>{};
  indigenousNations: { id: string; name: string }[] = [];
  readonly UPLOAD_FILES_MODE = UPLOAD_FILES_MODE;
  readonly INCOMPLETE = INCOMPLETE;
  FormControlState = FormControlState;
  mode: string;
  account: Account;

  uploadedSignageDocuments: 0;
  uploadedValidInterestDocuments: 0;
  uploadedSitePlanDocuments: 0;
  uploadedFloorPlanDocuments: 0;
  uploadedPhotosOrRenderingsDocuments: 0;
  uploadedZoningDocuments: 0;
  uploadedRegisterOfDirectorsAndOfficers: 0;
  uploadedPartnershipAgreement: 0;
  uploadedOtherDocuments: 0;
  uploadedIndividualsWithLessThan10: 0;
  proofOfValidInterestDocuments: 0;
  uploadedletterOfIntentDocuments: 0;
  dynamicsForm: DynamicsForm;
  autocompleteLocalGovernmemts: LocalGovernmentOption[] = [];
  autocompletePoliceDurisdictions: PoliceJurisdictionOption[] = [];
  private postalCodeLocalGovernments: LocalGovernmentOption[] = [];
  private postalCodePoliceJurisdictions: PoliceJurisdictionOption[] = [];
  private jurisdictionLookupPostalCode: string;
  private jurisdictionLookupFailed = false;
  private localGovernmentTextSearch = false;
  private policeJurisdictionTextSearch = false;
  localGovernmentSearchMessage = '';
  policeJurisdictionSearchMessage = '';
  LGApprovalsFeatureIsOn: boolean;
  disableSubmitForLGINApproval: boolean;
  disableIncomplete: boolean;
  INRequestInProgress: boolean;
  policeJurisdictionReqInProgress: boolean;
  saveForLaterInProgress: boolean;
  savesInProgress = 0;
  submitApplicationInProgress: boolean;
  proceedToSecurityScreeningInProgress: boolean;
  dataLoaded: boolean;
  isShowLGINApproval = false;
  uploadedNOA: number = 0;
  uploadedOrganizationDetails: number = 0;
  uploadedCentralSecuritiesRegisterDocuments: number = 0;
  tiedHouseExemptions: { jobNumber: string; displayName: string }[] = [];
  licenseToRemove: RelatedLicence;
  showOccupantLoadCheckBox: boolean = false;

  isHasPatioBackingFld: boolean = true;

  addresses: Observable<Address[]>;

  // If true, enable preventative save call on component deactivate, if form has unsaved changes
  saveOnDeactivate: boolean = true;

  get isOpenedByLGForApproval(): boolean {
    let openedByLGIN = false;
    if (
      this.account &&
      this.application &&
      this.application.applicant &&
      (this.account.businessType === 'LocalGovernment' || this.account.businessType === 'IndigenousNation') &&
      this.application.applicant.id !== this.account.id && // Application was not made by the LG/IN
      this.account.localGovernmentId &&
      this.application.indigenousNationId && // make sure these values are not null
      this.account.localGovernmentId === this.application.indigenousNationId
    ) {
      openedByLGIN = true;
    }

    return openedByLGIN;
  }

  get licenceCapacity(): number {
    var capacity = 0;
    this.application.assignedLicence.serviceAreas.forEach((sa) => {
      capacity += Number(sa.capacity);
    });
    return capacity;
  }

  constructor(
    private store: Store<AppState>,
    private paymentDataService: PaymentDataService,
    public snackBar: MatSnackBar,
    public router: Router,
    public applicationDataService: ApplicationDataService,
    private dynamicsDataService: DynamicsDataService,
    public featureFlagService: FeatureFlagService,
    private route: ActivatedRoute,
    private fb: FormBuilder,
    private cd: ChangeDetectorRef,
    private tiedHouseService: TiedHouseConnectionsDataService,
    public dialog: MatDialog,
    public establishmentWatchWordsService: EstablishmentWatchWordsService,
    private policeJurisdictionDataService: PoliceJurisdictionDataService,
    private localGovDataService: LocalGovernmentDataService,
    private addressService: AddressService
  ) {
    super();
    this.route.paramMap.subscribe((pmap) => (this.applicationId = pmap.get('applicationId')));
    this.route.paramMap.subscribe((pmap) => (this.mode = pmap.get('mode')));

    this.featureFlagService
      .featureOn('LGApprovals')
      .subscribe((featureOn) => {
        this.LGApprovalsFeatureIsOn = featureOn;
        this.form?.get('establishmentAddressPostalCode').updateValueAndValidity();
      });
  }

  ngOnInit() {
    this.form = this.fb.group({
      id: [''],
      assignedLicence: this.fb.group({
        id: [''],
        establishmentAddressStreet: [''],
        establishmentAddressCity: [''],
        establishmentAddressPostalCode: [''],
        establishmentParcelId: ['']
      }),
      establishmentName: ['', this.establishmentWatchWordsService.forbiddenNameValidator()],
      establishmentParcelId: [
        '',
        [
          Validators.maxLength(9),
          Validators.minLength(9),
          this.requireOneOfGroupValidator(['pin', 'establishmentParcelId'])
        ]
      ],
      contactPersonFirstName: ['', Validators.required],
      contactPersonLastName: ['', Validators.required],
      contactPersonRole: [''],
      contactPersonEmail: ['', Validators.required],
      contactPersonPhone: ['', Validators.required],
      establishmentAddressStreet: ['', Validators.required],
      establishmentAddressCity: ['', Validators.required],
      establishmentAddressPostalCode: ['', [Validators.required, Validators.pattern(CanadaPostalRegex)]],
      establishmentEmail: ['', Validators.email],
      tempSuspensionOrPatronParticipationStart: [''],
      tempSuspensionOrPatronParticipationEnd: [''],
      establishmentPhone: [''],
      serviceHoursSundayOpen: [''],
      serviceHoursMondayOpen: [''],
      serviceHoursTuesdayOpen: [''],
      serviceHoursWednesdayOpen: [''],
      serviceHoursThursdayOpen: [''],
      serviceHoursFridayOpen: [''],
      serviceHoursSaturdayOpen: [''],
      serviceHoursSundayClose: [''],
      serviceHoursMondayClose: [''],
      serviceHoursTuesdayClose: [''],
      serviceHoursWednesdayClose: [''],
      serviceHoursThursdayClose: [''],
      serviceHoursFridayClose: [''],
      serviceHoursSaturdayClose: [''],
      requestOutsideServiceHours: [false],
      liquorDeclarationCheck: [''],
      applyAsIndigenousNation: [false],
      indigenousNationId: [{ value: null, disabled: true }, Validators.required],
      federalProducerNames: ['', Validators.required],
      totalOccupantLoad: ['', Validators.required],
      totalOccupantLoadExceed: [false, Validators.required],
      applicantType: ['', Validators.required],
      description1: [''],
      description2: [''],
      proposedChange: ['', [Validators.required]],
      isLocatedInGroceryStore: [null, []],
      sitePhotos: ['', []],
      authorizedToSubmit: [''],
      signatureAgreement: [''],
      policeJurisdiction: [{ value: '', disabled: true }],
      indigenousNation: [{ value: '', disabled: true }],
      zoningPermitsMFG: ['', []],
      zoningPermitsRetailSales: ['', []],
      isAlr: ['', []],
      isOwner: ['', []],
      isOwnerBusiness: ['', []],
      isHasPatio: ['', []],
      hasCoolerAccess: ['', []],
      hasValidInterest: ['', []],
      willHaveValidInterest: ['', []],
      meetsALRRequirements: ['', []],
      IsReadyProductNotVisibleOutside: ['', []],
      serviceAreas: ['', []],
      outsideAreas: ['', []],
      capacityArea: this.fb.group({
        areaCategory: [AreaCategory.Capacity],
        areaNumber: [1],
        areaLocation: [''],
        capacity: ['', Validators.required]
      }),
      isPermittedInZoning: ['', []],
      isOnINLand: [false, []],
      patioIsLiquorCarried: [false, []],
      termConditionOriginalText: ['', []],
      tempDateFrom: [''],
      tempDateTo: [''],
      pin: ['', [this.requireOneOfGroupValidator(['pin', 'establishmentParcelId'])]],
      holdsOtherManufactureLicence1: [false],
      holdsOtherManufactureLicence2: [false],
      relatedLicenceNumber: [''],
      picnicReadAndAccept: [''],
      picnicConfirmZoning: [''],
      picnicConfirmLGFNCapacity: [''],
      manufacturerProductionAmountForPrevYear: [''],
      manufacturerProductionAmountUnit: [''],
      federalLicenceNumber: ['', Validators.required],
      federalLicenceName: ['', Validators.required],
      fpAddressStreet: ['', Validators.required],
      fpAddressCity: ['', Validators.required],
      fpAddressPostalCode: ['', [Validators.required, Validators.pattern(CanadaPostalRegex)]],
      uploadDeclarations: ['', []],
      productsListAndDescription: ['', []],
      willHaveTiedHouseExemption: ['', []],
      relocateOnSiteStore: ['', []],
      confirmPermitsRetailSales: ['', []],
      relocatePicnicAreaEndorsement: ['', []],
      confirmrelocatePicnicAreaEndorsement: ['', []],
      relocateWinaryLicence: ['', []],
      confirmRelocateWinaryLicence: ['', []],
      validInterestDormancyPeriod: ['', []],
      affirmInformationProividedTrueAndComplete: ['', []],
      validInterestEstablishmentLocation: ['', []],
      temporaryRelocationCriteria: ['', this.isTemporaryRelocation() ? Validators.required : null]
    });

    this.form
      .get('pin')
      .valueChanges.pipe(distinctUntilChanged())
      .subscribe((val) => {
        this.form.get('establishmentParcelId').updateValueAndValidity();
      });

    this.form
      .get('establishmentParcelId')
      .valueChanges.pipe(distinctUntilChanged())
      .subscribe((val) => {
        this.form.get('pin').updateValueAndValidity();
      });

    this.form
      .get('serviceHoursSundayOpen')
      .valueChanges.pipe(distinctUntilChanged())
      .subscribe((val) => {
        this.updateRequiredValidator(val, 'serviceHoursSundayClose');
      });

    this.form
      .get('serviceHoursSundayClose')
      .valueChanges.pipe(distinctUntilChanged())
      .subscribe((val) => {
        this.updateRequiredValidator(val, 'serviceHoursSundayOpen');
      });

    this.form
      .get('serviceHoursMondayOpen')
      .valueChanges.pipe(distinctUntilChanged())
      .subscribe((val) => {
        this.updateRequiredValidator(val, 'serviceHoursMondayClose');
      });

    this.form
      .get('serviceHoursMondayClose')
      .valueChanges.pipe(distinctUntilChanged())
      .subscribe((val) => {
        this.updateRequiredValidator(val, 'serviceHoursMondayOpen');
      });

    this.form
      .get('serviceHoursTuesdayOpen')
      .valueChanges.pipe(distinctUntilChanged())
      .subscribe((val) => {
        this.updateRequiredValidator(val, 'serviceHoursTuesdayClose');
      });

    this.form
      .get('serviceHoursTuesdayClose')
      .valueChanges.pipe(distinctUntilChanged())
      .subscribe((val) => {
        this.updateRequiredValidator(val, 'serviceHoursTuesdayOpen');
      });

    this.form
      .get('serviceHoursWednesdayOpen')
      .valueChanges.pipe(distinctUntilChanged())
      .subscribe((val) => {
        this.updateRequiredValidator(val, 'serviceHoursWednesdayClose');
      });

    this.form
      .get('serviceHoursWednesdayClose')
      .valueChanges.pipe(distinctUntilChanged())
      .subscribe((val) => {
        this.updateRequiredValidator(val, 'serviceHoursWednesdayOpen');
      });

    this.form
      .get('serviceHoursThursdayOpen')
      .valueChanges.pipe(distinctUntilChanged())
      .subscribe((val) => {
        this.updateRequiredValidator(val, 'serviceHoursThursdayClose');
      });

    this.form
      .get('serviceHoursThursdayClose')
      .valueChanges.pipe(distinctUntilChanged())
      .subscribe((val) => {
        this.updateRequiredValidator(val, 'serviceHoursThursdayOpen');
      });

    this.form
      .get('serviceHoursFridayOpen')
      .valueChanges.pipe(distinctUntilChanged())
      .subscribe((val) => {
        this.updateRequiredValidator(val, 'serviceHoursFridayClose');
      });

    this.form
      .get('serviceHoursFridayClose')
      .valueChanges.pipe(distinctUntilChanged())
      .subscribe((val) => {
        this.updateRequiredValidator(val, 'serviceHoursFridayOpen');
      });

    this.form
      .get('serviceHoursSaturdayOpen')
      .valueChanges.pipe(distinctUntilChanged())
      .subscribe((val) => {
        this.updateRequiredValidator(val, 'serviceHoursSaturdayClose');
      });

    this.form
      .get('serviceHoursSaturdayClose')
      .valueChanges.pipe(distinctUntilChanged())
      .subscribe((val) => {
        this.updateRequiredValidator(val, 'serviceHoursSaturdayOpen');
      });

    this.form
      .get('requestOutsideServiceHours')
      .valueChanges.pipe(distinctUntilChanged())
      .subscribe((val) => {
        this.updateRequiredValidator(val, 'requestOutsideServiceHours');
      });

    const postalCodeControl = this.form.get('establishmentAddressPostalCode');
    const policeControl = this.form.get('policeJurisdiction');
    const localGovernmentControl = this.form.get('indigenousNation');
    this.subscriptionList.push(
      postalCodeControl.valueChanges.pipe(
        filter(() => this.dataLoaded &&
          this.showFormControl(this.application?.applicationType?.lGandPoliceSelectors) &&
          this.LGApprovalsFeatureIsOn),
        map((value: string) => (value || '').trim().toUpperCase().replace(' ', '')),
        distinctUntilChanged((previous, current) => previous === current && !this.jurisdictionLookupFailed),
        switchMap((postalCode) => {
          this.jurisdictionLookupFailed = false;
          this.postalCodePoliceJurisdictions = [];
          this.autocompletePoliceDurisdictions = [];
          this.postalCodeLocalGovernments = [];
          this.autocompleteLocalGovernmemts = [];
          this.localGovernmentTextSearch = false;
          this.policeJurisdictionTextSearch = false;
          this.localGovernmentSearchMessage = '';
          this.policeJurisdictionSearchMessage = '';
          this.policeJurisdictionReqInProgress = false;
          this.INRequestInProgress = false;
          const readOnly = this.form.disabled || this.application.isPaid ||
            this.isOpenedByLGForApproval || !!this.application.lGDecisionSubmissionDate ||
            this.application.applicationType.lGandPoliceSelectors === FormControlState.ReadOnly;
          if (readOnly) {
            return EMPTY;
          }

          const valid = /^[ABCEGHJ-NPRSTVXY][0-9][ABCEGHJ-NPRSTV-Z][0-9][ABCEGHJ-NPRSTV-Z][0-9]$/.test(postalCode);
          if (!valid || (this.jurisdictionLookupPostalCode !== undefined && this.jurisdictionLookupPostalCode !== postalCode)) {
            policeControl.setValue('', { emitEvent: false });
            localGovernmentControl.setValue('', { emitEvent: false });
          }
          this.jurisdictionLookupPostalCode = postalCode;
          if (!valid) {
            policeControl.disable({ emitEvent: false });
            localGovernmentControl.disable({ emitEvent: false });
            return EMPTY;
          }

          policeControl.enable({ emitEvent: false });
          localGovernmentControl.enable({ emitEvent: false });
          this.policeJurisdictionReqInProgress = true;
          this.INRequestInProgress = true;
          return timer(300).pipe(
            switchMap(() => this.policeJurisdictionDataService.getByPostalCode(postalCode)),
            catchError(() => {
              this.snackBar.open('Unable to load jurisdictions for this postal code. Search by name instead.', 'Fail', {
                duration: 3500, panelClass: ['red-snackbar']
              });
              this.jurisdictionLookupFailed = true;
              return of({ policeJurisdictionOptions: [], localGovernmentOptions: [] } as PostalCodeJurisdictions);
            }),
            tap((result) => {
              this.policeJurisdictionReqInProgress = false;
              this.INRequestInProgress = false;
              this.postalCodePoliceJurisdictions = result.policeJurisdictionOptions;
              this.postalCodeLocalGovernments = result.localGovernmentOptions;
              this.policeJurisdictionTextSearch = result.policeJurisdictionOptions.length === 0;
              this.localGovernmentTextSearch = result.localGovernmentOptions.length === 0;
              // Preserve saved selections when loading options; postal-code edits clear them above.
              this.filterPoliceJurisdictions(policeControl.value);
              this.filterLocalGovernments(localGovernmentControl.value);
            }),
            switchMap(() => merge(
              this.policeJurisdictionTextSearch
                ? this.searchJurisdictionsByName<PoliceJurisdictionOption>(
                  policeControl,
                  (name) => this.policeJurisdictionDataService.getAutocomplete(name),
                  (options) => this.autocompletePoliceDurisdictions = options,
                  (loading) => this.policeJurisdictionReqInProgress = loading,
                  (message) => this.policeJurisdictionSearchMessage = message)
                : EMPTY,
              this.localGovernmentTextSearch
                ? this.searchJurisdictionsByName<LocalGovernmentOption>(
                  localGovernmentControl,
                  (name) => this.localGovDataService.getAutocomplete(name),
                  (options) => this.autocompleteLocalGovernmemts = options,
                  (loading) => this.INRequestInProgress = loading,
                  (message) => this.localGovernmentSearchMessage = message)
                : EMPTY
            )),
            finalize(() => {
              this.policeJurisdictionReqInProgress = false;
              this.INRequestInProgress = false;
            })
          );
        })
      ).subscribe()
    );
    this.subscriptionList.push(
      policeControl.valueChanges.subscribe((value: string | PoliceJurisdictionOption) => {
        if (!this.policeJurisdictionTextSearch) {
          this.filterPoliceJurisdictions(value);
        }
      })
    );
    this.subscriptionList.push(
      localGovernmentControl.valueChanges.subscribe((value: string | LocalGovernmentOption) => {
        if (!this.localGovernmentTextSearch) {
          this.filterLocalGovernments(value);
        }
      })
    );

    this.form.get('applyAsIndigenousNation').valueChanges.subscribe((applyAsIN: boolean) => {
      if (applyAsIN && this.application.applicationType.name === this.ApplicationTypeNames.CannabisRetailStore) {
        this.form.get('applicantType').setValue('IndigenousNation');
        this.form.get('indigenousNationId').enable();
      } else {
        this.form.get('applicantType').setValue(this.account.businessType);
        this.form.get('indigenousNationId').disable();
      }
      this.addDynamicContent();
    });

    this.applicationDataService
      .getSubmittedCannabisRetailStoreApplicationCount()
      .pipe(takeWhile(() => this.componentActive))
      .subscribe((value) => (this.submittedApplications = value));

    this.establishmentWatchWordsService.initialize();

    this.store
      .select((state) => state.currentAccountState.currentAccount)
      .pipe(takeWhile(() => this.componentActive))
      .subscribe((account) => {
        this.account = account;
        this.applicationDataService
          .getApplicationById(this.applicationId)
          .pipe(takeWhile(() => this.componentActive))
          .subscribe(
            (data: Application) => {
              if (data.establishmentParcelId) {
                data.establishmentParcelId = data.establishmentParcelId.replace(/-/g, '');
              }
              // fix for no applicant type.
              if (!data.applicantType) {
                data.applicantType = this.account.businessType;
              }

              if (data.applicantType === 'IndigenousNation') {
                (<any>data).applyAsIndigenousNation = true;
              }

              this.application = data;
              const establishmentNameValidators: ValidatorFn[] = [];
              if (data.applicationType.name !== ApplicationTypeNames.RequestTermChange) {
                establishmentNameValidators.push(Validators.required);
              }
              if (data.applicationType.category === 'Cannabis') {
                establishmentNameValidators.push(this.establishmentWatchWordsService.forbiddenNameValidator());
              }
              const establishmentNameControl = this.form.get('establishmentName');
              establishmentNameControl.setValidators(establishmentNameValidators);
              establishmentNameControl.updateValueAndValidity();
              this.isShowLGINApproval =
                this?.application?.applicationType?.isShowLGINApproval ||
                (this?.application?.applicationStatus === 'Pending for LG/FN/Police Feedback' &&
                  this?.application?.applicationType?.isShowLGZoningConfirmation !== true);

              this.hideFormControlByType();

              this.addDynamicContent();

              if (data.applicationType.formReference) {
                //console.log("Getting form layout");
                // get the application form
                const formRef = data.applicationType.dynamicsForm;
                /**
                 * Prunes the provided form reference based on the specified application type ID.
                 *
                 * This method processes the given form reference (`formRef`) and removes or modifies
                 * fields according to the rules defined for the provided application type (`data.applicationType.id`).
                 * The resulting object, `pruned`, contains only the relevant data required for the specific
                 * application type, ensuring that unnecessary or invalid fields are excluded before further processing.
                 *
                 * @param formRef - The form reference object containing the original form data.
                 * @param applicationTypeId - The identifier for the application type, used to determine pruning rules.
                 * @returns The pruned form data object, tailored to the specified application type.
                 */
                const pruned = this.prune(formRef, data.applicationType.id);
                data.applicationType.dynamicsForm = pruned;
                this.dynamicsForm = pruned;

                if (this.dynamicsForm != null) {
                  this.dynamicsForm.tabs.forEach(function (tab) {
                    tab.sections.forEach(function (section) {
                      if (section.fields) {
                        section.fields.forEach(function (field) {
                          // add the field to the form.
                          if (field.required) {
                            this.form.addControl(field.datafieldname, new FormControl('', Validators.required));
                          } else {
                            this.form.addControl(field.datafieldname, new FormControl(''));
                          }
                        }, this);
                      }
                    }, this);
                  }, this);
                  this.updateDynamicValidation();
                }
              }

              // special logic for Patio
              if (this.isPatioActive(this?.application?.applicationType)) {
                if (this.form.get('patioIsLiquorCarried')) {
                  this.form
                    .get('patioIsLiquorCarried')
                    .valueChanges.pipe(distinctUntilChanged())
                    .subscribe((checked) => {
                      this.updateDescriptionRequired(checked, 'patioLiquorCarriedDescription');
                    });

                  this.updatePatioRequired(true);
                  this.application.isHasPatio = true;
                }
              } else {
                this.form
                  .get('isHasPatio')
                  .valueChanges.pipe(distinctUntilChanged())
                  .subscribe((checked) => {
                    if (this.form.get('patioIsLiquorCarried')) {
                      this.form
                        .get('patioIsLiquorCarried')
                        .valueChanges.pipe(distinctUntilChanged())
                        .subscribe((checked) => {
                          this.updateDescriptionRequired(checked, 'patioLiquorCarriedDescription');
                        });
                    }

                    this.updatePatioRequired(checked);
                  });
              }

              const noNulls = Object.keys(data)
                .filter((e) => data[e] !== null)
                .reduce((o, e) => {
                  o[e] = data[e];
                  return o;
                }, {});

              this.form.patchValue(noNulls);

              // LCSD-7327: If the application is a permanent or temporary LRS relocation, set new address, LG/IN, and police fields to empty
              if (
                this.application.applicationType.name === ApplicationTypeNames.LRSTransferofLocation ||
                this.application.applicationType.name === ApplicationTypeNames.LRSTemporaryRelocation
              ) {
                // New Address Fields
                this.form.get('establishmentAddressStreet').patchValue('');
                this.form.get('establishmentAddressCity').patchValue('');
                this.form.get('establishmentAddressPostalCode').patchValue('');
                this.form.get('establishmentParcelId').patchValue('');
                // LG/IN field
                this.form.get('indigenousNation').patchValue('');
                // Police Field
                this.form.get('policeJurisdiction').patchValue('');
              }

              //LCSD-5764 get address from application if no assigned license
              if (this.application != null && this.application.assignedLicence == null) {
                if (this.application.establishmentAddressStreet != null) {
                  this.form
                    .get('assignedLicence')
                    .get('establishmentAddressStreet')
                    .setValue(this.application.establishmentAddressStreet);
                }
                if (this.application.establishmentAddressCity != null) {
                  this.form
                    .get('assignedLicence')
                    .get('establishmentAddressCity')
                    .setValue(this.application.establishmentAddressCity);
                }
                if (this.application.establishmentAddressPostalCode != null) {
                  this.form
                    .get('assignedLicence')
                    .get('establishmentAddressPostalCode')
                    .setValue(this.application.establishmentAddressPostalCode);
                }
                if (this.application.establishmentParcelId != null) {
                  this.form
                    .get('assignedLicence')
                    .get('establishmentParcelId')
                    .setValue(this.application.establishmentParcelId.replace(/-/g, ''));
                }
              }

              if (data.indigenousNation) {
                this.form.get('indigenousNationId').patchValue(data.indigenousNation.id);
              }

              if (data.policeJurisdiction) {
                this.form.get('indigenousNationId').patchValue(data.policeJurisdiction.id);
              }
              if (this.application.capacityArea.length > 0) {
                this.form.get('capacityArea').patchValue({ ...this.application.capacityArea[0] });
              } else {
                this.form.get('capacityArea.areaLocation').patchValue(data.applicationType.name);
              }

              // make fields readonly if payment was made or the LG is viewing the application
              // disable the form if the local government has reviewed the application
              if (data.isPaid || this.isOpenedByLGForApproval || this.application.lGDecisionSubmissionDate) {
                this.form.disable();
              }
              //LCSD-5784 loading same user's application
              /*if (data && data.applicationType && data.applicationType.name == 'Tied House Exemption Removal') {
              this.tiedHouseExemptions = [];
              this.applicationDataService.getApplicationsByType(ApplicationTypeNames.TiedHouseExemption)
                .subscribe((data: Application[]) => {
                  data.forEach((item: Application) => {
                    if (this.tiedHouseExemptions.findIndex(x => x.jobNumber == item.jobNumber) < 0 && item.applicationStatus == "Approved") {
                      this.tiedHouseExemptions.push({ jobNumber: item.jobNumber, displayName: item.name });
                    }
                  })
                });
            }*/
              this.dataLoaded = true;
              postalCodeControl.updateValueAndValidity();
              this.savedFormData = this.form.value;
            },
            () => {
              console.log('Error occured');
              this.dataLoaded = true;
            }
          );
      });

    this.dynamicsDataService.getRecord('indigenousnations', '').subscribe((data) => (this.indigenousNations = data));

    this.addresses = this.form.get('establishmentAddressStreet')!.valueChanges.pipe(
      debounceTime(300),
      distinctUntilChanged(),
      filter((streetName) => streetName.length > 3),
      switchMap((streetName) => this.addressService.getAddressData(streetName))
    );
  }

  /**
   * Prunes the provided form reference by removing sections that do not match the given application type.
   *
   * This method is currently only used for Manufacturer Picnic Area Endorsement Application
   * and changes in Picnic Area Application. It can be enhanced as needed for other application types.
   *
   * The pruning logic depends on section names containing the splitter string "____" and the application type id as a suffix.
   * Only sections whose name ends with "____<type>" will be kept for the given application type.
   *
   * @param formRef The form reference object containing sections and/or tabs with sections.
   * @param type The application type id to match against section names.
   * @returns A deep-cloned and pruned form reference containing only relevant sections for the given type.
   */
  private prune<
    T extends {
      sections?: Array<{ id: string; name?: string; [k: string]: any }>;
      tabs?: Array<{ sections: Array<{ id: string; name?: string; [k: string]: any }> }>;
    }
  >(formRef: T, type: string): T {
    const SPLITTER = '____';

    // 1) Detect whether we even need to do anything
    let sawPattern = false;
    let sawMatch = false;

    // Inspect section names for the splitter and type match
    const inspect = (sec?: { name?: string }) => {
      const name = sec?.name;
      if (typeof name !== 'string') return;
      const i = name.indexOf(SPLITTER);
      if (i === -1) return;
      sawPattern = true;
      const suffix = name.slice(i + SPLITTER.length);
      if (suffix === type) sawMatch = true;
    };

    formRef.sections?.forEach(inspect);
    formRef.tabs?.forEach((tab) => tab.sections.forEach(inspect));

    // If there are no pattern sections OR none match the given type, return as-is
    if (!sawPattern || !sawMatch) {
      return formRef;
    }

    // 2) We have something to prune: deep-clone and filter
    const clone: T = JSON.parse(JSON.stringify(formRef));

    // Keep only sections whose name ends with the correct type after the splitter
    const keepSection = (sec: { name?: string }) => {
      const name = sec.name;
      if (typeof name !== 'string') return true; // no name -> keep
      const i = name.indexOf(SPLITTER);
      if (i === -1) return true; // no splitter -> keep
      const suffix = name.slice(i + SPLITTER.length);
      return suffix === type; // keep only if suffix matches `type`
    };

    if (clone.sections) {
      clone.sections = clone.sections.filter(keepSection);
    }

    if (clone.tabs) {
      clone.tabs = clone.tabs.map((tab) => ({
        ...tab,
        sections: tab.sections.filter(keepSection)
      }));
    }

    return clone;
  }

  updateDescriptionRequired(checked, descriptionField) {
    var val;
    if (checked) {
      val = 'true';
    } else {
      val = '';
    }
    this.updateRequiredValidator(val, descriptionField);
  }

  updatePatioRequired(checked) {
    var val;
    if (checked) {
      val = 'true';
    } else {
      val = '';
    }

    this.updateRequiredValidator(val, 'patioAccessControlDescription');
    this.updateRequiredValidator(val, 'patioAccessDescription');
    this.updateRequiredValidator(val, 'patioCompDescription');
    // 2024-02-16 LCSD-6975 waynezen: patioIsLiquorCarried is NOT a required field
    //this.updateRequiredValidator(val, 'patioIsLiquorCarried');

    if (this.form.get('patioIsLiquorCarried').value) {
      this.updateRequiredValidator(val, 'patioLiquorCarriedDescription');
    } else {
      // disable validation
      this.updateRequiredValidator('', 'patioLiquorCarriedDescription');
    }

    this.updateRequiredValidator(val, 'patioLocationDescription');
    this.updateRequiredValidator(val, 'isBoundingSufficientForControl');
    this.updateRequiredValidator(val, 'isBoundingSufficientToDefine');
    this.updateRequiredValidator(val, 'isAdequateCare');
    this.updateRequiredValidator(val, 'isInCompliance');
    this.updateRequiredValidator(val, 'statusOfConstruction');
    this.updateRequiredValidator(val, 'patioServiceBar');
  }

  updateRequiredValidator(val, controlName) {
    if (this.form.get(controlName)) {
      if (val === '') {
        this.form.get(controlName).setValidators([]);
      } else {
        this.form.get(controlName).setValidators(Validators.required);
      }
      this.form.get(controlName).updateValueAndValidity();
    }
  }

  autocompleteDisplay(item: any) {
    return item && item.name;
  }

  private filterPoliceJurisdictions(value: string | PoliceJurisdictionOption) {
    const search = typeof value === 'string' ? value.toLowerCase() : '';
    this.autocompletePoliceDurisdictions = this.postalCodePoliceJurisdictions
      .filter((option) => option.name.toLowerCase().includes(search));
  }

  private filterLocalGovernments(value: string | LocalGovernmentOption) {
    const search = typeof value === 'string' ? value.toLowerCase() : '';
    this.autocompleteLocalGovernmemts = this.postalCodeLocalGovernments
      .filter((option) => option.name.toLowerCase().includes(search));
  }

  /** Fallback used when the postal code lookup gives no options for a dropdown. */
  private searchJurisdictionsByName<T>(
    control: AbstractControl,
    search: (name: string) => Observable<T[]>,
    setOptions: (options: T[]) => void,
    setLoading: (loading: boolean) => void,
    setMessage: (message: string) => void
  ): Observable<T[]> {
    return control.valueChanges.pipe(
      startWith(control.value),
      // Selected records are objects, so only typed text is searched.
      map((value) => typeof value === 'string' ? value.trim() : null),
      distinctUntilChanged(),
      switchMap((name) => {
        setOptions([]);
        setMessage(name === null ? '' : 'No postal code suggestions. Type at least 2 characters to search by name.');
        if (name === null || name.length < 2) {
          return EMPTY;
        }
        setMessage('');
        return timer(300).pipe(
          tap(() => setLoading(true)),
          switchMap(() => search(name)),
          tap((options) => {
            setOptions(options);
            setMessage(options.length ? '' : 'No matches found. Try a different name.');
          }),
          catchError(() => {
            setMessage('Search failed. Change the search text to try again.');
            return EMPTY;
          }),
          finalize(() => setLoading(false))
        );
      })
    );
  }

  private isAvailableJurisdiction(controlName: string, textSearch: boolean, postalOptions: { id: string }[]): boolean {
    const id = this.form.get(controlName).value?.id;
    // In text search mode only saved records and picked search results are objects with an id.
    return textSearch ? !!id : postalOptions.some((option) => option.id === id);
  }

  private hideFormControlByType() {
    //add guard
    if (!(this.application && this.application.applicationType)) {
      return;
    }

    if (!this.application.applicationType.publicCooler) {
      this.form.get('hasCoolerAccess').disable();
    }

    // 2024-02-21 LCSD-6975 waynezen: no longer hard-code ApplicationTypes to disable Has Patio? control
    //if ((this.application.applicationType.name !== ApplicationTypeNames.SpecialEventAreaEndorsement
    //  && this.application.applicationType.name !== ApplicationTypeNames.LoungeAreaEndorsment) &&
    if (!this.isPatioActive(this.application.applicationType) && !this.application.applicationType.showPatio) {
      this.form.get('isHasPatio').disable();
    }

    if (!this.application.applicationType.showPropertyDetails) {
      this.form.get('establishmentAddressStreet').disable();
      this.form.get('establishmentAddressCity').disable();
      this.form.get('establishmentAddressPostalCode').disable();
      this.form.get('establishmentName').disable();
      this.form.get('establishmentParcelId').disable();
      this.form.get('pin').disable();
    }

    if (this.application.applicationType.newEstablishmentAddress !== FormControlState.Show) {
      this.form.get('establishmentAddressStreet').disable();
      this.form.get('establishmentAddressCity').disable();
      this.form.get('establishmentAddressPostalCode').disable();
      this.form.get('establishmentParcelId').disable();
      this.form.get('pin').disable();
    }

    if (this.application.applicationType.establishmentName !== FormControlState.Show) {
      this.form.get('establishmentName').disable();
    }

    if (this.application.applicationType.storeContactInfo !== FormControlState.Show) {
      this.form.get('establishmentEmail').disable();
      this.form.get('establishmentPhone').disable();
    }

    if (
      !this.application.applicationType.showHoursOfSale ||
      this.application.applicationType.name === ApplicationTypeNames.FP ||
      this.application.applicationType.name === ApplicationTypeNames.FPRelo
    ) {
      // Opening hours
      this.form.get('serviceHoursSundayOpen').disable();
      this.form.get('serviceHoursMondayOpen').disable();
      this.form.get('serviceHoursTuesdayOpen').disable();
      this.form.get('serviceHoursWednesdayOpen').disable();
      this.form.get('serviceHoursThursdayOpen').disable();
      this.form.get('serviceHoursFridayOpen').disable();
      this.form.get('serviceHoursSaturdayOpen').disable();
      // Closing hours
      this.form.get('serviceHoursSundayClose').disable();
      this.form.get('serviceHoursMondayClose').disable();
      this.form.get('serviceHoursTuesdayClose').disable();
      this.form.get('serviceHoursWednesdayClose').disable();
      this.form.get('serviceHoursThursdayClose').disable();
      this.form.get('serviceHoursFridayClose').disable();
      this.form.get('serviceHoursSaturdayClose').disable();

      this.form.get('requestOutsideServiceHours').disable();
    }

    if (this.application.applicationType.name !== ApplicationTypeNames.Marketer) {
      this.form.get('federalProducerNames').disable();
    }

    if (
      this.application.applicationType.name !== ApplicationTypeNames.CRSStructuralChange &&
      this.application.applicationType.name !== ApplicationTypeNames.CRSEstablishmentNameChange
    ) {
      this.form.get('proposedChange').disable();
    }

    //if (!this.application.applicationType.showDescription1) {
    //  this.form.get('description1').disable();
    //}

    if (this.application.applicationType.showLiquorDeclarations) {
      this.form.get('liquorDeclarationCheck').setValidators([this.customRequiredCheckboxValidator()]);
    }

    if (this.application.applicationType.showDeclarations) {
      if (this.application?.applicationType?.name != ApplicationTypeNames.TemporaryExtensionOfLicensedAreaLP) {
        this.form.get('authorizedToSubmit').setValidators([this.customRequiredCheckboxValidator()]);
      }
      this.form.get('signatureAgreement').setValidators([this.customRequiredCheckboxValidator()]);
    }

    // TG validation question for cannabis licences to confirm that product is not visible from outside
    if (
      this.application.applicationType.floorPlan === FormControlState.Show &&
      (this.application.licenseType === 'Cannabis Retail Store' ||
        this.application.licenseType === 'S119 CRS Authorization')
    ) {
      this.form.get('IsReadyProductNotVisibleOutside').setValidators([Validators.required]);
    }

    if (this.application.applicationType.lGandPoliceSelectors === 'Yes' && this.LGApprovalsFeatureIsOn) {
      this.form.get('indigenousNation').setValidators([this.requiredAutoCompleteId]);
      this.form.get('policeJurisdiction').setValidators([this.requiredAutoCompleteId]);
    }

    if (this.isRAS()) {
      // use description1 for the certificate number
      this.form.get('description1').enable();
    }

    // 03/01/2020 - Disabled until connected grocery store feature is ready
    // if (this.application.applicationType.connectedGroceryStore !== FormControlState.Show) {
    //   this.form.get('isLocatedInGroceryStore').clearValidators();
    // } else {
    //   this.form.get('isLocatedInGroceryStore').setValidators([Validators.required]);
    // }

    if (!this.application.applicationType.serviceAreas) {
      this.form.get('serviceAreas').disable();
      this.form.get('totalOccupantLoad').disable();
    }
    if (!this.application.applicationType.outsideAreas) {
      this.form.get('outsideAreas').disable();
    }
    if (
      !this.application.applicationType.capacityArea ||
      this.application?.applicationType?.name === ApplicationTypeNames.TemporaryExtensionOfLicensedAreaLP
    ) {
      this.form.get('capacityArea.capacity').disable();
    }

    if (!this.requiresFederalProductionInfo()) {
      this.form.get('fpAddressStreet').disable();
      this.form.get('fpAddressCity').disable();
      this.form.get('fpAddressPostalCode').disable();
      this.form.get('federalLicenceNumber').disable();
      this.form.get('federalLicenceName').disable();
    }
  }

  requiresFederalProductionInfo(): boolean {
    const applicationTypeName = this.application.applicationType.name;
    if (
      applicationTypeName === 'Producer Retail Store' ||
      applicationTypeName === 'PRS Relocation' ||
      applicationTypeName === 'PRS Transfer of Ownership'
    ) {
      return true;
    }

    return false;
  }

  private isHoursOfSaleValid(): boolean {
    return (
      this.form.disabled ||
      !this.application.applicationType.showHoursOfSale ||
      this.application.applicationType.name === ApplicationTypeNames.FP ||
      this.application.applicationType.name === ApplicationTypeNames.FPRelo ||
      (this.form.get('serviceHoursSundayOpen').valid &&
        this.form.get('serviceHoursMondayOpen').valid &&
        this.form.get('serviceHoursTuesdayOpen').valid &&
        this.form.get('serviceHoursWednesdayOpen').valid &&
        this.form.get('serviceHoursThursdayOpen').valid &&
        this.form.get('serviceHoursFridayOpen').valid &&
        this.form.get('serviceHoursSaturdayOpen').valid &&
        this.form.get('serviceHoursSundayClose').valid &&
        this.form.get('serviceHoursMondayClose').valid &&
        this.form.get('serviceHoursTuesdayClose').valid &&
        this.form.get('serviceHoursWednesdayClose').valid &&
        this.form.get('serviceHoursThursdayClose').valid &&
        this.form.get('serviceHoursFridayClose').valid &&
        this.form.get('serviceHoursSaturdayClose').valid)
    );
  }

  private isHoursPopulated(hoursOpen, hoursClose, altHoursOpen): boolean {
    if (hoursOpen != '' && hoursClose != '') {
      var timeTokensOpen = hoursOpen.split(':');
      var timeTokensClose = hoursClose.split(':');
      var timeTokensAltOpen = altHoursOpen.split(':');
      let openDate = new Date(1970, 0, 2, timeTokensOpen[0], timeTokensOpen[1]);
      let closeDate = new Date(1970, 0, 2, timeTokensClose[0], timeTokensClose[1]);
      if (closeDate.getTime() < openDate.getTime()) {
        //Open time may be the day before.  ie) Open Saturday at 9am Close Sunday 2am
        openDate = new Date(1970, 0, 1, timeTokensAltOpen[0], timeTokensAltOpen[1]);
      }
      let minutes = (closeDate.getTime() - openDate.getTime()) / 60000; // minutes between
      if (minutes <= 0) {
        return false;
      } else {
        return true;
      }
    }
  }

  private isHoursOfSalePopulated(): boolean {
    if (
      !this.application.applicationType.showHoursOfSale ||
      this.application.applicationType.name === ApplicationTypeNames.FP ||
      this.application.applicationType.name === ApplicationTypeNames.FPRelo
    ) {
      return true;
    }
    if (
      this.form.get('serviceHoursSundayOpen').value != '' &&
      this.form.get('serviceHoursSundayClose').value != '' &&
      this.form.get('serviceHoursSaturdayOpen').value != ''
    ) {
      if (
        !this.isHoursPopulated(
          this.form.get('serviceHoursSundayOpen').value,
          this.form.get('serviceHoursSundayClose').value,
          this.form.get('serviceHoursSaturdayOpen').value
        )
      ) {
        return false;
      }
    } else {
      return false;
    }
    if (
      this.form.get('serviceHoursMondayOpen').value != '' &&
      this.form.get('serviceHoursMondayClose').value != '' &&
      this.form.get('serviceHoursSundayOpen').value != ''
    ) {
      if (
        !this.isHoursPopulated(
          this.form.get('serviceHoursMondayOpen').value,
          this.form.get('serviceHoursMondayClose').value,
          this.form.get('serviceHoursSundayOpen').value
        )
      ) {
        return false;
      }
    } else {
      return false;
    }
    if (
      this.form.get('serviceHoursTuesdayOpen').value != '' &&
      this.form.get('serviceHoursTuesdayClose').value != '' &&
      this.form.get('serviceHoursMondayOpen').value != ''
    ) {
      if (
        !this.isHoursPopulated(
          this.form.get('serviceHoursTuesdayOpen').value,
          this.form.get('serviceHoursTuesdayClose').value,
          this.form.get('serviceHoursMondayOpen').value
        )
      ) {
        return false;
      }
    } else {
      return false;
    }
    if (
      this.form.get('serviceHoursWednesdayOpen').value != '' &&
      this.form.get('serviceHoursWednesdayClose').value != '' &&
      this.form.get('serviceHoursTuesdayOpen').value != ''
    ) {
      if (
        !this.isHoursPopulated(
          this.form.get('serviceHoursWednesdayOpen').value,
          this.form.get('serviceHoursWednesdayClose').value,
          this.form.get('serviceHoursTuesdayOpen').value
        )
      ) {
        return false;
      }
    } else {
      return false;
    }
    if (
      this.form.get('serviceHoursThursdayOpen').value != '' &&
      this.form.get('serviceHoursThursdayClose').value != '' &&
      this.form.get('serviceHoursWednesdayOpen').value != ''
    ) {
      if (
        !this.isHoursPopulated(
          this.form.get('serviceHoursThursdayOpen').value,
          this.form.get('serviceHoursThursdayClose').value,
          this.form.get('serviceHoursWednesdayOpen').value
        )
      ) {
        return false;
      }
    } else {
      return false;
    }
    if (
      this.form.get('serviceHoursFridayOpen').value != '' &&
      this.form.get('serviceHoursFridayClose').value != '' &&
      this.form.get('serviceHoursThursdayOpen').value != ''
    ) {
      if (
        !this.isHoursPopulated(
          this.form.get('serviceHoursFridayOpen').value,
          this.form.get('serviceHoursFridayClose').value,
          this.form.get('serviceHoursThursdayOpen').value
        )
      ) {
        return false;
      }
    } else {
      return false;
    }
    if (
      this.form.get('serviceHoursSaturdayOpen').value != '' &&
      this.form.get('serviceHoursSaturdayClose').value != '' &&
      this.form.get('serviceHoursFridayOpen').value != ''
    ) {
      if (
        !this.isHoursPopulated(
          this.form.get('serviceHoursSaturdayOpen').value,
          this.form.get('serviceHoursSaturdayClose').value,
          this.form.get('serviceHoursFridayOpen').value
        )
      ) {
        return false;
      }
    } else {
      return false;
    }
    return true;
  }

  lgHasReviewedZoning(): boolean {
    let hasReviewed = false;
    if (this.application && this.application.lGDecisionSubmissionDate && this.application.lgZoning) {
      hasReviewed = true;
    }
    return hasReviewed;
  }

  lgApprovalDecisionMade(): boolean {
    let hasMadeDecision = false;
    if (this.application && this.application.lGDecisionSubmissionDate && this.application.lGApprovalDecision) {
      hasMadeDecision = true;
    }

    return hasMadeDecision;
  }

  canDeactivate(): Observable<boolean> {
    if (this.saveOnDeactivate) {
      // Check if connection form has changes
      const connectionsUnchanged = !(
        this.connectionToNonMedicalStores && this.connectionToNonMedicalStores.formHasChanged()
      );

      // Compare saved form data with current form data, to see if there are changes
      const fromDataUnchanged = JSON.stringify(this.savedFormData) === JSON.stringify(this.form.value);

      if (!connectionsUnchanged || !fromDataUnchanged) {
        // If there are changes, save the form data
        const subj = new Subject<boolean>();
        this.busy = this.save(true).subscribe(([res, app]) => {
          subj.next(res);
        });
        return subj;
      }
    }

    // Reset flag in case deactivation is cancelled
    this.saveOnDeactivate = true;

    // No changes, allow deactivation
    return of(true);
  }

  checkPossibleProblematicWords() {
    this.possibleProblematicNameWarning = this.establishmentWatchWordsService.potentiallyProblematicValidator(
      this.form.get('establishmentName').value
    );
  }

  showSitePlan(): boolean {
    let show =
      this.application &&
      this.application.applicationType &&
      (this.showFormControl(this.application.applicationType.sitePlan) ||
        this.showFormControl(this.application.applicationType.showLiquorSitePlan));

    if (this.application && this.application.applicationType.name === ApplicationTypeNames.CRSStructuralChange) {
      show =
        this.showFormControl(this.application.applicationType.sitePlan) &&
        this.form.get('proposedChange').value === 'Yes';
    }

    return show;
  }

  showZoning(): boolean {
    let show =
      this.application &&
      this.application.applicationType &&
      this.showFormControl(this.application.applicationType.proofofZoning);
    return show;
  }
  showServiceArea(): boolean {
    let show = this.application && this.application.applicationType && this.application.applicationType.serviceAreas;
    return show;
  }
  showExteriorChangeQuestion(): boolean {
    let show =
      this.application &&
      this.application.applicationType.name === ApplicationTypeNames.CRSEstablishmentNameChange &&
      (this.application.licenseType === 'Cannabis Retail Store' ||
        this.application.licenseType === 'S119 CRS Authorization');

    if (show) {
      this.form.get('proposedChange').setValidators([Validators.required]);
      this.form.updateValueAndValidity();
    } else {
      this.form.get('proposedChange').setValidators([]);
      this.form.updateValueAndValidity();
    }
    return show;
  }

  showExteriorRenderings() {
    let show =
      this.application && this.application.applicationType.name === ApplicationTypeNames.CRSEstablishmentNameChange;
    show = show && this.form.get('proposedChange').value === 'Yes';
    return show;
  }

  showGroceryQuestion() {
    let show =
      this.application &&
      this.application.applicationType &&
      this.showFormControl(this.application.applicationType.connectedGroceryStore);
    return show;
  }

  showGroceryStore() {
    let show = this.application && this.showFormControl(this.application.applicationType.connectedGroceryStore);
    // show = show && this.form.get('isLocatedInGroceryStore').value === 'Yes';
    return show;
  }

  showSitePhotos() {
    let show = this.application && this.showFormControl(this.application.applicationType.sitePhotos);
    return show;
  }

  onAccountSelect(proposedAccount: TransferAccount) {
    this.form.get('proposedTPO').patchValue(proposedAccount);
  }

  isRAS(): boolean {
    return this.application.licenseType === 'Rural Agency Store';
  }

  isLiquor(): boolean {
    return this.application.applicationType.category == 'Liquor';
  }
  isRelocation(): boolean {
    return this.application.applicationType.isRelocation;
  }
  normalizeFormData() {
    let description2 = this.form.get('description2').value;
    if (this.isRAS()) {
      description2 += this.form.get('isOwner').value ? 'Is owner = Yes' : 'Is owner = No';
      description2 += '\n';
      description2 += this.form.get('hasValidInterest').value ? 'Has valid interest = Yes' : 'Has valid interest = No';
      description2 += '\n';
      description2 += this.form.get('willHaveValidInterest').value
        ? 'Will have valid interest = Yes'
        : 'Will have valid interest = No';
    }

    // fall back to [] for the unset default ('')
    const serviceAreas = Array.isArray(this.form.get('serviceAreas').value) ? this.form.get('serviceAreas').value : [];
    const outsideAreas = Array.isArray(this.form.get('outsideAreas').value) ? this.form.get('outsideAreas').value : [];
    const capacityArea = [this.form.get('capacityArea').value];
    if (capacityArea) {
      if (this.application.applicationType.name == ApplicationTypeNames.TemporaryExtensionOfLicensedAreaLP) {
        capacityArea.forEach((area: ServiceArea) => {
          area.isTemporaryExtensionArea = true;
        });
      }
    }
    if (serviceAreas) {
      if (this.application.applicationType.name == ApplicationTypeNames.TemporaryExtensionOfLicensedAreaLP) {
        serviceAreas.forEach((area: ServiceArea) => {
          area.isTemporaryExtensionArea = true;
        });
      }
    }
    return {
      ...this.form.value,
      description2,
      serviceAreas,
      outsideAreas,
      capacityArea,
      indigenousNation: this.form.get('indigenousNation').value?.id ? this.form.get('indigenousNation').value : null,
      policeJurisdiction: this.form.get('policeJurisdiction').value?.id ? this.form.get('policeJurisdiction').value : null,
      indigenousNationId: this.form.get('indigenousNation').value?.id || null,
      policeJurisdictionId: this.form.get('policeJurisdiction').value?.id || null
    };
  }

  /**
   * Save form data
   * @param showProgress
   */
  save(showProgress: boolean = false, appData: Application = <Application>{}): Observable<[boolean, Application]> {
    const saveData = this.form.value;
    // do not save if the form is in file upload mode
    if (this.mode === UPLOAD_FILES_MODE || this.mode === INCOMPLETE) {
      // a delay is need by the deactivate guard
      const res: [boolean, Application] = [true, null];
      return of(res).pipe(delay(10));
    }
    return defer(() => {
      this.savesInProgress++;
      return forkJoin(
        this.applicationDataService.updateApplication({
          ...this.application,
          ...this.normalizeFormData(),
          ...appData
        }),
        this.prepareTiedHouseSaveRequest(this.tiedHouseFormData)
      )
        .pipe(takeWhile(() => this.componentActive))
        .pipe(
          mergeMap(() => this.updateApplicationInStore()),
          map((application) => {
            this.savedFormData = saveData;
            if (showProgress === true) {
              this.snackBar.open('Application has been saved', 'Success', {
                duration: 2500,
                panelClass: ['green-snackbar']
              });
            }
            return [true, application] as [boolean, Application];
          }),
          catchError(() => {
            this.snackBar.open('Error saving Application', 'Fail', { duration: 3500, panelClass: ['red-snackbar'] });
            const res: [boolean, Application] = [false, null];
            return of(res);
          })
        );
    }).pipe(finalize(() => this.savesInProgress--));
  }

  saveForLater() {
    this.saveForLaterInProgress = true;
    this.busyPromise = this.save(true)
      .toPromise()
      .then(([saveSucceeded, app]) => {
        if (saveSucceeded) {
          this.saveOnDeactivate = false; // prevent needless double save on deactivate
          this.router.navigateByUrl('/dashboard');
        } else {
          this.snackBar.open('Error saving Application', 'Fail', { duration: 3500, panelClass: ['red-snackbar'] });
        }
        this.saveForLaterInProgress = false;
      });
  }

  prepareTiedHouseSaveRequest(_tiedHouseData) {
    if (!_tiedHouseData) {
      return of(null);
    }
    // LCSD-8519: tiedHouse may be null on a fresh Marketing application
    // (no record exists yet); fall back to an empty object so the upsert
    // branch below can create one keyed on the account.
    const existing = this.application.tiedHouse ?? ({} as TiedHouseConnection);
    const data = { ...(<any>Object).assign(existing, _tiedHouseData) };

    if (data.id) {
      // If we have a primary id, update the existing connection
      return this.tiedHouseService.updateCannabisTiedHouseConnection(data, data.id);
    } else {
      return this.tiedHouseService.upsertCannabisTiedHouseConnection(data, this.account.id);
    }
  }

  updateApplicationInStore(): Observable<Application> {
    return this.applicationDataService
      .getApplicationById(this.applicationId)
      .pipe(
        takeWhile(() => this.componentActive),
        tap((data: Application) => {
          this.application = data;
          this.store.dispatch(new currentApplicationActions.SetCurrentApplicationAction(data));
        })
      );
  }

  //LCSD-6495 NOTE: this logic is no necessary. If an application.applicationType is free, then the endorsement is free.
  //                so we only need checked the applicationType.isFree no matter the
  isFreeEndorsement(): boolean {
    let freeEndorsement = this.application.applicationType.isFree && this?.application?.assignedLicence == null;
    return freeEndorsement;
  }

  /**
   * Submit the application for payment
   * */
  submit_application() {
    // Only save if the data is valid
    if (this.isValid()) {
      // show status
      this.submitApplicationInProgress = true;
      // save and try to generate an invoice.
      // if it's not free, nor a free endorsement, show the progress
      //LCSD-6495 if an application is not free, then it should not be a free endorsement.
      this.busy = this.save(
        this.application.applicationType != undefined &&
          !this.application.applicationType.isFree &&
          !this.isFreeEndorsement(),
        <Application>{ invoiceTrigger: 1 }
      ) // trigger invoice generation when saving
        .pipe(takeWhile(() => this.componentActive))
        .subscribe(([saveSucceeded, app]) => {
          // if we saved successfully...
          if (saveSucceeded) {
            // and payment is required due to an invoice being generated
            if (app && app.invoiceId) {
              // proceed to payment
              this.submitPayment().subscribe(
                (res) => {
                  this.saveComplete.emit(true);
                  this.submitApplicationInProgress = false;
                },
                (error) => {
                  if (error === 'Payment already made') {
                    this.snackBar.open('Payment has already been made, Please return to the dashboard.', 'Fail', {
                      duration: 3500,
                      panelClass: ['red-snackbar']
                    });
                  } else {
                    this.snackBar.open('Error submitting payment', 'Fail', {
                      duration: 3500,
                      panelClass: ['red-snackbar']
                    });
                  }
                  this.submitApplicationInProgress = false;
                }
              );
              // otherwise if there was no invoice generated, dynamics understood it to be a free application
            } else if (app) {
              // mark application as complete so dynamics handles the status change correctly
              this.save(this.application.applicationType.isFree || this.isFreeEndorsement(), <Application>{
                isApplicationComplete: 'Yes'
              }).subscribe(([saveSucceeded]) => {
                if (!saveSucceeded) {
                  this.submitApplicationInProgress = false;
                  return;
                }
                this.saveComplete.emit(true);
                // saving for later will redirect to the dashboard on its own
                // if this was a free app, we will need to redirect to the dashboard
                if (this.application.applicationType.isFree || this.isFreeEndorsement()) {
                  this.snackBar.open('Application submitted', 'Success', {
                    duration: 2500,
                    panelClass: ['green-snackbar']
                  });
                  this.saveOnDeactivate = false; // prevent needless double save on deactivate
                  const navigationFailed = () => {
                    this.submitApplicationInProgress = false;
                    this.snackBar.open('Error returning to the dashboard', 'Fail', {
                      duration: 3500,
                      panelClass: ['red-snackbar']
                    });
                  };
                  this.router.navigateByUrl('/dashboard').then(
                    (navigated) => {
                      if (!navigated) {
                        navigationFailed();
                      }
                    },
                    navigationFailed
                  );
                } else {
                  this.submitApplicationInProgress = false;
                }
              });
            }
          } else {
            this.snackBar.open('Error saving Application', 'Fail', { duration: 3500, panelClass: ['red-snackbar'] });
            this.submitApplicationInProgress = false;
          }
        });
    } else {
      this.showValidationMessages = true;
    }
  }

  showFloorPlanSample(): boolean {
    const licenceTypeName = this.application?.licenseType;
    const applicationTypeName = this.application?.applicationType.name;
    const isShow =
      (licenceTypeName == 'Food Primary' && applicationTypeName != 'Temporary Extension of Licensed Area') ||
      ((licenceTypeName == 'Liquor Primary' || licenceTypeName == 'Liquor Primary Club') &&
        (applicationTypeName == 'Liquor Primary' ||
          applicationTypeName == 'Liquor Primary Club' ||
          applicationTypeName == 'Liquor Primary Location Change' ||
          applicationTypeName == 'LP Relocation' ||
          applicationTypeName == 'Liquor Primary New Outdoor Patio' ||
          applicationTypeName == 'LP Structural (cap inc.)' ||
          applicationTypeName == 'LP Structural (no cap inc.)'));
    return isShow;
  }

  showMFGImages(): boolean {
    const isit =
      this.application?.licenseType === 'Manufacturer' &&
      (this.application?.applicationType?.isEndorsement || this.application?.applicationType?.isStructural) &&
      !(this.application?.applicationType?.name != 'Structural Changes to a Manufacturing Facility') && // so the tests pass for some reason
      !this.application?.applicationType?.isDefault;
    return isit;
  }

  submitForLGINApproval() {
    const saveData = this.form.value;
    this.disableSubmitForLGINApproval = true;

    // Only save if the data is valid
    if (this.isValid()) {
      this.busy = forkJoin(
        this.applicationDataService.updateApplication({
          ...this.application,
          ...this.normalizeFormData(),
          applicationStatus: 'PendingForLGFNPFeedback'
        }),
        this.prepareTiedHouseSaveRequest(this.tiedHouseFormData)
      )
        .pipe(
          mergeMap(() => this.updateApplicationInStore()),
          map(() => {
            this.savedFormData = saveData;
            this.snackBar.open('Application has been saved', 'Success', {
              duration: 2500,
              panelClass: ['green-snackbar']
            });
            return true;
          }),
          catchError(() => {
            this.snackBar.open('Error saving Application', 'Fail', { duration: 3500, panelClass: ['red-snackbar'] });
            this.disableSubmitForLGINApproval = false;
            return of(false);
          })
        )
        .pipe(takeWhile(() => this.componentActive))
        .subscribe((success) => {
          if (!success) {
            return;
          }
          this.saveComplete.emit(true);
          this.snackBar.open('Application Submitted to Local Government For Approval', 'Success', {
            duration: 2500,
            panelClass: ['green-snackbar']
          });
          this.saveOnDeactivate = false; // prevent needless double save on deactivate
          this.router.navigateByUrl('/dashboard');
        });
    } else {
      this.showValidationMessages = true;
      this.disableSubmitForLGINApproval = false;
    }
  }

  resolveIncompleteness() {
    const saveData = this.form.value;
    this.disableIncomplete = true;
    // Only save if the data is valid

    this.busy = forkJoin(
      this.applicationDataService.updateApplication({
        ...this.application,
        ...this.normalizeFormData(),
        applicationStatus: 'UnderReview'
      }),
      this.prepareTiedHouseSaveRequest(this.tiedHouseFormData)
    )
      .pipe(
        mergeMap(() => this.updateApplicationInStore()),
        map(() => {
          this.savedFormData = saveData;
          this.snackBar.open('Application has been saved', 'Success', {
            duration: 2500,
            panelClass: ['green-snackbar']
          });
          return true;
        }),
        catchError(() => {
          this.snackBar.open('Error saving Application', 'Fail', { duration: 3500, panelClass: ['red-snackbar'] });
          this.disableIncomplete = false;
          return of(false);
        })
      )
      .pipe(takeWhile(() => this.componentActive))
      .subscribe((success) => {
        if (!success) {
          return;
        }
        this.saveComplete.emit(true);
        this.snackBar.open('Application Submitted to the Branch for Review', 'Success', {
          duration: 2500,
          panelClass: ['green-snackbar']
        });
        this.saveOnDeactivate = false; // prevent needless double save on deactivate
        this.router.navigateByUrl('/dashboard');
      });
  }

  private proceedToSecurityScreening() {
    //send event to move to the next step of the multi-step
    if (this.isValid()) {
      // Only proceed if the data is valid
      this.proceedToSecurityScreeningInProgress = true;
      this.busyPromise = this.save(true)
        .toPromise()
        .then(([saveSucceeded, app]) => {
          this.proceedToSecurityScreeningInProgress = false;
          if (saveSucceeded) {
            this.saveComplete.next(true);
          } else {
            this.snackBar.open('Error saving Application', 'Fail', { duration: 3500, panelClass: ['red-snackbar'] });
          }
        });
    } else {
      this.showValidationMessages = true;
    }
  }

  private lGHasApproved() {
    let hasApproved =
      (this.application &&
        this.application.applicationType &&
        this.application.applicationType.isShowLGINApproval &&
        (this.application.lGApprovalDecision === 'Approved' ||
          this.application.lGApprovalDecision === 'OptOut' ||
          this.application.lGApprovalDecision === 'Pending')) ||
      (this.application.applicationType.isShowLGZoningConfirmation && this.application.lgZoning === 'Allows');
    return hasApproved;
  }

  private lGHasRejected() {
    let hasApproved =
      (this.application &&
        this.application.applicationType &&
        this.application.applicationType.isShowLGINApproval &&
        this.application.lGApprovalDecision === 'Rejected') ||
      (this.application.applicationType.isShowLGZoningConfirmation && this.application.lgZoning === 'DoesNotAllow');
    return hasApproved;
  }

  /**
   * Returns true if this application is changing the establishment name
   */
  private establishmentNameIsChanging(): boolean {
    const isChanging: boolean =
      this?.application?.assignedLicence && // if there is an existing licence
      this.form && // the form is created
      this?.application?.assignedLicence?.establishmentName != this.form.get('establishmentName').value; // the name is different
    return isChanging;
  }

  /**
   * LCSD-6243: 2024-02-28 waynezen: prevent deep-linking by hiding Cmd buttons
   */
  private canVisitApplicationForm(): boolean {
    const isAllowed: boolean =
      this?.account.businessType === 'LocalGovernment' ||
      this?.account.businessType === 'IndigenousNation' ||
      this?.application?.applicationStatus === ApplicationStatuses.Intake ||
      this?.application?.applicationStatus === ApplicationStatuses.InProgress ||
      // 2024-04-24 waynezen: added
      this?.application?.applicationStatus === ApplicationStatuses.Incomplete;

    return isAllowed;
  }

  /**
   * Redirect to payment processing page (Express Pay / Bambora service)
   * */
  private submitPayment() {
    return this.paymentDataService
      .getPaymentSubmissionUrl(this.applicationId)
      .pipe(takeWhile(() => this.componentActive))
      .pipe(
        mergeMap(
          (jsonUrl) => {
            window.location.href = jsonUrl['url'];
            return jsonUrl['url'];
          },
          (err: any) => {
            if (err._body === 'Payment already made') {
              this.snackBar.open('Application payment has already been made, please refresh the page.', 'Fail', {
                duration: 3500,
                panelClass: ['red-snackbar']
              });
            }
          }
        )
      );
  }

  /**
   * Returns true if the form is valid
   * The method also populates the list of errors if the form is not valid
   */
  isValid(): boolean {
    this.showValidationMessages = false;
    let valid = true;
    this.validationMessages = this.listControlsWithErrors(this.form, this.getValidationErrorMap());
    const applicationTypeName = this.application && this.application.applicationType.name;

    this.markControlsAsTouched(this.form);
    // handle supporting documents for sole proprietor who submit marketing applications
    let marketing_soleprop =
      applicationTypeName === ApplicationTypeNames.Marketer && this.account.businessType === 'SoleProprietorship';

    if (this.proofOfZoning) {
      let zoningErrors = this.proofOfZoning.getValidationErrors();
      if (zoningErrors.length > 0) {
        valid = false;
        this.validationMessages = this.validationMessages.concat(zoningErrors);
      }
    }

    const serviceArea = Array.isArray(this.form.get('serviceAreas').value) ? this.form.get('serviceAreas').value : [];

    // occupant load is never persisted, so once the form is locked (LG review complete,
    // returning to submit and pay) this check can no longer be satisfied or corrected by the applicant.
    //if (this.showServiceArea() && serviceArea.length === 0 && (this.isLP() || ApplicationTypeNames.SpecialEventAreaEndorsement || ApplicationTypeNames.LoungeAreaEndorsment) )	{
    if (!this.form.disabled) {
      if (this.showServiceArea() && serviceArea.length === 0) {
        valid = false;
        this.validationMessages.push('At least one service area is required.');
      } else {
        if (!this.isOccupantLoadCorrect()) {
          valid = false;
          this.validationMessages.push(
            'The sum of occupant loads across all service areas does not match the total occupant load entered in the total occupant load field.'
          );
        }
      }
    }

    // optional for this application type
    const signageNotRequired =
      applicationTypeName === ApplicationTypeNames.LiquorLicenceTransfer ||
      applicationTypeName === ApplicationTypeNames.MFG ||
      applicationTypeName === ApplicationTypeNames.LRSTransferofLocation;

    //    if ((this.establishmentNameIsChanging() || !signageNotRequired)
    //      && this.application.applicationType.signage === FormControlState.Show
    //       && ((this.uploadedSignageDocuments || 0) < 1)) {
    //      valid = false;
    //      this.validationMessages.push('At least one signage document is required.');
    //    }

    if (
      this.application.applicationType.validInterest === FormControlState.Show &&
      (this.uploadedValidInterestDocuments || 0) < 1
    ) {
      valid = false;
      this.validationMessages.push('At least one proof of ownership document is required.');
    }

    if (this.showSitePlan() && (this.uploadedSitePlanDocuments || 0) < 1) {
      valid = false;
      this.validationMessages.push('At least one site plan document is required.');
    }

    if (this.showExteriorRenderings() && (this.uploadedPhotosOrRenderingsDocuments || 0) < 1) {
      valid = false;
      this.validationMessages.push('At least one store exterior rendering or photo is required.');
    }

    if (this.showLEDocumentSection()) {
      if (this.businessTypeIsPrivateCorporation() && (this.uploadedCentralSecuritiesRegisterDocuments || 0) < 1) {
        valid = false;
        this.validationMessages.push('At least one Central Securities Register document is required.');
      }

      if ((this.businessTypeIsSociety() || this.businessTypeIsCorporation()) && (this.uploadedNOA || 0) < 1) {
        valid = false;
        this.validationMessages.push('At least one Notice of Articles document is required.');
      }

      if (this.account.isOtherBusinessType() && (this.uploadedOrganizationDetails || 0) < 1) {
        valid = false;
        this.validationMessages.push('At least one Organization Details document is required.');
      }

      if (this.businessTypeIsPartnership() && (this.uploadedPartnershipAgreement || 0) < 1) {
        valid = false;
        this.validationMessages.push('At least one Partnership Agreement document is required.');
      }
    }

    if (
      this.application.applicationType.floorPlan === FormControlState.Show &&
      this.application.applicationType.name !== ApplicationTypeNames.LRSTransferofLocation && // optional for this application type
      (this.uploadedFloorPlanDocuments || 0) < 1
    ) {
      valid = false;
      this.validationMessages.push('At least one floor plan document is required.');
    }

    if (
      this.application.applicationType.name === ApplicationTypeNames.ApplicationToTransitionToLiquorPrimaryLicence && // optional for this application type
      (this.uploadedletterOfIntentDocuments || 0) < 1
    ) {
      valid = false;
      this.validationMessages.push('At least one letter of intent is required.');
    }

    if (
      this.application.applicationType.showPropertyDetails &&
      !this.form.get('establishmentName').value &&
      this.application.applicationType.name !== ApplicationTypeNames.RequestTermChange &&
      this.application?.applicationType?.name != ApplicationTypeNames.TiedHouseExemptionApplication
    ) {
      valid = false;
      this.validationMessages.push('Establishment name is required.');
    }
    //If LP the description1 is the Establishment Type which is required
    if (this.application?.applicationType?.name === ApplicationTypeNames.LP && !this.form.get('description1').value) {
      valid = false;
      this.validationMessages.push('Establishment Type is required.');
    }
    //LCSD-5784 the description1 is the Tied House Exemption Removal Identity Licnece JobNumber which is required.
    if (
      this.application?.applicationType?.name === 'Tied House Exemption Removal' &&
      !this.form.get('description1').value
    ) {
      valid = false;
      this.validationMessages.push('Identify licence job number is required.');
    }
    if (applicationTypeName === ApplicationTypeNames.CannabisRetailStore && this.submittedApplications >= 8) {
      valid = false;
      this.validationMessages.push('Only 8 applications can be submitted');
    }

    if (!this.isHoursOfSaleValid() || !this.isHoursOfSalePopulated()) {
      valid = false;
      this.validationMessages.push('Hours of sale are required');
    }

    if (this.application.applicationType.showOwnershipDeclaration) {
      if (
        !this.form.get('isOwner').value &&
        !(this.form.get('isOwnerBusiness') && this.form.get('isOwnerBusiness').value)
      ) {
        valid = false;
        this.validationMessages.push('Only the owner of the business may submit this information');
      }

      if (!this.form.get('hasValidInterest').value) {
        valid = false;
        this.validationMessages.push(
          'The owner of the business must own or have an agreement to purchase the proposed establishment, or, be the lessee or have a binding agreement to lease the proposed establishment'
        );
      }

      if (!this.form.get('willHaveValidInterest').value) {
        valid = false;
        this.validationMessages.push('Ownership or the lease agreement must be in place at the time of licensing');
      }
    }
    if (
      this.application?.applicationType?.name === ApplicationTypeNames.DormancyReinstatement &&
      (this.proofOfValidInterestDocuments || 0) < 1
    ) {
      valid = false;
      this.validationMessages.push('At least one proof of valid interest document is required.');
    }
    // special validation for RLRS

    if (
      this.form.get('isRlrsLocatedInRuralCommunityAlone') &&
      this.form.get('isRlrsLocatedAtTouristDestinationAlone') &&
      this.form.get('isRlrsLocatedInRuralCommunityAlone').value &&
      this.form.get('isRlrsLocatedInRuralCommunityAlone').value !== 845280000 && // NOT YES
      !this.form.get('isRlrsLocatedAtTouristDestinationAlone').value // NO VALUE FOR IS LOCATED AT TOURIST DESTINATION ALONE
    ) {
      valid = false;
      this.validationMessages.push(
        'Please enter a value for Is the proposed RLRS located in a tourist destination resort with no other RLRS?'
      );
    }

    if (
      this.form.get('isRlrsLocatedAtTouristDestinationAlone') &&
      this.form.get('rlrsResortCommunityDescription') &&
      this.form.get('isRlrsLocatedAtTouristDestinationAlone').value &&
      this.form.get('isRlrsLocatedAtTouristDestinationAlone').value === 845280000 && // IS YES
      !this.form.get('rlrsResortCommunityDescription').value // NO VALUE FOR DESCRIPTION
    ) {
      valid = false;
      this.validationMessages.push('Resort community description is required.');
    }

    if (
      this.application?.applicationType?.name === 'Picnic Area Endorsement' &&
      this.application?.applicationType?.showZoningDeclarations
    ) {
      if (!this.form.get('picnicReadAndAccept').value || this.form.get('picnicReadAndAccept').value == 0) {
        valid = false;
        this.validationMessages.push(
          'Please confirm have picnic area declaration read and understand the term and conditions.'
        );
      }
      if (!this.form.get('picnicConfirmZoning').value || this.form.get('picnicConfirmZoning').value == 0) {
        valid = false;
        this.validationMessages.push(
          'Please confirm  picnic area declaration local zoning allows for the operation of a picnic area endorsement.'
        );
      }
      if (!this.form.get('picnicConfirmLGFNCapacity').value || this.form.get('picnicConfirmLGFNCapacity').value == 0) {
        valid = false;
        this.validationMessages.push(
          'Please confirm  picnic area declaration local government/First Nation supports the proposed capacity for the picnic area endorsement.'
        );
      }
    }
    if (
      this.form.get('uploadDeclarations').value != true &&
      (this.application?.applicationType.name == ApplicationTypeNames.LoungeAreaEndorsment ||
        this.application?.applicationType.name == ApplicationTypeNames.SpecialEventAreaEndorsement)
    ) {
      valid = false;
      this.validationMessages.push('Requirements For Operating is required.');
    }

    if (
      !this.form.get('productsListAndDescription').value &&
      this.application.applicationType.name === ApplicationTypeNames.MFG &&
      this.form.get('licenceSubCategory').value != 'Co-Packer'
    ) {
      valid = false;
      this.validationMessages.push('Please add products list and description.');
    }

    if (this.showZoning() && this.application.isPermittedInZoning != true) {
      this.validationMessages.push('Zoning Declaration is required.');
    }

    if (this.isTemporaryRelocation() && !this.form.get('temporaryRelocationCriteria').value) {
      valid = false;
      this.validationMessages.push('Temporary relocation criteria is required.');
    }

    if (this.application?.applicationType.name == ApplicationTypeNames.MFG) {
      if (
        this.form.get('licenceSubCategory').value === 'Brewery' &&
        (this.form.get('mfrSupInfoReadUnderstand').value != true ||
          this.form.get('mfrSupInfoOwnRent').value != true ||
          this.form.get('mfrSupInfoProductionEquipment').value != true)
      ) {
        valid = false;
        this.validationMessages.push('Manufacture supporting Information is required.');
      }

      if (
        this.form.get('licenceSubCategory').value === 'Winery' &&
        (this.form.get('mfrSupInfoReadUnderstand').value != true ||
          this.form.get('mfrSupInfoOwnRent').value != true ||
          this.form.get('mfrSupInfoProductionEquipment').value != true)
      ) {
        valid = false;
        this.validationMessages.push('Manufacture supporting Information is required.');
      }

      if (
        this.form.get('licenceSubCategory').value === 'Co-Packer' &&
        this.form.get('mfrSupInfoReadUnderstand').value != true
      ) {
        valid = false;
        this.validationMessages.push('Manufacture supporting Information is required.');
      }

      if (
        this.form.get('licenceSubCategory').value === 'Distillery' &&
        (this.form.get('mfrSupInfoReadUnderstand').value != true ||
          this.form.get('mfrSupInfoOwnRent').value != true ||
          this.form.get('mfrSupInfoProductionEquipment').value != true)
      ) {
        valid = false;
        this.validationMessages.push('Manufacture supporting Information is required.');
      }
    }
    if (
      this.application?.applicationType.name == 'Temporary Delicensing' ||
      this.application?.applicationType.name == 'Temporary Patron Participation Entertainment Endorsement'
    ) {
      if (!this.form.get('tempSuspensionOrPatronParticipationStart').value) {
        valid = false;
        this.validationMessages.push('Start date is required.');
      }
      if (!this.form.get('tempSuspensionOrPatronParticipationEnd').value) {
        valid = false;
        this.validationMessages.push('End date is required.');
      }
      if (
        this.form.get('tempSuspensionOrPatronParticipationEnd').value <
        this.form.get('tempSuspensionOrPatronParticipationStart').value
      ) {
        valid = false;
        this.validationMessages.push('Start date should be before the end date.');
      }
    }
    if (this.application?.applicationType?.name == ApplicationTypeNames.ManufacturerLocationChange) {
      if (this.application.relocateOnSiteStore == true && this.application.confirmPermitsRetailSales != true) {
        valid = false;
        this.validationMessages.push(
          'Please confirm that zoning at the proposed location permits retail sales for off-site consumption.'
        );
      }
      if (
        this.application.relocatePicnicAreaEndorsement == true &&
        this.application.confirmrelocatePicnicAreaEndorsement != true
      ) {
        valid = false;
        this.validationMessages.push(
          'Please confirm that zoning at the proposed location permits the operation of picnic area endorsement.'
        );
      }
      if (this.application.relocateWinaryLicence == true && this.application.confirmRelocateWinaryLicence != true) {
        valid = false;
        this.validationMessages.push(
          'Please confirm that you are understanding of the following requirements for a winery licence.'
        );
      }
    }
    //Dormancy
    if (this.application?.applicationType?.name == ApplicationTypeNames.Dormancy) {
      if (this.form.get('affirmInformationProividedTrueAndComplete').value != true) {
        valid = false;
        this.validationMessages.push('Please Affirm Information Proivided True And Complete.');
      }
      if (this.form.get('validInterestEstablishmentLocation').value != true) {
        valid = false;
        this.validationMessages.push('Please Affirm it is Valid Interest Establishment Location.');
      }
      if (this.form.get('validInterestDormancyPeriod').value != true) {
        valid = false;
        this.validationMessages.push('Please Affirm it is Valid Interest Dormancy Period.');
      }
    }
    // 2024-02-06 LCSD-6170 waynezen: Add form-level Validation errors for Patio fields
    if (this.form.get('isHasPatio') && this.getHasPatio() === true) {
      if (!this.isValidYesNoFieldRequireTrue('isBoundingSufficientForControl')) {
        valid = false;
        this.validationMessages.push(
          'Patio service bounding - For you to monitor and control patron entry and exit? Field is required.'
        );
      }
      if (!this.isValidYesNoFieldRequireTrue('isBoundingSufficientToDefine')) {
        valid = false;
        this.validationMessages.push(
          'Patio service bounding - To visually and physically define the service area? Field is required.'
        );
      }
      if (!this.isValidYesNoFieldRequireTrue('isAdequateCare')) {
        valid = false;
        this.validationMessages.push(
          'Patio area - You will take appropriate measures to maintain care and control? Field is required.'
        );
      }
    }

    if (
      this.LGApprovalsFeatureIsOn &&
      this.showFormControl(this.application.applicationType.lGandPoliceSelectors) &&
      this.application.applicationType.lGandPoliceSelectors !== FormControlState.ReadOnly &&
      !this.form.disabled
    ) {
      if (this.policeJurisdictionReqInProgress) {
        valid = false;
        this.validationMessages.push('Please wait for the police jurisdictions to finish loading.');
      } else if (!this.isAvailableJurisdiction(
        'policeJurisdiction', this.policeJurisdictionTextSearch, this.postalCodePoliceJurisdictions
      )) {
        valid = false;
        this.validationMessages.push('Please select an available police jurisdiction.');
      }
      // A pending name search must not hide a missing selection.
      if ((!this.INRequestInProgress || this.localGovernmentTextSearch) && !this.isAvailableJurisdiction(
        'indigenousNation', this.localGovernmentTextSearch, this.postalCodeLocalGovernments
      )) {
        valid = false;
        this.validationMessages.push('Please select an available local government or Indigenous Nation.');
      }
    }

    return valid && (this.form.valid || this.form.disabled);
  }

  isValidOrNotTouchedRequireTrue(field: string) {
    return this.form.get(field).value == 1 || !this.form.get(field).touched;
  }

  // 2024-02-16 LCSD-6975 waynezen:
  private isPatioActive(appType: ApplicationType): boolean {
    let hasPatio = false;

    if (appType && appType.hasPatio) {
      hasPatio = true;
    }
    return hasPatio;
  }

  private getHasPatio(): boolean {
    let appType = this?.application?.applicationType;

    if (this.isPatioActive(appType)) {
      return true;
    } else {
      let hasPatio: boolean = this.form.get('isHasPatio').value;
      return hasPatio;
    }
  }

  // 2024-02-06 LCSD-6170 waynezen: Validation function for Dyn 365 Field defined as 2-option and drop-down values=Yes / No and Required
  isValidYesNoFieldRequireTrue(field: string): boolean {
    let chkboxValidator = this.form.get(field).hasValidator(Validators.required);
    let chkboxVal = this.form.get(field)?.value;

    if (chkboxValidator && chkboxVal !== true) {
      // field is required but value isn't true - return fail.
      return false;
    } else {
      return true;
    }
  }

  relocateWinaryLicenceChanged() {
    if (this.application.relocateWinaryLicence == undefined || this.application.relocateWinaryLicence == false) {
      this.application.relocateWinaryLicence = true;
    } else {
      this.application.relocateWinaryLicence = false;
    }
  }
  confirmRelocateWinaryLicenceChanged() {
    this.application.confirmRelocateWinaryLicence = !this.application.confirmRelocateWinaryLicence;
  }
  showLEDocumentSection(): boolean {
    const show = this?.application?.applicationType?.hasLESection && !this.isOpenedByLGForApproval;
    return show;
  }

  showHoldsOtherManufactureLicence(): boolean {
    const show =
      [
        'Special Event Area Endorsement',
        'Lounge Area Endorsement',
        'MFG New Outdoor Patio',
        'Structural Changes to an Approved Lounge or Special Event Area(cap increase)'
      ].indexOf(this?.application?.applicationType?.name) !== -1;
    return show;
  }

  showSubmitToLG(): boolean {
    // local governments don't submit to themselves...
    let show =
      (this?.application?.applicationType?.isShowLGINApproval ||
        this?.application?.applicationType?.isShowLGZoningConfirmation) &&
      this.account.businessType !== 'LocalGovernment' &&
      !this.lGHasApproved() &&
      !this.lGHasRejected() &&
      (this.form.get('holdsOtherManufactureLicence1').value == false ||
        this.form.get('holdsOtherManufactureLicence2').value == false) &&
      this?.application?.applicationStatus === 'Intake';
    return show;
  }

  getValidationErrorMap() {
    let errorMap = {
      establishmentName: ((_) => {
        let control = this.getEstablishmentLabel(<ApplicationTypeNames>this.application.applicationType.name);
        let message = '';
        if (this.form && this.form.get('establishmentName')) {
          let errors = this.form.get('establishmentName').errors;
          if (errors && errors.required) {
            message += `${control} is required`;
          } else if (errors && errors.forbiddenName) {
            message += `The store name contains at least one word that doesn’t comply with naming requirements.`;
          }
        }
        return message;
      })(),

      signatureAgreement:
        'Please affirm that all of the information provided for this application is true and complete',

      description1: 'Please enter a description',
      IsReadyProductNotVisibleOutside: 'Please confirm that product will not be visible from the outside',
      serviceAreas: 'All service area rows must be complete',

      additionalPropertyInformation: 'Please enter additional property information',
      applyingPerson: 'Please enter the applying person',
      authorizedToSubmit: 'Please affirm that you are authorized to submit the application',
      'capacityArea.capacity': 'Please enter capacity area',
      contactPersonEmail: "Please enter the business contact's email address",
      contactPersonFirstName: "Please enter the business contact's first name",
      contactPersonLastName: "Please enter the business contact's last name",
      contactPersonPhone: "Please enter the business contact's 10-digit phone number",
      contactPersonRole: 'Please enter the contact person role',

      establishmentAddressStreet: 'Please enter the street address',
      establishmentAddressCity: 'Please enter the city',
      establishmentAddressPostalCode: 'Please enter the postal code',
      establishmentEmail: 'Please enter the email address for the store',
      establishmentPhone: 'Please enter the store phone number',
      establishmentParcelId: 'Please enter the Parcel Identifier (format: 9 digits)',
      establishmentopeningdate: 'Please enter the store opening date',
      federalProducerNames: 'Please enter the name of federal producer',
      totalOccupantLoad: 'Please enter the total occupant load',
      hasValidInterest: 'Please enter a value for valid interest',
      indigenousNationId: 'Please select the Indigenous nation',
      isAlr: 'Please indicate ALR status',
      isLocatedInGroceryStore: 'Please specify if the establishment is located in a grocery store.',
      isOwnerBusiness: 'Please enter a value for owner business',
      isPackaging: 'Please enter a value for packaging',
      isPermittedInZoning: 'Please enter a value for permitted in zoning',
      isReadyDisplays: 'Please confirm displays are ready',
      isReadyExtranceExit: 'Please confirm the exit is ready',
      isReadyFireAlarm: 'Please confirm the fire alarm is ready',
      isReadyIntruderAlarm: 'Please confirm the intruder alarm is ready',
      isReadyLockedCases: 'Please confirm locked cases are ready',
      isReadyLockedStorage: 'Please confirm locked storage is ready',
      isReadyNameBranding: 'Please confirm branding is ready',
      isReadyPerimeter: 'Please confirm perimeter is ready',
      isReadyProductNotVisibleOutside: 'Please confirm product is not visible outside',
      isReadyRetailArea: 'Please confirm retail area is ready',
      isReadyStorage: 'Please confirm storage is ready',
      isReadySurveillanceNotice: 'Please confirm surveilance notice is ready',
      isReadyValidInterest: 'Please confirm valid interest is ready',
      isReadyWorkers: 'Please confirm workers are ready',
      lGApprovalDecision: 'Please enter a value for local government approval decision',
      lGContactEmail: 'Please enter a value for local government contact email',
      lGContactPhone: 'Please enter a value for local government contact phone',
      lGDecisionComments: 'Please enter a value for local government decision comments',
      lGDecisionSubmissionDate: 'Please enter a value for local government decision submission date',
      lGNameOfOfficial: 'Please enter a value for local government name of official',
      lGTitlePosition: 'Please enter a value for local government title of position',
      lgZoning: 'Please enter a value for local government zoning',
      licenceSubCategory: 'Please select the licence sub category',
      liquorIndustryConnections:
        'Please specify whether you or any of your shareholders, have any connection with a distillery, brewery or winery',
      liquorIndustryConnectionsDetails: 'Please enter industry connection details',
      locatedAboveDescription: 'Please enter a value for located above description',
      mfgAcresOfFruit: 'Please enter a value for acres of fruit',
      mfgAcresOfGrapes: 'Please enter a value for acres of grapes',
      mfgAcresOfHoney: 'Please enter a value for acres of honey',
      mfgBrewPubOnSite: 'Please enter a value for brew pub on site',
      mfgMeetsProductionMinimum: 'Please enter a value for meets production minimum',
      mfgPipedInProduct: 'Please enter a value for brew pub on site',
      mfgStepBlending: 'Please enter a value for manufacturing blending step',
      mfgStepCrushing: 'Please enter a value for manufacturing crushing step',
      mfgStepFiltering: 'Please enter a value for manufacturing filtering step',
      mfgStepSecFermOrCarb: 'Please enter a value for manufacturing secondary fermentation or carbonation step',
      mfgUsesNeutralGrainSpirits: 'Please enter a value for manufacturing use of neutral grain spirits',
      otherBusinesses: 'Please enter a value for other businesses',
      otherBusinessesDetails: 'Please enter a value for other business details',
      patioAccessControlDescription: 'Please enter a value for patio access control description',
      patioAccessDescription: 'Please enter a value for patio access description',
      patioCompDescription: 'Please enter a value for patio comp description',
      patioIsLiquorCarried: 'Please enter a value for patio liquor carried',
      patioLiquorCarriedDescription: 'Please enter a value for patio liquor carried description',
      patioLocationDescription: 'Please enter a value for patio location description',
      patioServiceBar: 'Please enter a value for patio service bar',
      pidList: 'Please enter a value for PID list',
      policeJurisdictionId: 'Please enter a value for police jurisdiction',
      previousApplication: 'Please enter a value for previous application',
      previousApplicationDetails: 'Please enter a value for previous application details',
      proposedChange: 'Please specify if the store’s exterior will change',
      registeredEstablishment: 'Please enter a value for registered establishment number',
      renewalBranding: 'Please enter a value for renewal branding',
      renewalBusinessType: 'Please enter a value for renewal business type',
      renewalCriminalOffenceCheck: 'Please enter a value for renewal criminal offence check',
      renewalDUI: 'Please enter a value for renewal DUI check',
      renewalEstablishmentAddress: 'Please enter a value for renewal establishment address',
      renewalFloorPlan: 'Please enter a value for renewal floor plan',
      renewalOrgLeadership: 'Please enter a value for renewal organization leadership',
      renewalOutstandingFines: 'Please enter a value for renewal outstanding fines',
      renewalShareholders: 'Please enter a value for renewal shareholder',
      renewalSignage: 'Please enter a value for renewal signage',
      renewalSiteMap: 'Please enter a value for renewal site map',
      renewalThirdParty: 'Please enter a value for renewal third party',
      renewalTiedhouse: 'Please enter a value for renewal tied house',
      renewalUnreportedSaleOfBusiness: 'Please enter a value for renewal unreported sale of business',
      renewalValidInterest: 'Please enter a value for renewal valid interest',
      renewalZoning: 'Please enter a value for renewal zoning',
      renewalkeypersonnel: 'Please enter a value for renewal key personnel',
      resolutionDocsUploaded: 'Please enter a value for renewal documentation uploaded',
      ruralAgencyStoreAppointment: 'Please specify if you hold a Rural Agency Store Appointment',
      tiedhouseFederalInterest: 'Please enter a value for tied house federal interest',
      willHaveValidInterest: 'Please enter a value for will have valid interest',
      zoningStatus: 'Please enter a value for zoning status',
      pin: 'Please enter a PIN or PID',
      policeJurisdiction: 'Please select a police jurisdiction for the establishment',
      indigenousNation: 'Please select a local government or an Indigenous Nation',
      hasReadTeamAndCondition: 'Please confirm have read team and conditions',
      isLocalZoningAllow: 'Please confirm local zoning allow',
      isLGFNSuport: 'Please confirm LG/FN support',
      federalLicenceNumber: 'Please enter the Federal licence number',
      federalLicenceName: 'Please enter the Federal licence name',
      fpAddressStreet: 'Please enter the Federal production street address',
      fpAddressCity: 'Please enter the Federal production city',
      fpAddressPostalCode: 'Please enter the Federal production postal code'
    };

    // add the dynamic fields to the error map.
    if (this.dynamicsForm) {
      this.dynamicsForm.tabs.forEach(function (tab) {
        tab.sections.forEach(function (section) {
          if (section.fields) {
            section.fields.forEach(function (field) {
              if (field.required) {
                if (!errorMap[field.datafieldname]) {
                  errorMap[field.datafieldname] = field.name + ' is required';
                }
              }
            }, this);
          }
        }, this);
      }, this);
    }

    return errorMap;
  }

  /**
   * Dialog to confirm the application cancellation (status changed to "Termindated")
   */
  cancelApplication() {
    const dialogConfig = {
      disableClose: true,
      autoFocus: true,
      width: '400px',
      height: '200px',
      data: {
        establishmentName: this.application.establishmentName,
        applicationName: this.application.name
      }
    };

    // open dialog, get reference and process returned data from dialog
    const dialogRef = this.dialog.open(ApplicationCancellationDialogComponent, dialogConfig);
    dialogRef
      .afterClosed()
      .pipe(takeWhile(() => this.componentActive))
      .subscribe((cancelApplication) => {
        if (cancelApplication) {
          // delete the application.
          this.busy = this.applicationDataService
            .cancelApplication(this.applicationId)
            .pipe(takeWhile(() => this.componentActive))
            .subscribe(
              () => {
                this.savedFormData = this.form.value;
                this.router.navigate(['/dashboard']);
              },
              () => {
                this.snackBar.open('Error cancelling the application', 'Fail', {
                  duration: 3500,
                  panelClass: ['red-snackbar']
                });
                console.error('Error cancelling the application');
              }
            );
        }
      });
  }

  businessTypeIsPartnership(): boolean {
    return (
      this.account &&
      ['GeneralPartnership', 'LimitedPartnership', 'LimitedLiabilityPartnership', 'Partnership'].indexOf(
        this.account.businessType
      ) !== -1
    );
  }

  businessTypeIsPrivateCorporation(): boolean {
    return (
      this.account &&
      ['PrivateCorporation', 'UnlimitedLiabilityCorporation', 'LimitedLiabilityCorporation'].indexOf(
        this.account.businessType
      ) !== -1
    );
  }

  businessTypeIsCorporation(): boolean {
    return (
      this.businessTypeIsPrivateCorporation() ||
      (this.account && ['PublicCorporation'].indexOf(this.account.businessType) !== -1)
    );
  }

  businessTypeIsSoleProp(): boolean {
    return this.account && ['SoleProprietorship'].indexOf(this.account.businessType) !== -1;
  }

  businessTypeIsSociety(): boolean {
    return this.account && ['Society'].indexOf(this.account.businessType) !== -1;
  }

  canRenameEstablishment(): boolean {
    return (
      this.application?.applicationType?.name === ApplicationTypeNames.LiquorLicenceTransfer ||
      (this.application?.applicationType?.establishmentName !== FormControlState.ReadOnly &&
        this.showFormControl(this.application?.applicationType?.currentEstablishmentAddress))
    );
  }

  isCRSRenewalApplication(): boolean {
    return (
      this.application &&
      this.application.applicationType &&
      [
        ApplicationTypeNames.CRSRenewal.toString(),
        ApplicationTypeNames.CRSRenewalLate30.toString(),
        ApplicationTypeNames.CRSRenewalLate6Months.toString()
      ].indexOf(this.application.applicationType.name) !== -1
    );
  }

  isFormControlDisabled(fieldName: string): boolean {
    return this.form.controls[fieldName].disabled;
  }

  getEstablishmentLabel(applicationTypeName: ApplicationTypeNames): string {
    let label = 'Establishment Name';
    if (
      [ApplicationTypeNames.CRSTransferofOwnership, ApplicationTypeNames.CRSLocationChange].indexOf(
        applicationTypeName
      ) !== -1
    ) {
      label = 'Name of the Proposed Establishment';
    } else if (applicationTypeName === ApplicationTypeNames.CRSEstablishmentNameChange) {
      label = 'Proposed New Name';
    }
    return label;
  }

  getAreaCategoryNumber(categoryName: string): number {
    switch (categoryName) {
      case 'OutsideArea':
        return AreaCategory.OutsideArea;
      case 'Service':
        return AreaCategory.Service;
      case 'Capacity':
        return AreaCategory.Capacity;
    }
  }

  isLP(): boolean {
    return (
      this.application?.applicationType?.name === ApplicationTypeNames.LP ||
      this.application?.applicationType?.name === ApplicationTypeNames.LPR ||
      this.application?.applicationType?.name === ApplicationTypeNames.LPC
    );
  }

  isTemporaryRelocation(): boolean {
    return this.application?.applicationType?.name === ApplicationTypeNames.LRSTemporaryRelocation;
  }

  updateDynamicValidation() {
    let useDynamicValidation = true;

    // special case for Lounge Area and Special Event Area Endorsement.
    // If the patio checkbox is false then do not include the dynamic fields in validation.
    if (this.form.get('isHasPatio') && this.form.get('isHasPatio').enabled && !this.getHasPatio()) {
      useDynamicValidation = false;
    } else {
      // loop through the dynamic form, updating validators.
      if (this.dynamicsForm) {
        this.dynamicsForm.tabs.forEach(function (tab) {
          tab.sections.forEach(function (section) {
            if (section.fields) {
              section.fields.forEach(function (field) {
                this.form.controls[field.datafieldname].clearValidators();
                if (useDynamicValidation === true) {
                  if (field.required) {
                    this.form.controls[field.datafieldname].setValidators([Validators.required]);
                  }
                }
              }, this);
            }
          }, this);
        }, this);
      }
    }
  }

  showValidInterestforTransfer() {
    return (
      this.application.applicationType.name === ApplicationTypeNames.LiquorLicenceTransfer &&
      (this.application.licenseType === 'Licensee Retail Store' ||
        this.application.licenseType === 'Wine Store' ||
        this.application.licenseType === 'Rural Licensee Retail Store')
    );
  }

  showDynamicForm(formReference, tabs) {
    if (this.form.get('isHasPatio').enabled) {
      this.updateDynamicValidation();

      return this.getHasPatio();
    }
    return formReference && tabs;
  }

  onLicenceSelect(assignedLicence: RelatedLicence) {
    this.licenseToRemove = assignedLicence;
    this.form.get('description1').patchValue(this.licenseToRemove.name);
  }

  validateInput(event: Event): void {
    const input = event.target as HTMLInputElement;
    input.value = input.value.replace(/-/g, '');
  }

  isOccupantLoadCorrect(): Boolean {
    if (this.hideOcupantLoadFields()) {
      this.form.get('totalOccupantLoadExceed').disable();
      return true;
    }

    const serviceArea = Array.isArray(this.form.get('serviceAreas').value) ? this.form.get('serviceAreas').value : [];
    let totalCapacity = serviceArea.reduce((sum, item) => Number(sum + +item.capacity), 0);
    let totalOccupantLoad = this.form.get('totalOccupantLoad').value | 0;
    const isExceeded: boolean = totalCapacity > totalOccupantLoad;
    if (isExceeded) {
      this.form.get('totalOccupantLoadExceed').enable();
      this.form.get('totalOccupantLoadExceed').enable();
      this.showOccupantLoadCheckBox = true;
    } else {
      this.form.get('totalOccupantLoadExceed').disable();
      this.form.get('totalOccupantLoadExceed').disable();
      this.showOccupantLoadCheckBox = false;
    }
    return this.form.get('totalOccupantLoadExceed').value === true || !isExceeded;
  }

  //Check if applicant is waiting for LG approcval or has been approved by LG.
  //In this case do not block user to pay and submit if the fields are empty
  hideOcupantLoadFields(): Boolean {
    return this.isOpenedByLGForApproval || this.lGHasApproved();
  }

  private hasInvoiceTriggerRun(): boolean {
    const hasRun: boolean = this?.application?.invoiceTrigger === 1;
    return hasRun;
  }

  onAddressOptionSelect(event: any) {
    const selectedAddress: Address = event.option.value;
    this.form.get('establishmentAddressStreet').setValue(selectedAddress.fullAddress);
    this.form.get('establishmentAddressCity').setValue(selectedAddress.localityName);
    this.form.get('establishmentParcelId').setValue('');

    if (
      selectedAddress &&
      selectedAddress.siteID !== undefined &&
      selectedAddress.siteID !== null &&
      selectedAddress.siteID !== ''
    ) {
      this.addressService.getPid(selectedAddress.siteID).subscribe(
        (response: string) => {
          try {
            const parsedResponse = JSON.parse(JSON.stringify(response));

            const pids = parsedResponse.pids;

            // Check if the key exists and print the value
            if (pids !== undefined) {
              const pidArray = pids.split('|');
              if (pidArray.length == 1) {
                this.form.get('establishmentParcelId').setValue(pidArray[0]);
              }
            } else {
              // console.log("Key 'pids' does not exist in the response.");
            }
          } catch (error) {
            //console.error('Error parsing JSON:', error);
          }
        },
        (error) => {
          //  console.error('Error fetching data:', error);
        }
      );
    }
  }

  showPoliceInformationCheckUpload(): boolean {
    return this?.application?.applicationType?.showPoliceInformationCheckUpload;
  }
}
