using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;

namespace ParcelTracking.Application.Validation;

[AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
public sealed class PostalCodeByCountryAttribute : ValidationAttribute
{
    private readonly string _countryCodePropertyName;

    public PostalCodeByCountryAttribute(string countryCodePropertyName)
    {
        _countryCodePropertyName = countryCodePropertyName;
    }

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        var postalCode = value as string;

        var countryProperty = validationContext.ObjectType.GetProperty(_countryCodePropertyName);
        if (countryProperty is null)
        {
            return new ValidationResult($"Unknown property: {_countryCodePropertyName}");
        }

        var countryCodeValue = countryProperty.GetValue(validationContext.ObjectInstance) as string;

        if (string.IsNullOrWhiteSpace(postalCode) || string.IsNullOrWhiteSpace(countryCodeValue))
        {
            return ValidationResult.Success;
        }

        postalCode = postalCode.Trim();
        var countryCode = countryCodeValue.Trim().ToUpperInvariant();

        var isValid = countryCode switch
        {
            "US" => Regex.IsMatch(postalCode, @"^\d{5}(-\d{4})?$"),
            "CA" => Regex.IsMatch(postalCode, @"^[A-Za-z]\d[A-Za-z][ -]?\d[A-Za-z]\d$"),
            "FR" => Regex.IsMatch(postalCode, @"^\d{5}$"),
            "DE" => Regex.IsMatch(postalCode, @"^\d{5}$"),
            "JP" => Regex.IsMatch(postalCode, @"^\d{3}-?\d{4}$"),
            _ => true
        };

        if (isValid)
        {
            return ValidationResult.Success;
        }

        var message = countryCode switch
        {
            "US" => "PostalCode for US must be 5 digits or ZIP+4 format (e.g. 12345 or 12345-6789).",
            "CA" => "PostalCode for CA must match Canadian format (e.g. K1A 0B1 or K1A0B1).",
            "FR" => "PostalCode for FR must be 5 digits.",
            "DE" => "PostalCode for DE must be 5 digits.",
            "JP" => "PostalCode for JP must be 7 digits or format 123-4567.",
            _ => "Invalid postal code format."
        };

        return new ValidationResult(message);
    }
}