using Microsoft.AspNetCore.Mvc;
using Verus.Companies.Application;

namespace Verus.Companies.Api.Controllers;

[ApiController]
[Route("api/companies")]
public sealed class CompaniesController(ICompanyService service) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<CompanyResponse>> Create(CreateCompanyRequest request,
        CancellationToken cancellationToken)
    {
        var company = await service.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = company.Id }, company);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<CompanyResponse>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var company = await service.GetByIdAsync(id, cancellationToken);
        return company is null ? NotFound() : Ok(company);
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CompanySearchItemResponse>>> Search(
        [FromQuery] CompanySearchQuery query, CancellationToken cancellationToken) =>
        Ok(await service.SearchAsync(query, cancellationToken));
}
