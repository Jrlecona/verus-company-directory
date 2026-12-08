using Verus.Companies.Api;
using Verus.Companies.Application;
using Verus.Companies.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddCompanyApplication();
builder.Services.AddSingleton<ICompanyRepository, InMemoryCompanyRepository>();
builder.Services.AddSingleton<ICompanySeeder, SampleCompanySeeder>();
builder.Services.AddControllers().ConfigureApiBehaviorOptions(options =>
{
    options.SuppressMapClientErrors = true;
    options.InvalidModelStateResponseFactory = ProblemResponses.InvalidModel;
});
builder.Services.AddCors(options => options.AddPolicy("Angular", policy => policy
    .WithOrigins("http://localhost:4200").WithMethods("GET", "POST").AllowAnyHeader()));

var app = builder.Build();

app.UseMiddleware<ProblemDetailsMiddleware>();
app.UseRouting();
app.UseCors("Angular");
app.UseAuthorization();
app.MapControllers();

if (app.Configuration.GetValue<bool>("SeedSampleData"))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<ICompanySeeder>().SeedAsync(app.Lifetime.ApplicationStopping);
}

await app.RunAsync();

public partial class Program;
