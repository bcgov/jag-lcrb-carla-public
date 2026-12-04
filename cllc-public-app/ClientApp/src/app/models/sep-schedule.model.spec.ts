import { IEventFormValue, SepSchedule } from './sep-schedule.model';

describe('SepSchedule city offset', () => {
  const form: IEventFormValue = {
    id: '1',
    eventDate: new Date(2026, 6, 12),
    eventStartValue: '9:00 PM',
    eventEndValue: '1:00 AM',
    serviceStartValue: '9:30 PM',
    serviceEndValue: '12:30 AM',
    liquorServiceHoursExtensionReason: '',
    disturbancePreventionMeasuresDetails: ''
  };

  it('stores and displays the city wall time independently of the browser offset', () => {
    const schedule = new SepSchedule(form, -7);
    expect(schedule.eventStart.toISOString()).toBe('2026-07-13T04:00:00.000Z');
    expect(schedule.eventEnd.toISOString()).toBe('2026-07-13T08:00:00.000Z');
    expect(schedule.serviceEnd.toISOString()).toBe('2026-07-13T07:30:00.000Z');
    const result = schedule.toEventFormValue(-7);
    expect(result.eventDate.getFullYear()).toBe(2026);
    expect(result.eventDate.getMonth()).toBe(6);
    expect(result.eventDate.getDate()).toBe(12);
    expect(result.eventStartValue).toBe('9:00 PM');
    expect(result.eventEndValue).toBe('1:00 AM');
    expect(result.serviceEndValue).toBe('12:30 AM');
  });

  it('restores the event date for a start after midnight and supports fractional offsets', () => {
    const schedule = new SepSchedule({ ...form, eventStartValue: '12:30 AM' }, 5.5);
    expect(schedule.eventStart.toISOString()).toBe('2026-07-12T19:00:00.000Z');
    const result = schedule.toEventFormValue(5.5);
    expect(result.eventDate.getDate()).toBe(12);
    expect(result.eventStartValue).toBe('12:30 AM');
  });

  it('uses the same fixed offset in winter and summer', () => {
    const winter = new SepSchedule({ ...form, eventDate: new Date(2026, 0, 12) }, -7);
    expect(winter.eventStart.toISOString()).toBe('2026-01-13T04:00:00.000Z');
    expect(winter.toEventFormValue(-7).eventStartValue).toBe('9:00 PM');
  });

  it('uses UTC-7 for missing or invalid offsets', () => {
    const expected = new SepSchedule(form, -7).eventStart.toISOString();
    expect(new SepSchedule(form, null).eventStart.toISOString()).toBe(expected);
    expect(new SepSchedule(form, 15).eventStart.toISOString()).toBe(expected);
    expect(new SepSchedule(form, 1.234).eventStart.toISOString()).toBe(expected);
    expect(new SepSchedule(form, -7).toEventFormValue(null).eventStartValue).toBe('9:00 PM');
  });
});
