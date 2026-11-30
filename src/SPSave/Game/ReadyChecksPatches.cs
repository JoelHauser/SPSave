using System.Reflection;
using EFT;
using HarmonyLib;
using SPT.Reflection.Patching;

namespace SPSave.Game
{
    /// <summary>
    /// Starting a saved raid (RECONNECT and LEAVE) goes through the menu's Ready handler, MainMenuShowOperation.method_27,
    /// which first checks the profile in the menu: access keys (method_54) and the lobby's carry limits (method_58).
    /// A raid reached by transit has a menu profile with loot found on the maps before it, under the looser raid limits
    /// (many keycards: 5 in a raid, 1 in the lobby), and without a keycard used on the way in. Either check refuses both
    /// RECONNECT and LEAVE, while the lock refuses moving the items (carry limits: Forge issue #3, L1monat54,
    /// 2026-11-30, Customs to Shoreline). The raid was already entered, so neither applies.
    /// Both run inside method_27 before its first await, so the flag covers only that call, never a normal Ready.
    /// </summary>
    internal static class ReadyChecks
    {
        internal static bool Skip;
    }

    internal sealed class AccessKeysCheckPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.Method(typeof(MainMenuShowOperation), nameof(MainMenuShowOperation.method_54));

        [PatchPrefix]
        private static bool Prefix(MainMenuShowOperation __instance, ref bool __result)
        {
            if (!ReadyChecks.Skip)
            {
                return true;
            }
            __instance.raidSettings_0.KeyId = string.Empty;
            __result = true;
            return false;
        }
    }

    internal sealed class CarryLimitsCheckPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.Method(typeof(MainMenuShowOperation), nameof(MainMenuShowOperation.method_58));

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
