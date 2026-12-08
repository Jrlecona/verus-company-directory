import { Component, DestroyRef, inject, output, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import {
  AbstractControl,
  FormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
  ValidatorFn,
} from '@angular/forms';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { CompanyApiService } from './company-api.service';
import { CompanyResponse } from './company.models';
import { errorMessages, readProblem } from './problem-details';

const companyName: ValidatorFn = (control: AbstractControl<string>): ValidationErrors | null => {
  const value = control.value.trim();
  return value.length >= 2 && value.length <= 150 ? null : { nameLength: true };
};
const websiteUrl: ValidatorFn = (control: AbstractControl<string>): ValidationErrors | null => {
  const value = control.value.trim();
  try {
    const url = new URL(value);
    const validHost =
      url.hostname.length <= 253 &&
      url.hostname.includes('.') &&
      url.hostname
        .split('.')
        .every((label) => /^[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?$/i.test(label));
    return /^https?:\/\//i.test(value) &&
      !/[\s\\]/.test(value) &&
      ['http:', 'https:'].includes(url.protocol) &&
      validHost &&
      !/^\d+(?:\.\d+){3}$/.test(url.hostname)
      ? null
      : { websiteUrl: true };
  } catch {
    return { websiteUrl: true };
  }
};

@Component({
  selector: 'app-company-form',
  standalone: true,
  imports: [ReactiveFormsModule],
  templateUrl: './company-form.html',
})
export class CompanyForm {
  private readonly api = inject(CompanyApiService);
  private readonly destroyRef = inject(DestroyRef);
  readonly created = output<CompanyResponse>();
  readonly form = inject(FormBuilder).nonNullable.group({
    name: ['', companyName],
    websiteUrl: ['', websiteUrl],
  });
  readonly submitting = signal(false);
  readonly success = signal('');
  readonly errors = signal<readonly string[]>([]);
  readonly fieldErrors = signal<Readonly<Record<string, readonly string[]>>>({});

  constructor() {
    for (const key of ['name', 'websiteUrl'] as const) {
      this.form.controls[key].valueChanges.pipe(takeUntilDestroyed()).subscribe(() => {
        this.success.set('');
        const fields = { ...this.fieldErrors() };
        delete fields[key];
        this.fieldErrors.set(fields);
        this.errors.set(Object.values(fields).flat());
      });
    }
  }

  submit(): void {
    if (this.submitting()) return;
    this.success.set('');
    this.errors.set([]);
    this.fieldErrors.set({});
    for (const control of Object.values(this.form.controls))
      control.updateValueAndValidity({ emitEvent: false });
    this.form.markAllAsTouched();
    if (this.form.invalid) return;
    const value = this.form.getRawValue();
    this.submitting.set(true);
    this.api
      .create({ name: value.name.trim(), websiteUrl: value.websiteUrl.trim() })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (response) => {
          this.submitting.set(false);
          if (response.status !== 201 || !response.body) {
            this.errors.set(['The server returned an unexpected response. Please try again.']);
            return;
          }
          this.form.reset();
          this.success.set(`${response.body.name} was added to the directory.`);
          this.created.emit(response.body);
        },
        error: (error: unknown) => {
          this.submitting.set(false);
          this.errors.set(errorMessages(error));
          if (error instanceof HttpErrorResponse && error.status === 400) {
            const fields = readProblem(error)?.errors ?? {};
            this.fieldErrors.set(fields);
            for (const key of ['name', 'websiteUrl'] as const) {
              if (fields[key]?.length) this.form.controls[key].setErrors({ backend: true });
            }
          }
        },
      });
  }
}
