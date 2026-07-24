namespace AngleZero.Team
{
    /// <summary>Explicit outcome of <see cref="TeamRoster.Register"/>, so a rejected registration
    /// is a detectable, loggable result rather than a silent no-op or overwrite.</summary>
    public enum TeamRegistrationResult
    {
        Registered,
        AlreadyRegistered,
        DuplicateActorId,
        Rejected,
    }
}
