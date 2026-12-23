using System.Reflection;
using EFT;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace SPSave.Game
{
    /// <summary>
    /// Starting a saved raid (RECONNECT and LEAVE) goes through the menu's Ready handler, MatchmakerOperation.Ready,
    /// which first checks the profile in the menu: access keys (LocationKeyCheck) and the lobby's carry limits
    /// (ItemsRestrictionCheck). A raid reached by transit has a menu profile with loot found on the maps before it, under
    /// the looser raid limits (many keycards: 5 in a raid, 1 in the lobby), and without a keycard used on the way in.
    /// Either check refuses both RECONNECT and LEAVE, while the lock refuses moving the items (carry limits: Forge issue
    /// #3, L1monat54, 2026-11-30, Customs to Shoreline). The raid was already entered, so neither applies.
    /// Ready awaits the matchmaker before checking on 1.3.5, so the flag stays up until Ready finishes (SavedRaidMenu.Start).
    /// </summary>
    internal static class ReadyChecks
    {
        internal static bool Skip;
    }

    internal sealed class AccessKeysCheckPatch : SavePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(MatchmakerOperation), nameof(MatchmakerOperation.LocationKeyCheck));

        [PatchPrefix]
        private static bool Prefix(MatchmakerOperation __instance, ref bool __result)
        {
            if (!ReadyChecks.Skip)
            {
                return true;
            }
            __instance._raidSettings.KeyId = string.Empty;
            __result = true;
            return false;
        }
    }

    internal sealed class CarryLimitsCheckPatch : SavePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(MatchmakerOperation), nameof(MatchmakerOperation.ItemsRestrictionCheck));

        [PatchPrefix]
        private static bool Prefix(ref bool __result)
        {
            if (!ReadyChecks.Skip)
            {
                return true;
            }
            __result = true;
            return false;
        }
    }
}
