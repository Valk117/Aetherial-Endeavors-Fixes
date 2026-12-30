namespace AetherialEndeavorsFixes
{
    internal static class RunicBarrierKnown
    {
        internal const string PluginHash = "8d317208739d060ec62ec45250853289e8a2334faeb79206a927c7514e0f8f59";
        internal const string Plugin101Hash = "84f23d9dd3aabcf95e37b8a8ae8466686c7fcc07d70bc5f961142c663423c618";
        internal const string Plugin102Hash = "012ce68e041607b4529b3be349fa655fa0dbb18042a873140698e0c42108fd7d";
        internal static bool SupportedPlugin(string hash) { return hash == PluginHash || hash == Plugin101Hash || hash == Plugin102Hash; }
        internal static readonly string[] DefinitionHashes = {
            "4e57d616f4c4eda9601e9f1d488a3f28af4d7be8f8c6135ed8be127a69a5bff5",
            "6b14d62efed23f723b54a70a1381efbd964a86ecf351fef0fb5892dffd5a8fef",
            "6e0e8e3c78277085b054edb8058c5d4118f9d6a9d969c05474df1551e5b1e179"
        };
        internal static string[] DefinitionHashesFor(string pluginHash)
        {
            return new[] {
                pluginHash == Plugin102Hash ? "766a8025208ffe3895cd1577a94a5a32c3910a9bf8613620543bde00f241dcf6" : DefinitionHashes[0],
                DefinitionHashes[1], DefinitionHashes[2]
            };
        }
        internal static readonly string[] Owners = {
            "Wrango-Runic_Barrier", "classfixesmos", "GarstigeHobbitse-Supportive_Rune_Sage_EN"
        };
    }
}
