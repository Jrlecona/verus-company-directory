import { Component } from '@angular/core';
import { CompanyForm } from './companies/company-form';
import { CompanyDirectory } from './companies/company-directory';

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [CompanyForm, CompanyDirectory],
  templateUrl: './app.html',
})
export class App {}
