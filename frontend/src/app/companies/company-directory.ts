import { Component, inject } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { toSignal } from '@angular/core/rxjs-interop';
import {
  catchError,
  distinctUntilChanged,
  map,
  merge,
  of,
  startWith,
  Subject,
  switchMap,
  timer,
} from 'rxjs';
import { CompanyApiService } from './company-api.service';
import { CompanySearchItemResponse, CompanySearchQuery } from './company.models';
import { errorMessages } from './problem-details';

interface DirectoryState {
  readonly query: CompanySearchQuery;
  readonly loading: boolean;
  readonly companies: readonly CompanySearchItemResponse[];
  readonly errors: readonly string[];
}

const initialDirectoryState: DirectoryState = {
  query: {},
  companies: [],
  loading: true,
  errors: [],
};

@Component({
  selector: 'app-company-directory',
  standalone: true,
  imports: [ReactiveFormsModule, DecimalPipe],
  templateUrl: './company-directory.html',
})
export class CompanyDirectory {
  private readonly api = inject(CompanyApiService);
  private readonly refreshRequests = new Subject<void>();
  readonly filters = inject(FormBuilder).nonNullable.group({ search: '', name: '', domain: '' });
  readonly state = toSignal(
    merge(
      this.filters.valueChanges.pipe(map(() => true)),
      this.refreshRequests.pipe(map(() => false)),
    ).pipe(
      startWith(false),
      map((debounce) => {
        const value = this.filters.getRawValue();
        const query: CompanySearchQuery = {
          search: value.search.trim(),
          name: value.name.trim(),
          domain: value.domain.trim(),
          sortBy: 'relevance',
        };
        return { query, debounce };
      }),
      distinctUntilChanged(
        (a, b) => b.debounce && JSON.stringify(a.query) === JSON.stringify(b.query),
      ),
      // Cancel immediately on a new filter value, including during the debounce period.
      switchMap(({ query, debounce }) =>
        timer(debounce ? 300 : 0).pipe(
          switchMap(() => this.api.query(query)),
          map((companies): DirectoryState => ({ query, companies, loading: false, errors: [] })),
          catchError((error: unknown) =>
            of<DirectoryState>({
              query,
              companies: [],
              loading: false,
              errors: errorMessages(error),
            }),
          ),
          startWith<DirectoryState>({ query, companies: [], loading: true, errors: [] }),
        ),
      ),
    ),
    { initialValue: initialDirectoryState },
  );

  refresh(): void {
    this.refreshRequests.next();
  }
  clearFilters(): void {
    this.filters.reset();
  }
}
