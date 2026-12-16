using Volo.Abp.Localization;

namespace Gsx.Setup
{
    public static class SetupConsts
    {
        public const string DefaultDataDirectoryName = "App_Data";
        public const string StateFileName = "setup-state.json";
        public const string EndpointManifestFileName = "setup-endpoint.json";
        public const string IpcTokenFileName = "setup.ipc.token";
        public const string UnixSocketFileName = "setup.sock";
        public const string HeadlessCliFlag = "--setup-headless";
        public const string HeadlessPipeArg = "--setup-ipc-address";
        public const string HeadlessTokenArg = "--setup-ipc-token";
        public const int MaxStepIdLength = 64;
        public const int MaxFieldKeyLength = 128;
    }

    public enum SetupExecutionChannel
    {
        WebWizard = 0,
        LocalCli = 1
    }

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

namespace Gsx.Setup.Localization
{
    [LocalizationResourceName("Setup")]
    public class SetupResource
    {
    }
}
