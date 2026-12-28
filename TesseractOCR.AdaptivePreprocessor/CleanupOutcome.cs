namespace TesseractOCR.AdaptivePreprocessor;

/// <summary>
///     Describes the outcome of a problem-based cleanup step.
/// </summary>
public enum CleanupOutcome
{
    /// <summary>
    ///     The operation was applied.
    /// </summary>
    Applied,
    /// <summary>
    ///     The operation was not attempted.
    /// </summary>
    Skipped,
    /// <summary>
    ///     The candidate was rejected by a safeguard.
    /// </summary>
    Rejected,
    /// <summary>
    ///     The applied operation was later undone by the overall cleanup safeguard.
    /// </summary>
    Reverted
}