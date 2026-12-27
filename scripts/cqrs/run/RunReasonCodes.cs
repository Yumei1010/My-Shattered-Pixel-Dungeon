namespace MyShatteredPixelDungeon.scripts.cqrs.run;

public static class RunReasonCodes
{
    public const string None = "none";
    public const string InvalidRequest = "invalid_request";
    public const string NoActiveRun = "no_active_run";
    public const string StaleRun = "stale_run";
    public const string InvalidLifecyclePhase = "invalid_lifecycle_phase";
    public const string RunFaulted = "run_faulted";
    public const string DuplicateCompletion = "duplicate_completion";
    public const string UnknownAction = "unknown_action";
    public const string InvalidTarget = "invalid_target";
    public const string JumpConfirmationRequired = "jump_confirmation_required";
    public const string RequestCancelled = "request_cancelled";
    public const string NestedExternalRequest = "nested_external_request";
    public const string NotificationFault = "notification_fault";
    public const string PersistenceFailed = "persistence_failed";
    public const string PartialFailure = "partial_failure";
    public const string UnexpectedFault = "unexpected_fault";
}
