using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Linq.Expressions;

namespace RaCompliance.Web.Models;

/// <summary>국가·지역 (한국, 미국, 일본, EU, ASEAN 등)</summary>
public class Country
{
    public int Id { get; set; }

    [MaxLength(10)]
    public string Code { get; set; } = "";

    [MaxLength(50)]
    public string Name { get; set; } = "";

    public int SortOrder { get; set; }

    public List<RegulationRule> Rules { get; set; } = [];
}

/// <summary>성분 (INCI 기준, CAS No.로 식별)</summary>
public class Ingredient
{
    public int Id { get; set; }

    [MaxLength(300)]
    public string InciName { get; set; } = "";

    [MaxLength(200)]
    public string? KoreanName { get; set; }

    [MaxLength(50)]
    public string? CasNo { get; set; }

    public DateTime CreatedAt { get; set; }

    public List<MaterialIngredient> MaterialIngredients { get; set; } = [];
    public List<RegulationRule> Rules { get; set; } = [];
}

/// <summary>원료</summary>
public class Material
{
    public int Id { get; set; }

    [MaxLength(50)]
    public string Code { get; set; } = "";

    [MaxLength(200)]
    public string Name { get; set; } = "";

    [MaxLength(200)]
    public string? Manufacturer { get; set; }

    [MaxLength(200)]
    public string? Supplier { get; set; }

    [MaxLength(1000)]
    public string? Note { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    public List<MaterialIngredient> Ingredients { get; set; } = [];
}

/// <summary>원료 내 성분과 함량 (원료–성분 다대다)</summary>
public class MaterialIngredient
{
    public int Id { get; set; }

    public int MaterialId { get; set; }
    public Material? Material { get; set; }

    public int IngredientId { get; set; }
    public Ingredient? Ingredient { get; set; }

    /// <summary>원료 내 함량(%). 서류에 없으면 null → 판단 보류 대상</summary>
    public decimal? ContentPercent { get; set; }

    /// <summary>근거 서류 파일명 (클라우디움)</summary>
    [MaxLength(300)]
    public string? SourceDocument { get; set; }

    public int? SourcePage { get; set; }
}

public enum RuleType
{
    Prohibited,   // 금지
    Restricted,   // 함량 제한
    Conditional   // 조건부 허용
}

public enum ProductScope
{
    All,       // 전체
    RinseOff,  // 씻어내는 제품
    LeaveOn    // 바르는(사용 후 씻어내지 않는) 제품
}

/// <summary>국가별 성분 규제 기준</summary>
public class RegulationRule
{
    public int Id { get; set; }

    public int CountryId { get; set; }
    public Country? Country { get; set; }

    public int IngredientId { get; set; }
    public Ingredient? Ingredient { get; set; }

    public RuleType Type { get; set; }

    /// <summary>완제품 기준 최대 허용 함량(%). 금지는 null</summary>
    public decimal? MaxPercent { get; set; }

    public ProductScope Scope { get; set; }

    [MaxLength(500)]
    public string? Condition { get; set; }

    [MaxLength(300)]
    public string? LegalBasis { get; set; }

    [MaxLength(500)]
    public string? SourceUrl { get; set; }

    public DateTime? EffectiveDate { get; set; }

    public bool IsActive { get; set; } = true;

    [MaxLength(100)]
    public string? UpdatedBy { get; set; }

    public DateTime UpdatedAt { get; set; }

    /// <summary>오늘 실제로 적용되는 기준 (활성이며 시행일이 지났거나 없음)</summary>
    public static Expression<Func<RegulationRule, bool>> InEffect(DateTime today) =>
        r => r.IsActive && (r.EffectiveDate == null || r.EffectiveDate <= today);

    /// <summary>아직 시행 전인지 여부</summary>
    public bool IsUpcoming(DateTime today) => EffectiveDate > today;
}

/// <summary>화면 표시용 한글 라벨</summary>
public static class Labels
{
    public static string Of(RuleType t) => t switch
    {
        RuleType.Prohibited => "금지",
        RuleType.Restricted => "함량 제한",
        RuleType.Conditional => "조건부 허용",
        _ => t.ToString()
    };

    public static string Of(ProductScope s) => s switch
    {
        ProductScope.All => "전체",
        ProductScope.RinseOff => "씻어내는 제품",
        ProductScope.LeaveOn => "바르는 제품",
        _ => s.ToString()
    };

    public static string BadgeClass(RuleType t) => t switch
    {
        RuleType.Prohibited => "st st-bad",
        RuleType.Restricted => "st st-warn",
        _ => "st st-info"
    };

    /// <summary>입력칸에 다시 채울 숫자</summary>
    public static string Num(decimal? v) => v?.ToString("0.#####", CultureInfo.InvariantCulture) ?? "";

    public static string Pct(decimal? v) => v.HasValue ? v.Value.ToString("0.#####") + "%" : "-";
}
