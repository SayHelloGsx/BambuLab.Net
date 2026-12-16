using Volo.Abp.Localization;

namespace Gsx.Setup
{
    public static class SetupErrorCodes
    {
        public const string Namespace = "Setup";

        public const string AlreadyInitializedWebLocked = "Setup:010001";
        public const string StepNotFound = "Setup:010002";
        public const string StepNotAllowedOnChannel = "Setup:010003";
        public const string ValidationFailed = "Setup:010004";
        public const string ExecutionFailed = "Setup:010005";
        public const string RequiredStepsIncomplete = "Setup:010006";
        public const string StateMutationBusy = "Setup:010007";
        public const string ConcurrencyStampRequired = "Setup:010008";
    }
}
