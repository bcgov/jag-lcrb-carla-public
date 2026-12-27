// A sample form with each field type, for the browser tests. It is only in the component-page build.
import { JsonPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, signal } from '@angular/core';
import type { BusinessData } from '@domain/forms/business-fields';
import type { FlowConfig, FormFile } from '@domain/forms/flow-config';
import { FormEngine } from '@shared/forms/form-engine';
import { Toaster } from '@shared/ui/primitives/sonner';

const CONFIG: FlowConfig = {
  id: 'sample',
  title: 'Sample form',
  subtitle: 'Shows each field type of the form engine',
  fee: '$25.00',
  returnTo: '/',
  steps: [
    {
      id: 'before',
      title: 'Before Starting',
      description: 'Important information about this form',
      sections: [
        {
          title: 'Before you begin',
          info: { title: 'Please read carefully', body: 'This form is a sample.' },
          fields: [
            {
              name: 'terms',
              label: 'I have read and agree to the terms.',
              type: 'checkbox',
              required: true,
              readBefore: {
                title: 'Terms and conditions',
                paragraphs: [
                  { heading: 'Service.', text: 'Serve liquor only at the permitted times.' },
                  { text: 'Keep the permit at the event.' },
                ],
              },
            },
          ],
        },
      ],
    },
    {
      id: 'establishment',
      title: 'Establishment',
      sections: [
        {
          title: 'Licence',
          columns: 2,
          fields: [
            { name: 'legalName', label: 'Legal name', type: 'text', required: true },
            { name: 'licenceNumber', label: 'Licence number', type: 'text', required: true },
          ],
        },
        {
          title: 'Establishment location',
          columns: 2,
          fields: [
            {
              name: 'establishmentName',
              label: 'Establishment name',
              type: 'text',
              required: true,
            },
            {
              name: 'province',
              label: 'Province',
              type: 'select',
              required: true,
              options: [
                { value: 'BC', label: 'British Columbia' },
                { value: 'AB', label: 'Alberta' },
              ],
            },
            {
              name: 'postalCode',
              label: 'Postal code',
              type: 'text',
              required: true,
              placeholder: 'e.g. V8W 9V1',
              validation: { postalCode: true },
            },
            { name: 'guests', label: 'Number of guests', type: 'number', validation: { min: 1 } },
          ],
        },
      ],
    },
    {
      id: 'event',
      title: 'Event',
      sections: [
        {
          title: 'Event details',
          fields: [
            {
              name: 'startDate',
              label: 'Start date',
              type: 'date',
              required: true,
              validation: {
                notPast: true,
                warnIfWithinDays: { days: 30, message: 'A review can take 30 days.' },
              },
            },
            { name: 'opens', label: 'Opening time', type: 'time' },
            {
              name: 'liquor',
              label: 'Types of liquor',
              type: 'checkbox-group',
              required: true,
              options: [
                { value: 'beer', label: 'Beer' },
                { value: 'wine', label: 'Wine' },
              ],
            },
            {
              name: 'security',
              label: 'Will you have security staff?',
              type: 'radio',
              required: true,
              help: 'Security staff check identification and watch the entrances.',
            },
          ],
        },
        {
          title: 'Security',
          visibleWhenEquals: { field: 'security', value: 'yes' },
          fields: [
            {
              name: 'securityPlan',
              label: 'Security plan',
              type: 'textarea',
              required: true,
              hint: 'Describe the number of staff and their tasks.',
            },
          ],
        },
      ],
    },
    {
      id: 'documents',
      title: 'Documents',
      sections: [
        {
          title: 'Required documents',
          fields: [
            {
              name: 'floorPlan',
              label: 'Floor plan',
              type: 'file',
              required: true,
              hint: 'Show the exits and the scale.',
            },
          ],
        },
      ],
    },
    {
      id: 'contact',
      title: 'Contact',
      sections: [
        {
          title: 'Contact information',
          columns: 2,
          fields: [
            { name: 'phone', label: 'Phone number', type: 'tel', required: true },
            { name: 'email', label: 'Email', type: 'email', required: true },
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
  incorporationNumber: 'BC0000001',
  licences: [
    { number: '100001', establishmentName: 'Harbour Street Pub', type: 'Liquor Primary' },
    { number: '100002', establishmentName: 'Harbour Bistro', type: 'Food Primary' },
  ],
};

@Component({
  selector: 'app-root',
  imports: [FormEngine, JsonPipe, Toaster],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <main>
      <form-engine
        [config]="config"
        [business]="business"
        [files]="files()"
        (fileSelected)="upload($event)"
        (fileRemoved)="remove($event)"
        (submitForm)="sent.set($event.answers)"
      />
      @if (sent(); as answers) {
        <pre id="sent">{{ answers | json }}</pre>
      }
    </main>
    <ui-toaster position="top-center" richColors />
  `,
})
export class SampleForm {
  protected readonly config = CONFIG;
  protected readonly business = BUSINESS;
  protected readonly files = signal<Record<string, FormFile[]>>({});
  protected readonly sent = signal<unknown>(null);
  private count = 0;

  /** Shows the states of an upload. No file leaves the browser. */
  protected upload({ field, files }: { field: string; files: File[] }): void {
    const added = files.map(({ name }): FormFile => {
      return { id: String(this.count++), name, status: 'uploading' };
    });
    this.change(field, (list) => [...list, ...added]);
    setTimeout(
      () =>
        this.change(field, (list) =>
          list.map((file) => (added.includes(file) ? { ...file, status: 'ready' } : file)),
        ),
      500,
    );
  }

  protected remove({ field, id }: { field: string; id: string }): void {
    this.change(field, (list) => list.filter((file) => file.id !== id));
  }

  private change(field: string, edit: (list: FormFile[]) => FormFile[]): void {
    this.files.update((all) => ({ ...all, [field]: edit(all[field] ?? []) }));
  }
}
