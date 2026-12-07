using System;
using HarmonyLib;
using Verse;

namespace MSKF
{
    // Load smoke test only. No Harmony patches or gameplay state changes.
    public sealed class FrameworkMod : Mod
    {
        public const string PackageId = "phillipfrei.mskf.core";
        public const string Version = "0.0.1-alpha.1";

        public FrameworkMod(ModContentPack content) : base(content)
        {
            var harmonyVersion = typeof(Harmony).Assembly.GetName().Version;
            Log.Message("[MSKF] Core " + Version + " initialized; Harmony assembly " + harmonyVersion + ".");
            LongEventHandler.ExecuteWhenFinished(ReportReady);
        }

        private static void ReportReady()
        {
            Log.Message("[MSKF] Core startup callback reached. Load smoke test only; no gameplay patches installed.");
        }
    }
}
