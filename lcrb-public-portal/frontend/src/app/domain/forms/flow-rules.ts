// Which fields apply to the answers, and what is wrong with the answers. The backend checks the same rules again.
import {
  YES_NO,
  type Answers,
  type Condition,
  type FieldConfig,
  type FileLimits,
  type FlowStep,
  type FormFile,
  type Option,
} from './flow-config';

export interface FieldError {
  name: string;
  label: string;
  error: string;
}

export interface SummaryRow {
  label: string;
  value: string;
}

const BC_POSTAL = /^[A-Za-z]\d[A-Za-z] ?\d[A-Za-z]\d$/;
const EMAIL = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;
const PHONE = /^[\s\-+()]*(\d[\s\-+()]*){10,}$/;

const TIME = /^([01]\d|2[0-3]):[0-5]\d(:[0-5]\d(\.\d+)?)?$/;

const isEmpty = (value: unknown): boolean =>
  value === undefined ||
  value === null ||
  value === false ||
  (typeof value === 'string' && value.trim() === '') ||
  (Array.isArray(value) && value.length === 0);

/** The local date as YYYY-MM-DD, so it compares as text with a date field. */
function localDate(daysFromNow = 0): string {
  const d = new Date();
  d.setDate(d.getDate() + daysFromNow);
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;
}

/** A real date as YYYY-MM-DD. UTC here only finds days such as February 30. */
function isDate(text: string): boolean {
  const date = new Date(`${text}T00:00:00Z`);
  return !Number.isNaN(date.getTime()) && date.toISOString().slice(0, 10) === text;
}

export const optionsOf = (field: FieldConfig): Option[] =>
  field.options ?? (field.type === 'radio' ? YES_NO : []);

export function isVisible(item: Condition, answers: Answers): boolean {
  const rule = item.visibleWhenEquals;
  return (
    (item.visibleWhen?.(answers) ?? true) &&
    (!rule || [answers[rule.field]].flat().some((v) => [rule.value].flat().includes(String(v))))
  );
}

export const visibleFields = (step: FlowStep, answers: Answers): FieldConfig[] =>
  step.sections
    .filter((section) => isVisible(section, answers))
    .flatMap((section) => section.fields.filter((field) => isVisible(field, answers)));

/** Drops the answers of hidden fields. A hidden answer can show or hide other fields, so it repeats until nothing changes. */
export function withoutHidden(steps: FlowStep[], answers: Answers): Answers {
  const names = new Set(
    steps.flatMap((step) => step.sections.flatMap((s) => s.fields.map((field) => field.name))),
  );
  let kept = answers;
  // The limit stops two conditions that contradict each other.
  for (let round = 0; round <= names.size; round++) {
    const shown = new Set(
      steps.flatMap((step) => visibleFields(step, kept)).map((field) => field.name),
    );
    const next = Object.fromEntries(
      Object.entries(answers).filter(([name]) => shown.has(name) || !names.has(name)),
    );
    if (Object.keys(next).join() === Object.keys(kept).join()) {
      break;
    }
    kept = next;
  }
  return kept;
}

/** A checkbox shows as checked only for `true`, so other stored values are no answer. */
const hasAnswer = (field: FieldConfig, answers: Answers): boolean =>
  field.type === 'checkbox' ? answers[field.name] === true : !isEmpty(answers[field.name]);

/** False for a stored value that the form cannot show, for example after a change of the options. */
function isOption(field: FieldConfig, value: unknown): boolean {
  if (!['select', 'radio', 'checkbox-group'].includes(field.type)) {
    return true;
  }
  if (Array.isArray(value) !== (field.type === 'checkbox-group')) {
    return false;
  }
  return [value].flat().every((v) => optionsOf(field).some((o) => o.value === String(v)));
}

/** The error message of a field, or undefined for a valid answer. */
export function fieldError(field: FieldConfig, answers: Answers): string | undefined {
  const rules = field.validation ?? {};
  const value = answers[field.name];
  if (!hasAnswer(field, answers)) {
    const required = rules.required || field.required;
    if (!required) {
      return rules.validate?.(value, answers);
    }
    if (typeof required === 'string') {
      return required;
    }
    return field.type === 'checkbox'
      ? 'You must check this box to continue.'
      : 'This field is required.';
  }

  if (!isOption(field, value)) {
    return 'Select an option from the list.';
  }
  if (field.type === 'file') {
    const files = value as FormFile[];
    if (files.some((file) => file.status === 'uploading')) {
      return 'Wait until the upload is complete.';
    }
    return files.some((file) => file.status === 'failed')
      ? 'Remove the file that failed, then select it again.'
      : rules.validate?.(value, answers);
  }

  const text = String(value);
  if (field.type === 'date' && !isDate(text)) {
    return 'Enter a valid date.';
  }
  if (field.type === 'time' && !TIME.test(text)) {
    return 'Enter a valid time.';
  }
  if (rules.minLength !== undefined && text.length < rules.minLength) {
    return `Must be at least ${rules.minLength} characters.`;
  }
  if (rules.maxLength !== undefined && text.length > rules.maxLength) {
    return `Must be ${rules.maxLength} characters or fewer.`;
  }
  if ((rules.email || field.type === 'email') && !EMAIL.test(text)) {
    return 'Enter a valid email address.';
  }
  if (rules.postalCode && !BC_POSTAL.test(text)) {
    return 'Enter a valid postal code (e.g. V8W 9V1).';
  }
  if ((rules.phone || field.type === 'tel') && !PHONE.test(text)) {
    return 'Enter a valid phone number (at least 10 digits).';
  }
  const isNumber = field.type === 'number' || rules.min !== undefined || rules.max !== undefined;
  if (isNumber && !Number.isFinite(Number(value))) {
    return 'Enter a number.';
  }
  if (rules.min !== undefined && Number(value) < rules.min) {
    return `Must be ${rules.min} or greater.`;
  }
  if (rules.max !== undefined && Number(value) > rules.max) {
    return `Must be ${rules.max} or less.`;
  }
  if (rules.notPast && text < localDate()) {
    return 'Date cannot be in the past.';
  }
  if (rules.minDaysFromNow !== undefined && text < localDate(rules.minDaysFromNow)) {
    return `Date must be at least ${rules.minDaysFromNow} days from today.`;
  }
  if (rules.afterField) {
    const other = answers[rules.afterField.field];
    if (!isEmpty(other) && text < String(other)) {
      return rules.afterField.message ?? 'Must be on or after the start date.';
    }
  }
  // Unlike test(), search() keeps no position between two checks.
  if (rules.pattern && text.search(rules.pattern.re) === -1) {
    return rules.pattern.message;
  }
  return rules.validate?.(value, answers);
}

/** Advice that never stops the user. */
export function fieldWarning(field: FieldConfig, answers: Answers): string | undefined {
  const rule = field.validation?.warnIfWithinDays;
  const value = answers[field.name];
  return rule && !isEmpty(value) && String(value) < localDate(rule.days) ? rule.message : undefined;
}

export const stepErrors = (step: FlowStep, answers: Answers): FieldError[] =>
  visibleFields(step, answers).flatMap((field) => {
    const error = fieldError(field, answers);
    return error ? [{ name: field.name, label: field.label, error }] : [];
  });

/** The first check of a file. The backend checks it again. */
export function fileError(file: File, limits: FileLimits): string | undefined {
  const accepted = limits.accept.split(',').some((type) => {
    const wanted = type.trim().toLowerCase();
    if (wanted.startsWith('.')) {
      return file.name.toLowerCase().endsWith(wanted);
    }
    return wanted.endsWith('/*') ? file.type.startsWith(wanted.slice(0, -1)) : file.type === wanted;
  });
  if (!accepted) {
    return `${file.name}: this file type is not accepted. Use ${limits.types}.`;
  }
  return file.size > limits.maxMb * 1024 * 1024
    ? `${file.name}: the file is larger than ${limits.maxMb} MB.`
    : undefined;
}

/** The answers as the user saw them, for the review step and the submission. */
export const summaryRows = (steps: FlowStep[], answers: Answers): SummaryRow[] =>
  steps
    .flatMap((step) => visibleFields(step, answers))
    .filter((field) => hasAnswer(field, answers))
    .map((field) => {
      const labelOf = (value: unknown) =>
        field.type === 'file'
          ? (value as FormFile).name
          : value === true
            ? 'Yes'
            : (optionsOf(field).find((o) => o.value === String(value))?.label ?? String(value));
      return { label: field.label, value: [answers[field.name]].flat().map(labelOf).join(', ') };
    });
