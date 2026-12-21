namespace Pawse.Core;

/// <summary>Every pose the pixel dog can be in. Phase 1 uses Idle/Walk/Sit/Sleep/Grabbed;
/// Warn/Run/Slap arrive with the focus engine in later phases.</summary>
public enum DogState
{
    Idle,
    Walk,
    Sit,
    Sleep,
    Warn,
    Run,
    Slap,
    Grabbed,
    Happy,
}
