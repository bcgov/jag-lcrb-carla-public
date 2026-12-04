export class SepCity {
  id: string; // server side primary key
  name: string;
  sepLocationId: string;
  specialEventId: string;
  minorPresent: boolean;
  licencedAreaMaxNumberOfGuests: number;
  maximumNumberOfGuests: number;
  isBothOutdoorIndoor: boolean;
  isIndoors: boolean;
  numberOfMinors: number;
  licencedAreaNumberOfMinors: number;
  setting: number;
  statusCode: number;
  stateCode: number;
  eventName: string;
  isOutdoors: boolean;
  licencedAreaDescription: string;
  timeZoneLabel: string; // Human-readable label, in the format "Timezone Name (ABBR)" eg for Victoria: Pacific Time (PCT)
  timeZoneOffset: number;
}
