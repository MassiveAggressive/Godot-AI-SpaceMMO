namespace SpaceMMO.Shared.Combat;

/// <summary>Hull and shield after a hit, and how much each one took.</summary>
public readonly record struct DamageResult(int Hull, int Shield, int ShieldDamage, int HullDamage);
