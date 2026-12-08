import { inject, Injectable } from '@angular/core';
import { HttpClient, HttpParams, HttpResponse } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../environments/environment';
import {
  CompanyResponse,
  CompanySearchItemResponse,
  CompanySearchQuery,
  CreateCompanyRequest,
} from './company.models';

@Injectable({ providedIn: 'root' })
export class CompanyApiService {
  private readonly http = inject(HttpClient);
  private readonly url = `${environment.apiBaseUrl}/companies`;

  create(request: CreateCompanyRequest): Observable<HttpResponse<CompanyResponse>> {
    return this.http.post<CompanyResponse>(this.url, request, { observe: 'response' });
  }

  getById(id: string): Observable<CompanyResponse> {
    return this.http.get<CompanyResponse>(`${this.url}/${encodeURIComponent(id)}`);
  }

  query(query: CompanySearchQuery = {}): Observable<readonly CompanySearchItemResponse[]> {
    let params = new HttpParams().set('sortBy', query.sortBy ?? 'relevance');
    for (const key of ['search', 'name', 'domain'] as const) {
      const value = query[key]?.trim();
      if (value) params = params.set(key, value);
    }
    return this.http.get<readonly CompanySearchItemResponse[]>(this.url, { params });
  }
}
