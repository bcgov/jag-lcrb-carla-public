// The configuration of a step form: steps, sections and fields.

export type Answers = Record<string, unknown>;

export interface Option {
  value: string;
  label: string;
}

export const YES_NO: Option[] = [
  { value: 'yes', label: 'Yes' },
  { value: 'no', label: 'No' },
];

export type FieldType =
  | 'text'
  | 'email'
  | 'tel'
  | 'number'
  | 'date'
  | 'time'
  | 'textarea'
  | 'select'
  | 'radio'
  | 'checkbox'
  | 'checkbox-group'
  | 'file';

export interface FieldValidation {
  /** `true` gives the default message, a text gives a custom one. */
  required?: boolean | string;
  minLength?: number;
  maxLength?: number;
  min?: number;
  max?: number;
  email?: boolean;
  postalCode?: boolean;
  phone?: boolean;
  /** Today or later. */
  notPast?: boolean;
  minDaysFromNow?: number;
  /** Shows a warning for an early date. It never stops the user. */
  warnIfWithinDays?: { days: number; message: string };
  /** The same date as another field, or later. */
  afterField?: { field: string; message?: string };
  pattern?: { re: RegExp; message: string };
  /** Returns an error message, or undefined for a valid value. It also gets empty values. */
  validate?: (value: unknown, answers: Answers) => string | undefined;
}

/** Shows a field or a section only for some answers. */
export interface Condition {
  visibleWhen?: (answers: Answers) => boolean;
  visibleWhenEquals?: { field: string; value: string | string[] };
}

export interface FieldConfig extends Condition {
  name: string;
  label: string;
  type: FieldType;
  required?: boolean;
  placeholder?: string;
  hint?: string;
  /** For select, radio and checkbox-group. A radio without options shows Yes and No. */
  options?: Option[];
  validation?: FieldValidation;
  /** Plain-language explanation, shown in a popover next to the label. */
  help?: string;
  /** A text that the user must read before the answer, such as terms. */
  readBefore?: { title: string; paragraphs: { heading?: string; text: string }[] };
  /** For files: the requirements that the document must meet. */
  criteria?: string[];
  /** For files: the kind of document. */
  docType?:
    | 'floor-plan'
    | 'director-info'
    | 'incorporation'
    | 'lease'
    | 'lg-approval'
    | 'certificate'
    | 'generic';
  /** For floor plans: the field that gets the occupancy total. */
  autoPopulateField?: string;
  /** Set by the engine: the value comes from the account, and the user cannot change it. */
  locked?: { value: string; text: string };
}

/** A file of a file field. The page uploads it and gives its state to the engine. */
export interface FormFile {
  id: string;
  name: string;
  status: 'uploading' | 'ready' | 'failed';
  /** The reason of a failed upload. */
  error?: string;
}

export interface FileLimits {
  /** The value of the `accept` attribute, for example "application/pdf,image/*". */
  accept: string;
  /** The same types in words. */
  types: string;
  maxMb: number;
}

export interface FlowSection extends Condition {
  title: string;
  description?: string;
  info?: { variant?: 'info' | 'warning' | 'success' | 'error'; title?: string; body: string };
  fields: FieldConfig[];
  /** Number of columns on a wide screen. */
  columns?: 1 | 2 | 3;
}

export interface FlowStep {
  id: string;
  title: string;
  description?: string;
  sections: FlowSection[];
}

export interface FlowConfig {
  id: string;
  title: string;
  subtitle?: string;
  /** For example "$25.00". The review step shows it. */
  fee?: string;
  /** Address to open after a cancel, a save or a submission. */
  returnTo: string;
  currentNav?: string;
  steps: FlowStep[];
}

/** The last step of each form. The engine adds the summary and the fee above the declarations. */
export const REVIEW_STEP: FlowStep = {
  id: 'review',
  title: 'Review & Submit',
  description: 'Confirm and submit',
  sections: [
    {
      title: 'Declaration',
      fields: [
        {
          name: '__confirmAccuracy',
          label: 'I confirm that all information provided is accurate and complete.',
          type: 'checkbox',
          required: true,
        },
        {
          name: '__acknowledgeFalseInfo',
          label:
            'I understand that providing false information may result in refusal or revocation.',
          type: 'checkbox',
          required: true,
        },
      ],
    },
  ],
};
