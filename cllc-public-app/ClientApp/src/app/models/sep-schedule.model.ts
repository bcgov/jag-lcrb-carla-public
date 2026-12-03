import { format, subDays } from 'date-fns';

export class SepSchedule {
  id: string; // server side primary key
  specialEventId: string; // server side foreign key
  locationId: string; // server side foreign key
  eventStart: Date;
  eventEnd: Date;
  serviceStart: Date;
  serviceEnd: Date;
  liquorServiceHoursExtensionReason: string;
  disturbancePreventionMeasuresDetails: string;

  constructor(sched: IEventFormValue, timeZoneOffset?: number) {
    if (sched) {
      this.id = sched.id;
      this.eventStart = this.formatDate(sched.eventDate, sched.eventStartValue, timeZoneOffset);
      this.eventEnd = this.formatDate(sched.eventDate, sched.eventEndValue, timeZoneOffset);
      this.serviceStart = this.formatDate(sched.eventDate, sched.serviceStartValue, timeZoneOffset);
      this.serviceEnd = this.formatDate(sched.eventDate, sched.serviceEndValue, timeZoneOffset);
      this.liquorServiceHoursExtensionReason = sched.liquorServiceHoursExtensionReason;
      this.disturbancePreventionMeasuresDetails = sched.disturbancePreventionMeasuresDetails;
    }
  }

  toEventFormValue(timeZoneOffset: number): IEventFormValue {
    const result = { id: this.id } as IEventFormValue;

    if (this.eventStart) {
      const start = this.cityTime(this.eventStart, timeZoneOffset);
      result.eventDate = new Date(start.getUTCFullYear(), start.getUTCMonth(), start.getUTCDate(), 12);
      result.eventStartValue = this.formatTime(start);
      if (this.isNextDay(result.eventStartValue)) {
        result.eventDate = subDays(result.eventDate, 1);
      }
    }
    if (this.eventEnd) {
      result.eventEndValue = this.formatTime(this.cityTime(this.eventEnd, timeZoneOffset));
    }
    if (this.serviceStart) {
      result.serviceStartValue = this.formatTime(this.cityTime(this.serviceStart, timeZoneOffset));
    }
    if (this.serviceEnd) {
      result.serviceEndValue = this.formatTime(this.cityTime(this.serviceEnd, timeZoneOffset));
    }
    result.liquorServiceHoursExtensionReason = this.liquorServiceHoursExtensionReason;
    result.disturbancePreventionMeasuresDetails = this.disturbancePreventionMeasuresDetails;

    return result;
  }

  private offsetMinutes(offset: number): number {
    if (SepSchedule.isValidOffset(offset)) {
      return offset * 60;
    }
    return -7 * 60; // Default to Pacific Time, UTC-7 rather than throwing an error
  }

  static isValidOffset(offset: number): boolean {
    return typeof offset === 'number' && Number.isFinite(offset) &&
      offset >= -14 && offset <= 14 && Number.isInteger(offset * 60);
  }

  private formatDate(eventDate: Date, time: string, offset: number): Date {
    const date = new Date(eventDate);
    const match = /^(\d{1,2}):(\d{2}) (AM|PM)$/.exec(time);
    if (isNaN(date.getTime()) || !match || !TIME_SLOTS.some((slot) => slot.value === time)) {
      throw new Error('The event schedule has an invalid date or time.');
    }
    const hour = Number(match[1]) % 12 + (match[3] === 'PM' ? 12 : 0);
    const utc = Date.UTC(date.getFullYear(), date.getMonth(), date.getDate() + (this.isNextDay(time) ? 1 : 0),
      hour, Number(match[2]) - this.offsetMinutes(offset));
    return new Date(utc);
  }

  private cityTime(date: Date, offset: number): Date {
    return new Date(new Date(date).getTime() + this.offsetMinutes(offset) * 60000);
  }

  private formatTime(date: Date): string {
    const hour = date.getUTCHours();
    return `${hour % 12 || 12}:${String(date.getUTCMinutes()).padStart(2, '0')} ${hour < 12 ? 'AM' : 'PM'}`;
  }

  private isNextDay(time: string): boolean {
    const dayBreakIndex = TIME_SLOTS.indexOf(TIME_SLOTS.find((slot) => slot.dayBreak === true));
    const timeIndex = TIME_SLOTS.indexOf(TIME_SLOTS.find((slot) => slot.value === time));
    return timeIndex >= dayBreakIndex;
  }
}

export const TIME_SLOTS = [
  { value: '8:00 AM', name: '8:00 AM' },
  { value: '8:30 AM', name: '8:30 AM' },
  { value: '9:00 AM', name: '9:00 AM' },
  { value: '9:30 AM', name: '9:30 AM' },
  { value: '10:00 AM', name: '10:00 AM' },
  { value: '10:30 AM', name: '10:30 AM' },
  { value: '11:00 AM', name: '11:00 AM' },
  { value: '11:30 AM', name: '11:30 AM' },
  { value: '12:00 PM', name: '12:00 PM' },
  { value: '12:30 PM', name: '12:30 PM' },
  { value: '1:00 PM', name: '1:00 PM' },
  { value: '1:30 PM', name: '1:30 PM' },
  { value: '2:00 PM', name: '2:00 PM' },
  { value: '2:30 PM', name: '2:30 PM' },
  { value: '3:00 PM', name: '3:00 PM' },
  { value: '3:30 PM', name: '3:30 PM' },
  { value: '4:00 PM', name: '4:00 PM' },
  { value: '4:30 PM', name: '4:30 PM' },
  { value: '5:00 PM', name: '5:00 PM' },
  { value: '5:30 PM', name: '5:30 PM' },
  { value: '6:00 PM', name: '6:00 PM' },
  { value: '6:30 PM', name: '6:30 PM' },
  { value: '7:00 PM', name: '7:00 PM' },
  { value: '7:30 PM', name: '7:30 PM' },
  { value: '8:00 PM', name: '8:00 PM' },
  { value: '8:30 PM', name: '8:30 PM' },
  { value: '9:00 PM', name: '9:00 PM' },
  { value: '9:30 PM', name: '9:30 PM' },
  { value: '10:00 PM', name: '10:00 PM' },
  { value: '10:30 PM', name: '10:30 PM' },
  { value: '11:00 PM', name: '11:00 PM' },
  { value: '11:30 PM', name: '11:30 PM' },
  { value: '12:00 AM', name: '12:00 AM', dayBreak: true },
  { value: '12:30 AM', name: '12:30 AM' },
  { value: '1:00 AM', name: '1:00 AM' },
  { value: '1:30 AM', name: '1:30 AM' },
  { value: '2:00 AM', name: '2:00 AM' },
  { value: '2:30 AM', name: '2:30 AM' },
  { value: '3:00 AM', name: '3:00 AM' },
  { value: '3:30 AM', name: '3:30 AM' },
  { value: '4:00 AM', name: '4:00 AM' },
  { value: '4:30 AM', name: '4:30 AM' },
  { value: '5:00 AM', name: '5:00 AM' },
  { value: '5:30 AM', name: '5:30 AM' },
  { value: '6:00 AM', name: '6:00 AM' },
  { value: '6:30 AM', name: '6:30 AM' },
  { value: '7:00 AM', name: '7:00 AM' },
  { value: '7:30 AM', name: '7:30 AM' }
];

export interface IEventFormValue {
  id: string;
  eventDate: Date;
  eventStartValue: string;
  eventEndValue: string;
  serviceStartValue: string;
  serviceEndValue: string;
  liquorServiceHoursExtensionReason: string;
  disturbancePreventionMeasuresDetails: string;
}
