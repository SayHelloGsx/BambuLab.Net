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
}
