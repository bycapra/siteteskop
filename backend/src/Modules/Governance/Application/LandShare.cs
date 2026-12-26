using System.Numerics;

namespace Siteteskop.Modules.Governance.Application;

/// <summary>Arsa payı; yuvarlanmadan, kesir olarak toplanır ve karşılaştırılır.</summary>
public readonly record struct LandShare(BigInteger Numerator, BigInteger Denominator)
{
    public static readonly LandShare Zero = new(0, 1);

    /// <summary>Paydalar ortak katta birleşir ve sadeleştirilmez: tapudaki payda (ör. 1000) okunur kalır.</summary>
    public static LandShare operator +(LandShare a, LandShare b)
    {
        var common = a.Denominator / BigInteger.GreatestCommonDivisor(a.Denominator, b.Denominator) * b.Denominator;
        return new LandShare(a.Numerator * (common / a.Denominator) + b.Numerator * (common / b.Denominator), common);
    }

    /// <summary>Tam yarı yetmez.</summary>
    public bool IsMoreThanHalfOf(LandShare total) => 2 * Numerator * total.Denominator > total.Numerator * Denominator;

    public bool IsWhole => Numerator == Denominator;

    /// <summary>Yalnız gösterim için, iki basamak (aşağı yuvarlanır: yarıya ulaşmayan pay %50 görünmesin).</summary>
    public decimal Percent => (decimal)(Numerator * 10_000 / Denominator) / 100;

    public override string ToString() => $"{Numerator}/{Denominator}";
}
