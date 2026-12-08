import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { By } from '@angular/platform-browser';
import { App } from './app';
import { CompanyForm } from './companies/company-form';
import { CompanyDirectory } from './companies/company-directory';
import { CompanyApiService } from './companies/company-api.service';
import { CompanySearchItemResponse } from './companies/company.models';

const endpoint = 'http://localhost:5000/api/companies';
const acme: CompanySearchItemResponse = {
  id: '11111111-1111-4111-8111-111111111111',
  name: 'Acme Inc',
  websiteUrl: 'https://acme.com/',
  domain: 'acme.com',
  relevanceScore: 100,
};
const settle = (milliseconds = 5): Promise<void> =>
  new Promise((resolve) => setTimeout(resolve, milliseconds));

describe('Company application acceptance', () => {
  let fixture: ComponentFixture<App>;
  let http: HttpTestingController;
  let element: HTMLElement;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      imports: [App],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    fixture = TestBed.createComponent(App);
    http = TestBed.inject(HttpTestingController);
    element = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    await settle();
  });
  afterEach(() => http.verify({ ignoreCancelled: true }));

  function directoryRequest() {
    return http.expectOne((request) => request.method === 'GET' && request.url === endpoint);
  }
  function emptyDirectory(): void {
    directoryRequest().flush([]);
    fixture.detectChanges();
  }
  function form(): CompanyForm {
    return fixture.debugElement.query(By.directive(CompanyForm)).injector.get(CompanyForm);
  }
  function directory(): CompanyDirectory {
    return fixture.debugElement
      .query(By.directive(CompanyDirectory))
      .injector.get(CompanyDirectory);
  }
  function input(id: string, value: string): void {
    const control = element.querySelector<HTMLInputElement>(`#${id}`)!;
    control.value = value;
    control.dispatchEvent(new Event('input', { bubbles: true }));
    fixture.detectChanges();
  }
  function submit(name = 'Acme Inc', url = 'https://acme.com'): void {
    input('company-name', name);
    input('website-url', url);
    element
      .querySelector('app-company-form form')!
      .dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
    fixture.detectChanges();
  }

  it('announces loading and renders the initial empty state', () => {
    expect(element.querySelector('app-company-directory section')!.getAttribute('aria-busy')).toBe(
      'true',
    );
    expect(element.textContent).toContain('Loading companies');
    emptyDirectory();
    expect(element.textContent).toContain('Your directory starts here');
    expect(element.querySelector('[role="alert"]')).toBeNull();
  });

  it('blocks invalid client values and associates validation with labeled fields', () => {
    emptyDirectory();
    submit(' A ', 'ftp://localhost');
    http.expectNone((request) => request.method === 'POST');
    expect(element.querySelector('#company-name')!.getAttribute('aria-invalid')).toBe('true');
    expect(element.querySelector('#website-url')!.getAttribute('aria-invalid')).toBe('true');
    expect(element.querySelector('#name-errors')!.textContent).toContain('2–150');
    expect(element.querySelector('#url-errors')!.textContent).toContain('HTTP or HTTPS');
    for (const id of ['company-name', 'website-url', 'search', 'name-filter', 'domain-filter'])
      expect(element.querySelector(`label[for="${id}"]`)).not.toBeNull();
  });

  it('trims submission, prevents duplicates, announces 201 and refreshes the directory', async () => {
    emptyDirectory();
    submit(' Acme Inc ', ' https://acme.com ');
    const request = http.expectOne(
      (request) => request.method === 'POST' && request.url === endpoint,
    );
    expect(request.request.body).toEqual({ name: 'Acme Inc', websiteUrl: 'https://acme.com' });
    expect(element.querySelector('fieldset')!.disabled).toBe(true);
    expect(element.textContent).toContain('Submitting your company');
    form().submit();
    http.expectNone((request) => request.method === 'POST');
    request.flush(acme, { status: 201, statusText: 'Created' });
    await settle();
    fixture.detectChanges();
    expect(element.querySelector('.success[role="status"]')!.textContent).toContain(
      'Acme Inc was added',
    );
    directoryRequest().flush([acme]);
    fixture.detectChanges();
    expect(element.querySelector('.company h3')!.textContent).toBe('Acme Inc');
    expect(form().form.getRawValue()).toEqual({ name: '', websiteUrl: '' });
  });

  it('displays exact backend errors inline and in an alert, preserving values for retry', async () => {
    emptyDirectory();
    submit('Acme', 'https://zzzz.com');
    const message = 'Website domain must be relevant to the company name.';
    http
      .expectOne((request) => request.method === 'POST')
      .flush(
        {
          type: 'about:blank',
          title: 'Validation failed.',
          status: 400,
          instance: '/api/companies',
          errors: { websiteUrl: [message], custom: ['Additional backend explanation.'] },
        },
        { status: 400, statusText: 'Bad Request' },
      );
    fixture.detectChanges();
    expect(element.querySelector('[role="alert"]')!.textContent).toContain(message);
    expect(element.querySelector('[role="alert"]')!.textContent).toContain(
      'Additional backend explanation.',
    );
    expect(element.querySelector('#url-errors')!.textContent).toContain(message);
    expect(element.querySelector('#website-url')!.getAttribute('aria-invalid')).toBe('true');
    expect(form().form.getRawValue()).toEqual({ name: 'Acme', websiteUrl: 'https://zzzz.com' });
    input('website-url', 'https://acme.com');
    form().submit();
    http
      .expectOne((request) => request.method === 'POST')
      .flush(acme, { status: 201, statusText: 'Created' });
    await settle();
    directoryRequest().flush([acme]);
    fixture.detectChanges();
    expect(element.querySelector('[role="alert"]')).toBeNull();
  });

  it('shows general 400 details and network failures without losing input', () => {
    emptyDirectory();
    submit();
    http
      .expectOne((request) => request.method === 'POST')
      .flush(
        { title: 'Invalid request', detail: 'Exact general explanation.', status: 400 },
        { status: 400, statusText: 'Bad Request' },
      );
    fixture.detectChanges();
    expect(element.querySelector('[role="alert"]')!.textContent).toContain(
      'Exact general explanation.',
    );
    form().submit();
    http.expectOne((request) => request.method === 'POST').error(new ProgressEvent('error'));
    fixture.detectChanges();
    expect(element.querySelector('[role="alert"]')!.textContent).toContain('Unable to reach');
    expect(form().form.controls.name.value).toBe('Acme Inc');
    expect(form().submitting()).toBe(false);
  });

  it('only treats a 201 response as creation success', () => {
    emptyDirectory();
    submit();
    http.expectOne((request) => request.method === 'POST').flush(acme);
    fixture.detectChanges();
    expect(element.querySelector('[role="alert"]')!.textContent).toContain('unexpected response');
    expect(element.querySelector('.success')).toBeNull();
    http.expectNone((request) => request.method === 'GET');
  });

  it('debounces, encodes and combines filters while preserving server ranking and scores', async () => {
    emptyDirectory();
    input('search', 'ac');
    input('search', ' acme ');
    input('name-filter', ' Labs & Co ');
    input('domain-filter', ' acme.com ');
    http.expectNone((request) => request.method === 'GET');
    await settle(340);
    const request = directoryRequest();
    expect(request.request.params.get('search')).toBe('acme');
    expect(request.request.params.get('name')).toBe('Labs & Co');
    expect(request.request.params.get('domain')).toBe('acme.com');
    expect(request.request.params.get('sortBy')).toBe('relevance');
    expect(request.request.urlWithParams).toContain('Labs%20%26%20Co');
    const second = {
      ...acme,
      id: '22222222-2222-4222-8222-222222222222',
      name: 'Acne',
      relevanceScore: 67.5,
    };
    request.flush([acme, second]);
    fixture.detectChanges();
    expect(Array.from(element.querySelectorAll('.company h3')).map((el) => el.textContent)).toEqual(
      ['Acme Inc', 'Acne'],
    );
    expect(element.querySelectorAll('.score')[1].textContent).toContain('67.5/100');
    input('search', 'acme');
    await settle(340);
    http.expectNone((request) => request.method === 'GET');
  });

  it('cancels an in-flight search immediately when a newer filter arrives', async () => {
    emptyDirectory();
    input('search', 'old');
    await settle(340);
    const old = directoryRequest();
    input('search', 'acme');
    expect(old.cancelled).toBe(true);
    await settle(340);
    directoryRequest().flush([acme]);
    fixture.detectChanges();
    expect(element.querySelector('.company h3')!.textContent).toBe('Acme Inc');
    expect(directory().state().query.search).toBe('acme');
  });

  it('distinguishes no matches, clears filters and omits empty query values', async () => {
    emptyDirectory();
    input('domain-filter', 'missing');
    await settle(340);
    directoryRequest().flush([]);
    fixture.detectChanges();
    expect(element.textContent).toContain('No matching companies');
    element.querySelector<HTMLButtonElement>('app-company-directory button')!.click();
    await settle(340);
    const request = directoryRequest();
    expect(request.request.params.keys()).toEqual(['sortBy']);
    request.flush([]);
    fixture.detectChanges();
    expect(element.textContent).toContain('Your directory starts here');
  });

  it('announces directory errors and retries without breaking future searches', async () => {
    directoryRequest().flush({}, { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();
    expect(element.querySelector('app-company-directory [role="alert"]')).not.toBeNull();
    element.querySelector<HTMLButtonElement>('app-company-directory button')!.click();
    await settle();
    directoryRequest().flush([acme]);
    fixture.detectChanges();
    expect(element.querySelector('app-company-directory [role="alert"]')).toBeNull();
    expect(element.querySelector('.company')).not.toBeNull();
    expect(element.querySelector('.score')).toBeNull();
  });

  it('refreshes the current filters after creation', async () => {
    emptyDirectory();
    input('domain-filter', 'acme.com');
    await settle(340);
    directoryRequest().flush([]);
    submit();
    http
      .expectOne((request) => request.method === 'POST')
      .flush(acme, { status: 201, statusText: 'Created' });
    await settle();
    const refreshed = directoryRequest();
    expect(refreshed.request.params.get('domain')).toBe('acme.com');
    refreshed.flush([acme]);
    fixture.detectChanges();
    expect(element.querySelector('.company')).not.toBeNull();
  });

  it('encodes IDs in typed get-by-ID requests', () => {
    emptyDirectory();
    TestBed.inject(CompanyApiService)
      .getById('id/with space')
      .subscribe((value) => expect(value.id).toBe(acme.id));
    http.expectOne(`${endpoint}/id%2Fwith%20space`).flush(acme);
  });
});
