namespace SpaceMMO.Shared.Economy;

/// <summary>What a material strengthens while the pilot has it in use.</summary>
public enum MaterialUse : byte
{
    /// <summary>One unit makes the next <see cref="MaterialCatalog.LaserRoundsPerUnit"/> rounds of laser ammunition stronger.</summary>
    LaserAmmo = 1,
    /// <summary>One unit makes one rocket stronger.</summary>
    Rocket = 2,
    /// <summary>One unit makes the shield generators stronger for <see cref="MaterialCatalog.GeneratorBoostMs"/>.</summary>
    Shield = 3,
    /// <summary>One unit makes the speed generators stronger for <see cref="MaterialCatalog.GeneratorBoostMs"/>.</summary>
    Speed = 4,
}
