namespace SpaceMMO.Shared.Economy;

/// <summary>
/// What a hangar action cost, in every currency the pilot has: credits, Eter and Energy (negative: received, as for a
/// sale or a reward). A purchase is a purchase whatever it is paid with: the server writes each one to the pilot's
/// transaction log (<c>pilot_transactions</c>) with all three amounts.
/// </summary>
public readonly record struct Payment(long Credits = 0, long Eter = 0, long Energy = 0)
{
    /// <summary>Nothing changed hands.</summary>
    public bool IsNone => Credits == 0 && Eter == 0 && Energy == 0;

    /// <summary>Something was paid (and nothing received): a purchase rather than a sale or a reward.</summary>
    public bool IsSpending => !IsNone && Credits >= 0 && Eter >= 0 && Energy >= 0;

    /// <summary><paramref name="amount"/> in <paramref name="currency"/>.</summary>
    public static Payment Of(Currency currency, long amount) =>
        currency == Currency.Eter ? new Payment(Eter: amount) : new Payment(Credits: amount);

    public static Payment operator +(Payment a, Payment b) => new(a.Credits + b.Credits, a.Eter + b.Eter, a.Energy + b.Energy);

    public static Payment operator -(Payment payment) => new(-payment.Credits, -payment.Eter, -payment.Energy);
}
