import { linkedAnswers, withBusinessData, type BusinessData } from './business-fields';
import type { FieldConfig } from './flow-config';

const BUSINESS: BusinessData = {
  legalName: 'Harbour Hospitality Ltd.',
  bceidBusinessNumber: '700000001',
  legalEntityType: 'sole-proprietor',
  incorporationNumber: '',
  licences: [
    { number: '100', establishmentName: 'Harbour Pub', type: 'Liquor Primary' },
    { number: '200', establishmentName: 'Harbour Pub', type: 'Food Primary' },
  ],
};
const resolve = (
  field: Partial<FieldConfig>,
  answers = {},
  business: BusinessData | null = BUSINESS,
) =>
  withBusinessData(
    [
      {
        id: 's',
        title: 'S',
        sections: [
          {
            title: 'S',
            fields: [{ name: 'x', label: 'X', type: 'text', required: true, ...field }],
          },
        ],
      },
    ],
    business,
    answers,
  )[0].sections[0].fields[0];

it('locks the name and the number of the business', () => {
  expect(resolve({ name: 'legalName' }).locked?.value).toBe('Harbour Hospitality Ltd.');
  expect(resolve({ name: 'businessNumber' }).locked?.value).toBe('700000001');
});

it('leaves a field open when the account has no value, so the user is not stuck', () => {
  const field = resolve({ name: 'legalName' }, {}, { ...BUSINESS, legalName: '' });
  expect([field.locked, field.required]).toEqual([undefined, true]);
  expect(resolve({ name: 'legalName' }, {}, null).locked).toBeUndefined();
});

it('says that a business with no incorporation number has none', () => {
  expect(resolve({ name: 'incorporationNumber' }).locked?.text).toBe('Not applicable');
});

it('locks the entity type to the option of the form, or leaves the list open', () => {
  const options = [{ value: 'sole-prop', label: 'Sole Proprietorship' }];
  expect(resolve({ name: 'entityType', type: 'select', options }).locked).toEqual({
    value: 'sole-prop',
    text: 'Sole Proprietorship',
  });
  const other = [{ value: 'society', label: 'Society' }];
  expect(resolve({ name: 'entityType', type: 'select', options: other }).locked).toBeUndefined();
});

it('shows the licences as a list, and keeps an answer that is no longer in the account', () => {
  const values = (answers = {}) =>
    resolve({ name: 'licenceNumber' }, answers).options?.map((o) => o.value);
  expect(values()).toEqual(['100', '200']);
  expect(values({ licenceNumber: '200' })).toEqual(['100', '200']);
  expect(values({ licenceNumber: '900' })).toEqual(['900', '100', '200']);
});

it('shows each establishment one time, and only in a list field', () => {
  const list = resolve({ name: 'establishmentName', type: 'select' });
  expect(list.options).toEqual([{ value: 'Harbour Pub', label: 'Harbour Pub' }]);
  expect(resolve({ name: 'establishmentName' }).type).toBe('text');
});

it('a licence also gives its establishment', () => {
  expect(linkedAnswers('licenceNumber', '200', BUSINESS)).toEqual({
    establishmentName: 'Harbour Pub',
  });
  expect(linkedAnswers('licenceNumber', '900', BUSINESS)).toEqual({});
  expect(linkedAnswers('other', '200', BUSINESS)).toEqual({});
});
