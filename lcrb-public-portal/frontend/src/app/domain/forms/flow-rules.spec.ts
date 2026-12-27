import type { Answers, FieldConfig, FieldValidation, FlowStep } from './flow-config';
import {
  fieldError,
  fileError,
  fieldWarning,
  stepErrors,
  summaryRows,
  visibleFields,
  withoutHidden,
} from './flow-rules';

const field = (name: string, more: Partial<FieldConfig> = {}): FieldConfig => ({
  name,
  label: name.toUpperCase(),
  type: 'text',
  ...more,
});
const step = (fields: FieldConfig[], section = {}): FlowStep => ({
  id: 's',
  title: 'S',
  sections: [{ title: 'Section', fields, ...section }],
});
const names = (s: FlowStep, answers: Answers) => visibleFields(s, answers).map((f) => f.name);
const errorOf = (value: unknown, validation: FieldValidation, others: Answers = {}) =>
  fieldError(field('a', { validation }), { ...others, a: value });

describe('conditions', () => {
  it('shows a field for one value, for any of some values, or for a function', () => {
    const s = step([
      field('one', { visibleWhenEquals: { field: 'kind', value: 'x' } }),
      field('any', { visibleWhenEquals: { field: 'kind', value: ['x', 'y'] } }),
      field('fn', { visibleWhen: (answers) => answers['kind'] === 'z' }),
    ]);
    expect(names(s, { kind: 'x' })).toEqual(['one', 'any']);
    expect(names(s, { kind: 'y' })).toEqual(['any']);
    expect(names(s, { kind: 'z' })).toEqual(['fn']);
    expect(names(s, {})).toEqual([]);
  });

  it('matches any selected value of a checkbox group', () => {
    const s = step([
      field('spirits', { visibleWhenEquals: { field: 'liquor', value: 'spirits' } }),
    ]);
    expect(names(s, { liquor: ['beer', 'spirits'] })).toEqual(['spirits']);
    expect(names(s, { liquor: ['beer'] })).toEqual([]);
  });

  it('hides all fields of a hidden section, and does not check them', () => {
    const s = step([field('a', { required: true })], {
      visibleWhenEquals: { field: 'kind', value: 'x' },
    });
    expect(stepErrors(s, {})).toEqual([]);
    expect(stepErrors(s, { kind: 'x' })).toHaveLength(1);
  });

  it('drops hidden answers, also behind a hidden field, and keeps the others', () => {
    const steps = [
      step([
        field('kind'),
        field('b', { visibleWhenEquals: { field: 'kind', value: 'x' } }),
        field('c', { visibleWhenEquals: { field: 'b', value: 'yes' } }),
      ]),
    ];
    expect(withoutHidden(steps, { kind: 'y', b: 'yes', c: 'old', other: 1 })).toEqual({
      kind: 'y',
      other: 1,
    });
    expect(withoutHidden(steps, { kind: 'x', b: 'yes', c: 'new' })).toEqual({
      kind: 'x',
      b: 'yes',
      c: 'new',
    });
  });

  it('keeps an answer when one of two fields with the same name shows', () => {
    const steps = [
      step([
        field('d', { visibleWhenEquals: { field: 'kind', value: 'x' } }),
        field('d', { visibleWhenEquals: { field: 'kind', value: 'y' } }),
      ]),
    ];
    expect(withoutHidden(steps, { kind: 'y', d: '1' })).toEqual({ kind: 'y', d: '1' });
  });
});

it('keeps the answer of a field that shows because another field is hidden', () => {
  const steps = [
    step([
      field('kind'),
      field('b', { visibleWhenEquals: { field: 'kind', value: 'x' } }),
      field('c', { visibleWhen: (answers) => answers['b'] !== 'yes' }),
    ]),
  ];
  expect(withoutHidden(steps, { kind: 'y', b: 'yes', c: 'text' })).toEqual({
    kind: 'y',
    c: 'text',
  });
  expect(withoutHidden(steps, { kind: 'x', b: 'yes', c: 'text' })).toEqual({ kind: 'x', b: 'yes' });
});

it('stops for two conditions that contradict each other', () => {
  const steps = [
    step([
      field('a', { visibleWhen: (answers) => !answers['b'] }),
      field('b', { visibleWhen: (answers) => !answers['a'] }),
    ]),
  ];
  expect(() => withoutHidden(steps, { a: '1', b: '1' })).not.toThrow();
});

describe('checks', () => {
  it.each([
    ['text', undefined],
    ['text', '  '],
    ['checkbox-group', []],
    ['radio', null],
  ] as const)('an empty %s answer (%j) fails only when it is required', (type, value) => {
    expect(fieldError(field('a', { type }), { a: value })).toBeUndefined();
    expect(fieldError(field('a', { type, required: true }), { a: value })).toBe(
      'This field is required.',
    );
  });

  it('a required checkbox must be checked', () => {
    const box = field('a', { type: 'checkbox', required: true });
    expect(fieldError(box, { a: false })).toBe('You must check this box to continue.');
    expect(fieldError(box, { a: true })).toBeUndefined();
  });

  it.each(['false', 'true', 1])('a checkbox with the stored value %j is not checked', (value) => {
    const box = field('a', { type: 'checkbox', required: true });
    expect(fieldError(box, { a: value })).toBe('You must check this box to continue.');
    expect(summaryRows([step([box])], { a: value })).toEqual([]);
  });

  it.each([
    ['select', 'old', 'x'],
    ['radio', 'old', 'x'],
    ['checkbox-group', ['x', 'old'], ['x']],
    ['checkbox-group', 'x', ['x']],
  ] as const)('a %s refuses the stored value %j, which is not an option', (type, old, value) => {
    const f = field('a', { type, options: [{ value: 'x', label: 'X' }] });
    expect(fieldError(f, { a: old })).toBe('Select an option from the list.');
    expect(fieldError(f, { a: value })).toBeUndefined();
    expect(fieldError(f, {})).toBeUndefined();
  });

  it('uses the custom message of a required field', () => {
    const f = field('a', { required: true, validation: { required: 'Enter the name.' } });
    expect(fieldError(f, {})).toBe('Enter the name.');
  });

  it('checks the format of email and phone fields with no extra rule', () => {
    expect(fieldError(field('a', { type: 'email' }), { a: 'name@' })).toMatch(/valid email/);
    expect(fieldError(field('a', { type: 'tel' }), { a: '123' })).toMatch(/valid phone/);
  });

  it('runs the own check of a field also for an empty answer', () => {
    const f = field('a', {
      validation: { validate: (v, all) => (all['kind'] === 'x' && !v ? 'Needed' : undefined) },
    });
    expect(fieldError(f, { kind: 'x' })).toBe('Needed');
    expect(fieldError(f, { kind: 'y' })).toBeUndefined();
  });

  it.each(['abc', '1e999', '12a'])('refuses the stored number %s', (value) => {
    expect(fieldError(field('a', { type: 'number' }), { a: value })).toBe('Enter a number.');
    expect(errorOf(value, { min: 1 })).toBe('Enter a number.');
  });

  it.each([
    ['date', 'abc', 'Enter a valid date.'],
    ['date', '2026-13-45', 'Enter a valid date.'],
    ['date', '2027-02-30', 'Enter a valid date.'],
    ['date', '2027-1-5', 'Enter a valid date.'],
    ['date', '12027-01-05', 'Enter a valid date.'],
    ['date', '2028-02-29', undefined],
    ['time', 'abc', 'Enter a valid time.'],
    ['time', '25:00', 'Enter a valid time.'],
    ['time', '18:60', 'Enter a valid time.'],
    ['time', '18:00', undefined],
    ['time', '18:00:30', undefined],
  ] as const)('a %s field with the stored value %s gives %s', (type, value, error) => {
    expect(fieldError(field('a', { type }), { a: value })).toBe(error);
  });

  it('gives the same result each time for a pattern with the g or y option', () => {
    for (const re of [/^\d{3}$/g, /\d{3}/y]) {
      const rules = { pattern: { re, message: 'No' } };
      expect([1, 2, 3].map(() => errorOf('123', rules))).toEqual([undefined, undefined, undefined]);
      expect(errorOf('12', rules)).toBe('No');
    }
  });

  it.each(['----------', '(250) 555-12', '250 555 010'])('refuses the phone number %s', (phone) => {
    expect(errorOf(phone, { phone: true })).toMatch(/at least 10 digits/);
  });

  it.each<[string, FieldValidation, unknown, unknown]>([
    ['minLength', { minLength: 3 }, 'ab', 'abc'],
    ['maxLength', { maxLength: 3 }, 'abcd', 'abc'],
    ['email', { email: true }, 'a@b', 'a@b.ca'],
    ['postalCode', { postalCode: true }, '90210', 'V8W 9V1'],
    ['phone', { phone: true }, '555-1234', '(250) 555-1234'],
    ['min', { min: 1 }, '0', '1'],
    ['max', { max: 10 }, '11', '10'],
    ['pattern', { pattern: { re: /^\d{3}$/, message: 'No' } }, '12', '123'],
    ['validate', { validate: (v) => (v === 'ok' ? undefined : 'No') }, 'x', 'ok'],
  ])('%s refuses a wrong value and accepts a correct one', (_, rules, wrong, correct) => {
    expect(errorOf(wrong, rules)).toBeTruthy();
    expect(errorOf(correct, rules)).toBeUndefined();
  });

  it('an end date can be the start date or later', () => {
    const rules = { afterField: { field: 'start' } };
    expect(errorOf('2026-05-01', rules, { start: '2026-05-02' })).toMatch(/on or after/);
    expect(errorOf('2026-05-02', rules, { start: '2026-05-02' })).toBeUndefined();
    expect(errorOf('2026-05-01', rules)).toBeUndefined();
  });
});

describe('files', () => {
  const plan = (status: string) => ({ id: status, name: 'plan.pdf', status });

  it.each([
    [[], 'This field is required.'],
    [[plan('ready'), plan('uploading')], 'Wait until the upload is complete.'],
    [[plan('ready'), plan('failed')], 'Remove the file that failed, then select it again.'],
    [[plan('ready')], undefined],
  ])('%j gives %s', (files, error) => {
    expect(fieldError(field('a', { type: 'file', required: true }), { a: files })).toBe(error);
  });

  it('runs the own check of a file field when all files are ready', () => {
    const one = field('a', {
      type: 'file',
      validation: { validate: (v) => ((v as unknown[]).length > 1 ? 'One file' : undefined) },
    });
    expect(fieldError(one, { a: [plan('ready'), plan('ready')] })).toBe('One file');
    expect(fieldError(one, { a: [plan('ready')] })).toBeUndefined();
  });

  it('accepts a file by its extension', () => {
    const limits = { accept: '.pdf,.PNG', types: 'PDF or PNG', maxMb: 1 };
    const error = (name: string) => fileError(new File(['x'], name, { type: '' }), limits);
    expect(error('Plan.PDF')).toBeUndefined();
    expect(error('plan.png')).toBeUndefined();
    expect(error('plan.pdf.exe')).toMatch(/not accepted/);
  });

  it('refuses a wrong type and a large file', () => {
    const limits = { accept: 'application/pdf, image/*', types: 'PDF or image', maxMb: 1 };
    const file = (type: string, size = 1) => new File(['x'.repeat(size)], 'f', { type });
    expect(fileError(file('application/pdf'), limits)).toBeUndefined();
    expect(fileError(file('image/png', 1024 * 1024), limits)).toBeUndefined();
    expect(fileError(file('application/zip'), limits)).toMatch(/not accepted. Use PDF or image/);
    expect(fileError(file(''), limits)).toMatch(/not accepted/);
    expect(fileError(file('image/png', 1024 * 1024 + 1), limits)).toMatch(/larger than 1 MB/);
  });
});

describe('dates use the local date of the user', () => {
  beforeEach(() => {
    vi.stubEnv('TZ', 'America/Vancouver');
    vi.useFakeTimers();
  });
  afterEach(() => {
    vi.useRealTimers();
    vi.unstubAllEnvs();
  });

  // The two times are the same BC day, before and after midnight UTC.
  it.each(['2026-06-10T16:00:00Z', '2026-06-11T05:00:00Z'])('at %s', (now) => {
    vi.setSystemTime(new Date(now));
    expect(new Date().getDate()).toBe(10);
    expect(errorOf('2026-06-09', { notPast: true })).toBe('Date cannot be in the past.');
    expect(errorOf('2026-06-10', { notPast: true })).toBeUndefined();
    expect(errorOf('2026-06-16', { minDaysFromNow: 7 })).toMatch(/at least 7 days/);
    expect(errorOf('2026-06-17', { minDaysFromNow: 7 })).toBeUndefined();
  });

  it('a short notice gives a warning, not an error', () => {
    vi.setSystemTime(new Date('2026-06-10T16:00:00Z'));
    const f = field('a', { validation: { warnIfWithinDays: { days: 30, message: 'Short' } } });
    expect(fieldWarning(f, { a: '2026-07-09' })).toBe('Short');
    expect(fieldError(f, { a: '2026-07-09' })).toBeUndefined();
    expect(fieldWarning(f, { a: '2026-07-10' })).toBeUndefined();
    expect(fieldWarning(f, {})).toBeUndefined();
  });
});

it('the summary has the visible answers, with the text of the options', () => {
  const s = step([
    field('a'),
    field('empty'),
    field('kind', { type: 'select', options: [{ value: 'x', label: 'Choice X' }] }),
    field('many', {
      type: 'checkbox-group',
      options: [
        { value: 'b', label: 'Beer' },
        { value: 'w', label: 'Wine' },
      ],
    }),
    field('yn', { type: 'radio' }),
    field('box', { type: 'checkbox' }),
    field('zero', { type: 'number' }),
    field('plan', { type: 'file' }),
    field('gone', { visibleWhenEquals: { field: 'kind', value: 'y' } }),
  ]);
  const answers = {
    a: 'A',
    kind: 'x',
    many: ['b', 'w'],
    yn: 'no',
    box: true,
    zero: '0',
    plan: [{ id: '1', name: 'plan.pdf', status: 'ready' }],
    gone: 'z',
  };
  expect(summaryRows([s], answers).map((r) => r.value)).toEqual([
    'A',
    'Choice X',
    'Beer, Wine',
    'No',
    'Yes',
    '0',
    'plan.pdf',
  ]);
});
