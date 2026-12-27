// Fields that get their value or their options from the business account. The field name decides which data it gets.
import type { Answers, FieldConfig, FlowStep, Option } from './flow-config';

export interface BusinessData {
  legalName: string;
  bceidBusinessNumber: string;
  legalEntityType: string;
  /** Empty for a business that is not incorporated. */
  incorporationNumber: string;
  licences: { number: string; establishmentName: string; type: string }[];
}

const ACCOUNT_FIELDS: Record<
  string,
  'legalName' | 'bceidBusinessNumber' | 'incorporationNumber' | undefined
> = {
  legalEntityName: 'legalName',
  legalName: 'legalName',
  businessName: 'legalName',
  legalBusinessName: 'legalName',
  bceidBusinessName: 'legalName',
  businessNumber: 'bceidBusinessNumber',
  bceidBusinessNumber: 'bceidBusinessNumber',
  incorporationNumber: 'incorporationNumber',
};
const ENTITY_TYPE_FIELDS = ['entityType', 'businessType', 'legalEntityType'];
const LICENCE_FIELDS = ['licenceNumber', 'licenseNumber'];

/** The spellings that the forms use for each type of legal entity, without spaces and signs. */
const ENTITY_TYPES: Record<string, string[]> = {
  corporation: ['corporation', 'corp', 'incorporated', 'company', 'limitedcompany', 'ltd'],
  'sole-proprietor': ['soleproprietor', 'soleproprietorship', 'soleprop', 'proprietorship'],
  partnership: ['partnership', 'generalpartnership', 'limitedpartnership'],
  society: ['society', 'nonprofitsociety', 'nonprofit'],
  cooperative: ['cooperative', 'coop'],
  'indigenous-nation': ['indigenousnation', 'firstnation', 'indigenousgovernment', 'band'],
};

const normalise = (text: string) => text.toLowerCase().replace(/[^a-z]/g, '');

const entityOption = (type: string, options: Option[] = []): Option | undefined => {
  const accepted = [normalise(type), ...(ENTITY_TYPES[type] ?? [])];
  return type
    ? options.find((o) => [o.value, o.label].some((text) => accepted.includes(normalise(text))))
    : undefined;
};

const lock = (field: FieldConfig, value: string, text: string, hint: string): FieldConfig => ({
  ...field,
  required: false,
  validation: undefined,
  hint,
  locked: { value, text },
});

const pickFrom = (field: FieldConfig, options: Option[], answers: Answers): FieldConfig => {
  const value = String(answers[field.name] ?? '');
  // A licence can leave the account after the user saved a draft. The user must still see the answer.
  const known = value === '' || options.some((o) => o.value === value);
  return {
    ...field,
    type: 'select',
    options: known ? options : [{ value, label: value }, ...options],
  };
};

function withData(field: FieldConfig, business: BusinessData, answers: Answers): FieldConfig {
  const source = ACCOUNT_FIELDS[field.name];
  if (source) {
    const value = business[source];
    if (value) {
      return lock(
        field,
        value,
        value,
        'Auto-filled from your BCeID business account · cannot be changed',
      );
    }
    return source === 'incorporationNumber'
      ? lock(
          field,
          'Not applicable',
          'Not applicable',
          'Your BCeID business account is not an incorporated entity, so it has no incorporation number.',
        )
      : field;
  }
  if (ENTITY_TYPE_FIELDS.includes(field.name)) {
    // With no matching option, the user answers. An open question is better than a wrong locked answer.
    const option = entityOption(business.legalEntityType, field.options);
    return option
      ? lock(
          field,
          option.value,
          option.label,
          'Auto-filled from your BC Registries record · cannot be changed',
        )
      : field;
  }
  if (LICENCE_FIELDS.includes(field.name)) {
    return pickFrom(
      { placeholder: 'Select one of your licences', ...field },
      business.licences.map((l) => ({
        value: l.number,
        label: `${l.number} — ${l.establishmentName} (${l.type})`,
      })),
      answers,
    );
  }
  // Only a list shows existing establishments. A text field is for the name of a new one.
  if (field.name === 'establishmentName' && field.type === 'select') {
    const names = [...new Set(business.licences.map((l) => l.establishmentName))];
    return pickFrom(
      { placeholder: 'Select an establishment', ...field },
      names.map((name) => ({ value: name, label: name })),
      answers,
    );
  }
  return field;
}

export const withBusinessData = (
  steps: FlowStep[],
  business: BusinessData | null,
  answers: Answers,
): FlowStep[] =>
  business
    ? steps.map((step) => ({
        ...step,
        sections: step.sections.map((section) => ({
          ...section,
          fields: section.fields.map((field) => withData(field, business, answers)),
        })),
      }))
    : steps;

/** The other answers that change with this answer: a licence also gives its establishment. */
export function linkedAnswers(
  name: string,
  value: unknown,
  business: BusinessData | null,
): Answers {
  const licence = LICENCE_FIELDS.includes(name)
    ? business?.licences.find((l) => l.number === value)
    : undefined;
  return licence ? { establishmentName: licence.establishmentName } : {};
}
