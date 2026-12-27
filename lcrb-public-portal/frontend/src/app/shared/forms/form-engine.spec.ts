import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import type { BusinessData } from '@domain/forms/business-fields';
import type { Answers, FlowConfig, FormFile } from '@domain/forms/flow-config';
import type { FormDraft, FormSubmission } from './flow-state';
import { FormEngine } from './form-engine';

const LICENCE: FlowConfig = {
  id: 'licence',
  title: 'Licence change',
  subtitle: 'Change a licence',
  fee: '$25.00',
  returnTo: '/applications',
  steps: [
    {
      id: 'change',
      title: 'Change',
      sections: [
        {
          title: 'What changed',
          info: { variant: 'warning', title: 'Read this', body: 'Details' },
          fields: [
            { name: 'kind', label: 'Kind', type: 'radio', required: true, help: 'About the kind' },
            {
              name: 'reason',
              label: 'Reason',
              type: 'textarea',
              required: true,
              hint: 'Be short',
              visibleWhenEquals: { field: 'kind', value: 'yes' },
            },
          ],
        },
        {
          title: 'Only for yes',
          visibleWhenEquals: { field: 'kind', value: 'yes' },
          fields: [{ name: 'extra', label: 'Extra', type: 'text' }],
        },
      ],
    },
    {
      id: 'contact',
      title: 'Contact',
      sections: [
        {
          title: 'Contact details',
          fields: [{ name: 'email', label: 'Email', type: 'email', required: true }],
        },
      ],
    },
  ],
};
const EVENT: FlowConfig = {
  id: 'event',
  title: 'Special event',
  returnTo: '/special-events',
  steps: [
    {
      id: 'event',
      title: 'Event',
      sections: [{ title: 'Event', fields: [{ name: 'eventName', label: 'Name', type: 'text' }] }],
    },
  ],
};

@Component({
  imports: [FormEngine],
  template: `<form-engine
    [config]="config()"
    [prefill]="prefill()"
    [draft]="draft()"
    [business]="business()"
    [files]="files()"
    (fileSelected)="selected.push($event.files.map(nameOf))"
    (fileRemoved)="removed.push($event)"
    [showSave]="showSave()"
    [submitting]="submitting()"
    (answersChange)="changes.push($event)"
    (stepChange)="steps.push($event)"
    (save)="saves.push($event)"
    (discardDraft)="discarded = true"
    (submitForm)="submissions.push($event)"
    (askAssistant)="questions.push($event)"
  />`,
})
class Host {
  config = signal(LICENCE);
  prefill = signal<Answers>({});
  draft = signal<FormDraft | null>(null);
  business = signal<BusinessData | null>(null);
  files = signal<Record<string, FormFile[]>>({});
  selected: string[][] = [];
  removed: unknown[] = [];
  nameOf = (file: File) => file.name;
  showSave = signal(true);
  submitting = signal(false);
  changes: FormDraft[] = [];
  steps: FormDraft[] = [];
  saves: FormDraft[] = [];
  discarded = false;
  submissions: FormSubmission[] = [];
  questions: string[] = [];
}

async function open(setUp: (host: Host) => void = () => undefined) {
  const fixture = TestBed.createComponent(Host);
  const host = fixture.componentInstance;
  setUp(host);
  document.body.appendChild(fixture.nativeElement);
  const settle = async () => {
    fixture.detectChanges();
    await fixture.whenStable();
    await new Promise((resolve) => setTimeout(resolve, 0));
    fixture.detectChanges();
  };
  await settle();
  const get = (selector: string) => document.querySelector(selector) as HTMLElement;
  const button = (text: string) =>
    [...document.querySelectorAll('button')].find((b) => b.textContent?.trim().endsWith(text));
  const click = async (target: string | undefined, selector?: string) => {
    (selector ? get(selector) : button(target!))!.click();
    await settle();
  };
  const type = async (name: string, value: string) => {
    const el = get(`#field-${name}`) as HTMLInputElement;
    el.value = value;
    el.dispatchEvent(new Event('input'));
    el.dispatchEvent(new Event('blur'));
    await settle();
  };
  const stepTitle = () => get('[role=group][tabindex="-1"]').getAttribute('aria-label');
  return { host, get, button, click, type, settle, stepTitle };
}

beforeEach(() => {
  window.scrollTo = vi.fn();
  Element.prototype.scrollIntoView = vi.fn();
});
afterEach(() => {
  TestBed.resetTestingModule();
  document.body.innerHTML = '';
});

describe('form engine', () => {
  it('shows the steps, the progress and the sections of the configuration', async () => {
    const { get, host, settle, stepTitle } = await open();
    expect(get('h1').textContent).toContain('Licence change');
    expect(document.querySelectorAll('step-indicator li')).toHaveLength(3);
    expect(Number(get('[role=progressbar]').getAttribute('aria-valuenow'))).toBeCloseTo(100 / 3);
    expect(get('form-section [data-slot=alert]').textContent).toContain('Read this');

    host.config.set(EVENT);
    await settle();
    expect(get('h1').textContent).toContain('Special event');
    expect(stepTitle()).toBe('Step 1 of 2: Event');
    expect(get('#field-eventName')).toBeTruthy();
    expect(get('#field-kind')).toBeNull();
  });

  it('starts again when the page shows a different form', async () => {
    const { host, click, type, settle, stepTitle } = await open();
    await click(undefined, '#field-kind-no');
    await click('Next');
    await type('email', 'a@b.ca');
    host.config.set({ ...EVENT, steps: [...LICENCE.steps, ...EVENT.steps] });
    await settle();
    expect(stepTitle()).toBe('Step 1 of 4: Change');
    expect(document.querySelector('#field-kind-no')!.getAttribute('aria-checked')).toBe('false');
  });

  it('keeps the step and the answers when the page gives the same form as a new object', async () => {
    const { get, host, click, type, settle, stepTitle } = await open();
    await click(undefined, '#field-kind-no');
    await click('Next');
    await type('email', 'a@b.ca');
    host.config.set(structuredClone(LICENCE));
    host.prefill.set({ email: 'late@b.ca' });
    await settle();
    expect(stepTitle()).toBe('Step 2 of 3: Contact');
    expect((get('#field-email') as HTMLInputElement).value).toBe('a@b.ca');
  });

  it('shows and hides a field and a section when an answer changes', async () => {
    const { get, click } = await open();
    expect(document.querySelectorAll('form-section')).toHaveLength(1);
    await click(undefined, '#field-kind-yes');
    expect(get('#field-reason')).toBeTruthy();
    expect(document.querySelectorAll('form-section')).toHaveLength(2);
    await click(undefined, '#field-kind-no');
    expect(get('#field-reason')).toBeNull();
    expect(document.querySelectorAll('form-section')).toHaveLength(1);
  });

  it('shows an error only after the user leaves the field, and connects it', async () => {
    const { get, click, type } = await open();
    await click(undefined, '#field-kind-yes');
    const reason = get('#field-reason');
    expect(reason.getAttribute('aria-describedby')).toBe('field-reason-hint');
    expect(reason.getAttribute('aria-invalid')).toBeNull();
    await type('reason', '');
    expect(reason.getAttribute('aria-invalid')).toBe('true');
    expect(get('#' + reason.getAttribute('aria-describedby')).textContent).toContain('required');
    await type('reason', 'New owner');
    expect(get('#field-reason-error')).toBeNull();
  });

  it('Next stops at an error, and the list moves the focus to the field', async () => {
    const { get, click, stepTitle } = await open();
    await click('Next');
    expect(stepTitle()).toBe('Step 1 of 3: Change');
    expect(get('validation-summary [role=alert]').textContent).toContain('1 field needs');
    await click(undefined, 'validation-summary button');
    expect(document.activeElement?.id).toBe('field-kind-yes');
  });

  it('a jump checks all steps before the target, and stops at the first error', async () => {
    const { get, click, type, host, stepTitle } = await open();
    await click(undefined, '#field-kind-no');
    await click(undefined, 'step-indicator li:nth-child(3) button');
    expect(stepTitle()).toBe('Step 2 of 3: Contact');
    expect(get('validation-summary').textContent).toContain('Email');
    expect(host.steps.map((s) => s.step)).toEqual([1]);
    await type('email', 'a@b.ca');
    await click(undefined, 'step-indicator li:nth-child(3) button');
    expect(stepTitle()).toBe('Step 3 of 3: Review & Submit');
  });

  it('a completed step loses its check when its answer is no longer valid', async () => {
    const { get, click } = await open();
    const first = () => get('step-indicator li:first-child button').textContent;
    await click(undefined, '#field-kind-no');
    await click('Next');
    expect(first()).toContain('Complete');
    await click('Back');
    await click(undefined, '#field-kind-yes');
    await click(undefined, 'step-indicator li:nth-child(2) button');
    expect(first()).not.toContain('Complete');
    expect(get('validation-summary').textContent).toContain('Reason');
  });

  it('moves the focus to the new step', async () => {
    const { get, click } = await open();
    await click(undefined, '#field-kind-no');
    await click('Next');
    expect(document.activeElement).toBe(get('[role=group][tabindex="-1"]'));
  });

  it('sends only the visible answers, and keeps the hidden ones in the draft', async () => {
    const { get, click, type, host } = await open((h) => h.prefill.set({ email: 'a@b.ca' }));
    await click(undefined, '#field-kind-yes');
    await type('reason', 'Old reason');
    await click(undefined, '#field-kind-no');
    await click('Next');
    await click('Next');
    expect(get('dl').textContent).not.toContain('Old reason');
    expect(get('form-engine').textContent).toContain('$25.00');

    await click('Submit Application');
    expect(host.submissions).toEqual([]);
    await click(undefined, '#field-__confirmAccuracy');
    await click(undefined, '#field-__acknowledgeFalseInfo');
    await click('Submit Application');
    expect(host.submissions).toEqual([
      {
        answers: {
          kind: 'no',
          email: 'a@b.ca',
          __confirmAccuracy: true,
          __acknowledgeFalseInfo: true,
        },
        summary: [
          { label: 'Kind', value: 'No' },
          { label: 'Email', value: 'a@b.ca' },
        ],
      },
    ]);
    expect(host.changes.at(-1)!.answers).toMatchObject({ kind: 'no', reason: 'Old reason' });
  });

  it('gives the page the draft on Save, and hides Save when the page has no drafts', async () => {
    const { button, click, host, settle } = await open();
    await click(undefined, '#field-kind-no');
    await click('Save & Continue Later');
    expect(host.saves).toEqual([{ answers: { kind: 'no' }, step: 0 }]);
    host.showSave.set(false);
    await settle();
    expect(button('Save & Continue Later')).toBeUndefined();
  });

  it('disables the buttons while the page sends the form', async () => {
    const { button, host, settle } = await open((h) =>
      h.draft.set({ answers: { kind: 'no', email: 'a@b.ca' }, step: 2 }),
    );
    button('Resume draft')!.click();
    host.submitting.set(true);
    await settle();
    for (const name of ['Submitting…', 'Back', 'Save & Continue Later']) {
      expect(button(name)!.disabled, name).toBe(true);
    }
    const blocked = (selector: string) => !!document.querySelector(selector)!.closest('[inert]');
    expect(blocked('step-indicator button')).toBe(true);
    expect(blocked('#field-__confirmAccuracy')).toBe(true);
    host.submitting.set(false);
    await settle();
    expect(blocked('step-indicator button')).toBe(false);
  });

  it('gives the page the question for the assistant', async () => {
    const { click, host } = await open();
    await click(undefined, 'button[aria-label^="What does"]');
    await click('Ask the assistant about this');
    expect(host.questions).toEqual([expect.stringContaining('Can you explain "Kind"')]);
  });
});

describe('draft', () => {
  const DRAFT: FormDraft = { answers: { kind: 'no', email: 'x@y.ca' }, step: 1 };
  const dialog = () => document.querySelector('[role=alertdialog]');

  it('Resume opens the saved step, and the draft wins over the known answers', async () => {
    const { get, click, stepTitle } = await open((h) => {
      h.prefill.set({ email: 'a@b.ca' });
      h.draft.set(DRAFT);
    });
    expect(dialog()!.textContent).toContain('paused at step 2 of 3');
    await click('Resume draft');
    expect(stepTitle()).toBe('Step 2 of 3: Contact');
    expect((get('#field-email') as HTMLInputElement).value).toBe('x@y.ca');
  });

  it('Start fresh tells the page, and keeps the first step', async () => {
    const { click, host, stepTitle } = await open((h) => h.draft.set(DRAFT));
    await click('Start fresh');
    expect(host.discarded).toBe(true);
    expect(stepTitle()).toBe('Step 1 of 3: Change');
  });

  it('Escape does not close the question', async () => {
    const { settle } = await open((h) => h.draft.set(DRAFT));
    document.body.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    await settle();
    expect(dialog()).toBeTruthy();
  });

  it('does not ask for an empty draft, and accepts a step that no longer exists', async () => {
    const { click, host, settle, stepTitle } = await open((h) =>
      h.draft.set({ answers: {}, step: 0 }),
    );
    expect(dialog()).toBeNull();
    host.draft.set({ ...DRAFT, step: 9 });
    await settle();
    await click('Resume draft');
    expect(stepTitle()).toBe('Step 3 of 3: Review & Submit');
  });
});

describe('field types', () => {
  const OPTIONS = [
    { value: 'a', label: 'Option A' },
    { value: 'b', label: 'Option B' },
  ];
  const formOf = (type: 'select' | 'radio' | 'checkbox' | 'checkbox-group' | 'text' | 'textarea') =>
    ({
      ...EVENT,
      steps: [
        {
          id: 'x',
          title: 'X',
          sections: [
            {
              title: 'X',
              fields: [{ name: 'x', label: 'Label X', type, required: true, options: OPTIONS }],
            },
          ],
        },
      ],
    }) as FlowConfig;

  it.each(['select', 'radio', 'checkbox', 'checkbox-group', 'text', 'textarea'] as const)(
    '%s has its label and its error',
    async (type) => {
      const { get, click } = await open((h) => h.config.set(formOf(type)));
      const control = get('#field-x');
      const label = control.getAttribute('aria-labelledby');
      const text = label ? get('#' + label).textContent : get('label[for=field-x]').textContent;
      expect(text).toContain('Label X');
      await click('Next');
      expect(get('#' + control.getAttribute('aria-describedby')).textContent?.trim()).toBeTruthy();
      const invalid = type === 'checkbox-group' ? get('#field-x-a') : control;
      expect(invalid.getAttribute('aria-invalid')).toBe('true');
    },
  );

  it.each([{ x: ['old', 'a'] }, { x: 'a' }])(
    'a checkbox group drops the old value of the draft %j',
    async ({ x }) => {
      const { get, click, host } = await open((h) => {
        h.config.set(formOf('checkbox-group'));
        h.draft.set({ answers: { x }, step: 0 });
      });
      await click('Resume draft');
      await click('Next');
      expect(get('#field-x-error').textContent).toContain('Select an option from the list');
      await click(undefined, '#field-x-b');
      expect(host.changes.at(-1)!.answers['x']).toEqual(Array.isArray(x) ? ['a', 'b'] : ['b']);
      expect(get('#field-x-error')).toBeNull();
    },
  );

  it('a checkbox group keeps all selected values', async () => {
    const { click, host } = await open((h) => h.config.set(formOf('checkbox-group')));
    await click(undefined, '#field-x-a');
    await click(undefined, '#field-x-b');
    await click(undefined, '#field-x-a');
    expect(host.changes.map((c) => c.answers['x'])).toEqual([['a'], ['a', 'b'], ['b']]);
  });
});

describe('business and file fields', () => {
  const FORM: FlowConfig = {
    ...EVENT,
    steps: [
      {
        id: 'x',
        title: 'X',
        sections: [
          {
            title: 'X',
            fields: [
              { name: 'legalName', label: 'Legal name', type: 'text', required: true },
              { name: 'licenceNumber', label: 'Licence', type: 'text', required: true },
              { name: 'establishmentName', label: 'Establishment', type: 'text', required: true },
              { name: 'plan', label: 'Floor plan', type: 'file', required: true },
            ],
          },
        ],
      },
    ],
  };
  const BUSINESS: BusinessData = {
    legalName: 'Harbour Hospitality Ltd.',
    bceidBusinessNumber: '700000001',
    legalEntityType: 'corporation',
    incorporationNumber: 'BC1',
    licences: [{ number: '100', establishmentName: 'Harbour Pub', type: 'Liquor Primary' }],
  };
  const READY: FormFile = { id: '1', name: 'plan.pdf', status: 'ready' };
  const openForm = (more: (host: Host) => void = () => undefined) =>
    open((h) => {
      h.config.set(FORM);
      h.business.set(BUSINESS);
      more(h);
    });

  it('sends the locked value of the account, also when a draft has a different one', async () => {
    const { get, click, host } = await openForm((h) => {
      h.files.set({ plan: [READY] });
      h.draft.set({ answers: { legalName: 'Old name' }, step: 0 });
    });
    await click('Resume draft');
    const name = get('#field-legalName') as HTMLInputElement;
    expect([name.value, name.readOnly]).toEqual(['Harbour Hospitality Ltd.', true]);

    await click(undefined, '#field-licenceNumber');
    await click(undefined, 'ui-select-item, [role=option]');
    expect((get('#field-establishmentName') as HTMLInputElement).value).toBe('Harbour Pub');
    await click('Next');
    await click(undefined, '#field-__confirmAccuracy');
    await click(undefined, '#field-__acknowledgeFalseInfo');
    await click('Submit Application');
    expect(host.submissions[0].answers).toMatchObject({
      legalName: 'Harbour Hospitality Ltd.',
      licenceNumber: '100',
      establishmentName: 'Harbour Pub',
      plan: [READY],
    });
  });

  it('a known licence also gives its establishment, and a name of the user stays', async () => {
    const name = () =>
      (document.querySelector('#field-establishmentName') as HTMLInputElement).value;
    const { type, click, host } = await openForm((h) => h.prefill.set({ licenceNumber: '100' }));
    expect(name()).toBe('Harbour Pub');
    await type('establishmentName', '');
    expect(name()).toBe('');
    await type('establishmentName', 'New name');
    await click('Save & Continue Later');
    expect(host.saves[0].answers).toEqual({ licenceNumber: '100', establishmentName: 'New name' });
  });

  describe('with a known licence and establishment', () => {
    const two: BusinessData = {
      ...BUSINESS,
      licences: [
        ...BUSINESS.licences,
        { number: '200', establishmentName: 'Harbour Bistro', type: 'Food Primary' },
      ],
    };
    const known = (h: Host) => {
      h.business.set(two);
      h.prefill.set({ licenceNumber: '100', establishmentName: 'Harbour Pub' });
    };
    const name = () =>
      (document.querySelector('#field-establishmentName') as HTMLInputElement).value;

    it.each([
      [{ licenceNumber: '200' }, 'Harbour Bistro'],
      [{ licenceNumber: '200', establishmentName: 'Own name' }, 'Own name'],
      [{ legalName: 'Other' }, 'Harbour Pub'],
    ])('the draft %j gives the establishment %s', async (answers, expected) => {
      const { click } = await openForm((h) => {
        known(h);
        h.draft.set({ answers, step: 0 });
      });
      await click('Resume draft');
      expect(name()).toBe(expected);
    });

    it('a different licence changes the establishment, and the draft gets both', async () => {
      const { click, host } = await openForm(known);
      await click(undefined, '#field-licenceNumber');
      await click(undefined, '[role=option]:nth-of-type(2), ui-select-item:nth-of-type(2)');
      expect(name()).toBe('Harbour Bistro');
      await click('Save & Continue Later');
      expect(host.saves[0].answers).toEqual({
        licenceNumber: '200',
        establishmentName: 'Harbour Bistro',
      });
    });
  });

  it('a draft with only a licence also gets the establishment', async () => {
    const { get, click } = await openForm((h) =>
      h.draft.set({ answers: { licenceNumber: '100' }, step: 0 }),
    );
    await click('Resume draft');
    expect((get('#field-establishmentName') as HTMLInputElement).value).toBe('Harbour Pub');
  });

  it('a locked entity type has its label, also for radio buttons', async () => {
    const { get } = await openForm((h) =>
      h.config.set({
        ...EVENT,
        steps: [
          {
            id: 'x',
            title: 'X',
            sections: [
              {
                title: 'X',
                fields: [
                  {
                    name: 'entityType',
                    label: 'Entity type',
                    type: 'radio',
                    options: [{ value: 'corp', label: 'Corporation' }],
                  },
                ],
              },
            ],
          },
        ],
      }),
    );
    const input = get('#field-entityType') as HTMLInputElement;
    expect(input.value).toBe('Corporation');
    expect(get('#' + input.getAttribute('aria-labelledby')).textContent).toBe('Entity type');
  });

  const choose = (input: HTMLElement, files: File[]) => {
    Object.defineProperty(input, 'files', { value: files, configurable: true });
    input.dispatchEvent(new Event('change'));
  };

  it('gives the page only the accepted files, and shows why a file is refused', async () => {
    const { get, host, settle } = await openForm();
    choose(get('#field-plan'), [
      new File(['x'], 'plan.pdf', { type: 'application/pdf' }),
      new File(['x'], 'virus.exe', { type: 'application/x-msdownload' }),
    ]);
    await settle();
    expect(host.selected).toEqual([['plan.pdf']]);
    expect(get('file-field [role=alert]').textContent).toContain('virus.exe');
  });

  it('accepts dropped files', async () => {
    const { get, host, settle } = await openForm();
    const drop = new Event('drop', { bubbles: true, cancelable: true });
    const file = new File(['x'], 'plan.png', { type: 'image/png' });
    Object.defineProperty(drop, 'dataTransfer', { value: { files: [file] } });
    get('file-field label').dispatchEvent(drop);
    await settle();
    expect(drop.defaultPrevented).toBe(true);
    expect(host.selected).toEqual([['plan.png']]);
  });

  it('shows the state of each upload, and removes a file', async () => {
    const { get, click, host, settle } = await openForm((h) =>
      h.files.set({ plan: [{ ...READY, status: 'uploading' }] }),
    );
    expect(get('file-field').textContent).toContain('Uploading');
    await click('Next');
    expect(get('validation-summary').textContent).toContain('Wait until the upload is complete');
    host.files.set({ plan: [{ ...READY, status: 'failed', error: 'The scan failed.' }] });
    await settle();
    expect(get('file-field').textContent).toContain('The scan failed.');
    await click(undefined, 'button[aria-label="Remove plan.pdf"]');
    expect(host.removed).toEqual([{ field: 'plan', id: '1' }]);
    expect(document.activeElement).toBe(get('#field-plan'));
  });
});
