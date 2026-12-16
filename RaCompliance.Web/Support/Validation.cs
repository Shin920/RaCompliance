using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace RaCompliance.Web.Support;

/// <summary>함량(%) 검증: 0~100, DB 정밀도에 맞춰 소수점 5자리까지</summary>
public class PercentAttribute : ValidationAttribute
{
    private const int MaxDecimals = 5;

    protected override ValidationResult? IsValid(object? value, ValidationContext context)
    {
        if (value is not decimal v) return ValidationResult.Success;
        if (v < 0 || v > 100)
            return new ValidationResult($"{context.DisplayName}은(는) 0~100(%) 사이로 입력하세요.");
        if (decimal.Round(v, MaxDecimals) != v)
            return new ValidationResult($"{context.DisplayName}은(는) 소수점 {MaxDecimals}자리까지 입력할 수 있습니다.");
        return ValidationResult.Success;
    }
}

/// <summary>http/https 주소만 허용 (javascript: 등 차단)</summary>
public class HttpUrlAttribute : ValidationAttribute
{
    public static bool IsHttpUrl(string? url) =>
        Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var u) &&
        (u.Scheme == Uri.UriSchemeHttp || u.Scheme == Uri.UriSchemeHttps);

    public override bool IsValid(object? value) =>
        value is not string s || string.IsNullOrWhiteSpace(s) || IsHttpUrl(s);
}

public static class FormSupport
{
    /// <summary>앞뒤 공백 제거. 빈 값은 null</summary>
    public static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    /// <summary>검증 오류를 화면 상단 알림에 표시</summary>
    public static void ShowErrors(this PageModel page) =>
        page.TempData["Error"] = string.Join(" ",
            page.ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).Distinct());

    /// <summary>고유 인덱스 위반(동시 등록으로 인한 중복) 여부</summary>
    public static bool IsDuplicateKey(this DbUpdateException ex) =>
        ex.InnerException is SqlException { Number: 2601 or 2627 };

    /// <summary>값 형식 오류 메시지를 한글로 표시</summary>
    public static void UseKorean(this DefaultModelBindingMessageProvider m)
    {
        m.SetAttemptedValueIsInvalidAccessor((value, _) => $"'{value}'은(는) 올바른 값이 아닙니다.");
        m.SetNonPropertyAttemptedValueIsInvalidAccessor(value => $"'{value}'은(는) 올바른 값이 아닙니다.");
        m.SetUnknownValueIsInvalidAccessor(_ => "입력한 값이 올바르지 않습니다.");
        m.SetNonPropertyUnknownValueIsInvalidAccessor(() => "입력한 값이 올바르지 않습니다.");
        m.SetValueIsInvalidAccessor(value => $"'{value}'은(는) 올바른 값이 아닙니다.");
        m.SetValueMustBeANumberAccessor(_ => "숫자로 입력하세요.");
        m.SetNonPropertyValueMustBeANumberAccessor(() => "숫자로 입력하세요.");
        m.SetValueMustNotBeNullAccessor(_ => "필수 값을 입력하세요.");
        m.SetMissingBindRequiredValueAccessor(_ => "필수 값을 입력하세요.");
        m.SetMissingKeyOrValueAccessor(() => "필수 값을 입력하세요.");
    }
}
