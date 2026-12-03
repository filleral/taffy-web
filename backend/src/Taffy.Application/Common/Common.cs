using System.Globalization;
using System.Net.Mail;
using System.Text;
using Taffy.Domain.Common;

namespace Taffy.Application.Common;

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => PageSize == 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);

    public PagedResult<TOut> Map<TOut>(Func<T, TOut> map) => new(Items.Select(map).ToList(), Page, PageSize, TotalCount);
}

public static class Slug
{
    public static string From(string text)
    {
        var normalized = text.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(normalized.Length);
        var lastDash = false;

        foreach (var c in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (char.IsAsciiLetterOrDigit(c))
            {
                sb.Append(c);
                lastDash = false;
            }
            else if (!lastDash && sb.Length > 0)
            {
                sb.Append('-');
                lastDash = true;
            }
        }

        return sb.ToString().TrimEnd('-');
    }
}

/// <summary>Reglas de validación reutilizables (DRY).</summary>
public static class Rules
{
    public static IEnumerable<Error> Required(string? value, string field, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            yield return Error.Validation(field, $"{field} es obligatorio.");
        }
        else if (value.Length > maxLength)
        {
            yield return Error.Validation(field, $"{field} no puede superar {maxLength} caracteres.");
        }
    }

    public static IEnumerable<Error> MaxLength(string? value, string field, int maxLength)
    {
        if (value is not null && value.Length > maxLength)
        {
            yield return Error.Validation(field, $"{field} no puede superar {maxLength} caracteres.");
        }
    }

    public static IEnumerable<Error> Email(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 254 || !MailAddress.TryCreate(value, out var parsed) || parsed.Address != value.Trim())
        {
            yield return Error.Validation("email", "El correo no es válido.");
        }
    }

    /// <summary>Política alineada con NIST 800-63B: longitud mínima, sin reglas absurdas, sin contener el correo.</summary>
    public static IEnumerable<Error> Password(string? password, string? email)
    {
        if (string.IsNullOrEmpty(password) || password.Length < 10)
        {
            yield return Error.Validation("password", "La contraseña debe tener al menos 10 caracteres.");
            yield break;
        }

        if (password.Length > 128)
        {
            yield return Error.Validation("password", "La contraseña no puede superar 128 caracteres.");
        }

        if (!password.Any(char.IsLetter) || !password.Any(char.IsDigit))
        {
            yield return Error.Validation("password", "La contraseña debe combinar letras y números.");
        }

        var local = email?.Split('@')[0];
        if (!string.IsNullOrWhiteSpace(local) && local.Length >= 4 && password.Contains(local, StringComparison.OrdinalIgnoreCase))
        {
            yield return Error.Validation("password", "La contraseña no puede contener tu correo.");
        }
    }

    public static IEnumerable<Error> Phone(string? phone)
    {
        if (!string.IsNullOrWhiteSpace(phone) && (phone.Length > 20 || !phone.All(c => char.IsDigit(c) || c is '+' or ' ' or '-')))
        {
            yield return Error.Validation("phone", "El teléfono no es válido.");
        }
    }

    public static IEnumerable<Error> Paging(int page, int pageSize)
    {
        if (page < 1)
        {
            yield return Error.Validation("page", "La página debe ser mayor o igual a 1.");
        }

        if (pageSize is < 1 or > 100)
        {
            yield return Error.Validation("pageSize", "El tamaño de página debe estar entre 1 y 100.");
        }
    }
}
