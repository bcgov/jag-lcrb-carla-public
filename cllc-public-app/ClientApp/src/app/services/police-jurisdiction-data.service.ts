import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { Observable, of } from 'rxjs';
import { catchError } from 'rxjs/operators';
import { DataService } from './data.service';

export interface PoliceJurisdictionOption {
  id: string;
  name: string;
}

export interface LocalGovernmentOption {
  id: string;
  name: string;
  websiteUrl: string | null;
}

export interface PostalCodeJurisdictions {
  policeJurisdictionOptions: PoliceJurisdictionOption[];
  localGovernmentOptions: LocalGovernmentOption[];
}

@Injectable({
  providedIn: 'root'
})
export class PoliceJurisdictionDataService extends DataService {
  apiPath = 'api/policejurisdictions/';

  constructor(private http: HttpClient) {
    super();
  }

  getAutocomplete(search: string): Observable<PoliceJurisdictionOption[]> {
    return this.http
      .get<PoliceJurisdictionOption[]>(this.apiPath + `autocomplete?name=${encodeURIComponent(search)}`, { headers: this.headers })
      .pipe(catchError(this.handleError));
  }

  getByPostalCode(postalCode: string): Observable<PostalCodeJurisdictions> {
    return this.http
      .get<PostalCodeJurisdictions>('api/Jurisdiction/postal-code', {
        headers: this.headers,
        params: { postalCode }
      })
      .pipe(
        catchError((error: HttpErrorResponse) => error.status === 404
          ? of({ policeJurisdictionOptions: [], localGovernmentOptions: [] })
          : this.handleError(error))
      );
  }
}
