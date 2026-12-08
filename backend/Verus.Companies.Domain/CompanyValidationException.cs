using System.Collections.ObjectModel;

namespace Verus.Companies.Domain;

public sealed class CompanyValidationException : Exception
{
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Errors { get; }

    public CompanyValidationException(IDictionary<string, string> errors)
        : base("Company validation failed.")
    {
        Errors = new ReadOnlyDictionary<string, IReadOnlyList<string>>(
            errors.ToDictionary(p => p.Key,
                p => (IReadOnlyList<string>)Array.AsReadOnly(new[] { p.Value })));
    }
}
