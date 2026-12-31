namespace WarhammerOldWorld.Naval.Domain;

public enum VesselTier
{
    Light,
    Medium,
    Heavy,
    Capital
}

public enum PropulsionType
{
    Oars,
    Sail,
    SailAndOars,
    Steam,
    SteamSubmersible,
    DeadRowers,
    SpectralWind,
    WarpEngine,
    PedalPaddles
}

[Flags]
public enum HullTraits
{
    None = 0,
    Armored = 1,
    RamProw = 2,
    ShallowDraft = 4,
    Submersible = 8,
    Regenerating = 16,
    Ethereal = 32,
    Burning = 64,
    Plagued = 128,
    Makeshift = 256
}

/// <summary>Гнізда для артилерії: на носі, на кожному борту та на кормі.</summary>
public readonly record struct HardpointSlots(int Bow, int PerSide, int Stern)
{
    public int Total => Bow + PerSide * 2 + Stern;
}

/// <summary>Палуба в блоках: центр у початку координат, ніс дивиться на -Z.</summary>
public readonly record struct DeckBounds(double Width, double Length, double Height)
{
    public bool Contains(DeckPoint local)
        => Math.Abs(local.X) <= Width / 2 && Math.Abs(local.Z) <= Length / 2 && local.Y >= -0.5 && local.Y <= Height;
}

/// <param name="FactionId">Батьківська фракція, як <c>ParentFactionId</c> у профілі держави.</param>
/// <param name="EmittedCorruption">Порча на палубі, відсоткових пунктів за хвилину.</param>
/// <param name="DecelerationRate">Темп гальмування, 1/с: що менше, то довше корабель іде за інерцією.</param>
public sealed record VesselSpec(
    string Id,
    string NameKey,
    string FactionId,
    VesselTier Tier,
    PropulsionType Propulsion,
    HardpointSlots HardpointSlots,
    HullTraits HullTraits,
    float EmittedCorruption,
    double DecelerationRate,
    DeckBounds DeckBounds,
    bool AllowDeckWalkWhileMoving = true);
