export interface CreateCompanyRequest {
  readonly name: string;
  readonly websiteUrl: string;
}

export interface CompanyResponse extends CreateCompanyRequest {
  readonly id: string;
  readonly domain: string;
}

export interface CompanySearchQuery {
  readonly search?: string;
  readonly name?: string;
  readonly domain?: string;
  readonly sortBy?: 'relevance';
}

export interface CompanySearchItemResponse extends CompanyResponse {
  readonly relevanceScore: number;
}

export interface ProblemDetails {
  readonly type: string;
  readonly title: string;
  readonly status: number;
  readonly instance: string;
  readonly detail?: string;
  readonly errors?: Readonly<Record<string, readonly string[]>>;
}
