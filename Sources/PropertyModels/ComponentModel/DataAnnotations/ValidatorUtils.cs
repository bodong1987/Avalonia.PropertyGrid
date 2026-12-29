using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using PropertyModels.Extensions;

namespace PropertyModels.ComponentModel.DataAnnotations;

/// <summary>
/// Class ValidatorUtils.
/// </summary>
public static class ValidatorUtils
{
    /// <summary>
    /// Tries the validate object.
    /// </summary>
    /// <param name="target">The target.</param>
    /// <param name="message">The message.</param>
    /// <returns><c>true</c> valid object and properties, <c>false</c> otherwise.</returns>
    public static bool TryValidateObject(object target, out string message)
    {
        foreach (PropertyDescriptor property in TypeDescriptor.GetProperties(target))
        {
            if (property.IsDefined<ValidationAttribute>())
            {
                var results = new List<ValidationResult>();

                if (!TryValidateValue(property.GetValue(target), target, property, results))
                {
                    message = string.Join(Environment.NewLine, results.Select(x => x.GetDisplayMessage()));
                    return false;
                }
            }
        }

        message = string.Empty;
        return true;
    }

    /// <summary>
    /// Tries the validate property.
    /// </summary>
    /// <param name="component">The component.</param>
    /// <param name="property">The property.</param>
    /// <param name="message">The message.</param>
    /// <returns><c>true</c> is valid, <c>false</c> otherwise.</returns>
    public static bool TryValidateProperty(object component, PropertyDescriptor property, out string message)
    {
        if (property.IsDefined<ValidationAttribute>())
        {
            var results = new List<ValidationResult>();

            if (!TryValidateValue(property.GetValue(component), component, property, results))
            {
                message = string.Join(Environment.NewLine, results.Select(x => x.GetDisplayMessage()));
                return false;
            }
        }

        message = string.Empty;

        return true;
    }

    private static bool TryValidateValue(object? value, object component, PropertyDescriptor property, List<ValidationResult> results)
    {
        var context = new ValidationContext(component)
        {
            DisplayName = property.DisplayName,
            MemberName = property.Name
        };

        try
        {
            return Validator.TryValidateValue(
#if NET8_0_OR_GREATER
                value,
#else
                // NET6/NET7/netstandard2.1 reference assemblies declare 'object value' as non-nullable.
                value!,
#endif
                context,
                results,
                property.GetCustomAttributes<ValidationAttribute>()
            );
        }
        catch (Exception e)
        {
            results.Add(new ValidationResult($"{property.DisplayName}: {e.Message}"));
            return false;
        }
    }
}