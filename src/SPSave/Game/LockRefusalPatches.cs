using System;
using System.Reflection;
using Il2CppSystem.Threading.Tasks;
using EFT;
using EFT.Communications;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace SPSave.Game
{
    /// <summary>
    /// MainMenuShowOperation.Init runs MoveBrokenItemsToSortingTable on every menu load: an overlapping or out-of-bounds
    /// item in the stash, equipment or a hideout stash (item-size mods make these) is moved to the sorting table with
    /// a Move item event. While a save waits, the server refuses item events, the menu shows "Critical error" and its
    /// close runs AfterErrorHandler, which runs Init again: the same move, the same refusal, the menu never comes back
    /// (Forge report, 1.1.0). The move waits for the first menu after the raid ends, which runs it as usual.
    /// One /spsave/status call per menu load.
    /// </summary>
    internal sealed class BrokenItemsMovePatch : SavePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(MainMenuShowOperation), nameof(MainMenuShowOperation.MoveBrokenItemsToSortingTable));

        [PatchPrefix]
        private static bool Prefix(ref Task __result)
        {
            try
            {
                if (LockClient.Status()?.Locked != true)
                {
                    return true;
                }
                Plugin.Log.LogInfo("A saved raid is waiting: misplaced items go to the sorting table after it ends, not now (the server refuses item events).");
                __result = Task.CompletedTask;
                return false;
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Checking the lock before the sorting-table move failed: " + e);
                return true;
            }
        }
    }

    /// <summary>
    /// Any other item event the lock refuses in the menu: the stock handler shows "Critical error" and reloads the
    /// whole menu, which sends it again, in a loop. Seen (Forge issue #2, leef_63401, 2026-11-28): a timed quest
    /// (Halloween2026's six-hour operational tasks) ran out while the save waited, and each menu load sends its
    /// QuestFail at once (ConditionsConnectorsManagerClient.ConnectConditionQuestTime → SendOperationRightNow), after
    /// /client/repeatalbeQuests/activityPeriods. A notification says why instead; the server's profile is unchanged,
    /// the resume uses the saved profile, and the first menu after the raid sends it again, unlocked.
    /// </summary>
    internal sealed class LockRefusalErrorPatch : SavePatch
    {
        /// <summary>Starts every refusal message of the SPSave server mod (Patches.cs, Refusal.Message).</summary>
        private const string RefusalPrefix = "SPSave:";

        /// <summary>The player didn't do anything: the game (an expired quest, a stash tidy-up) did.</summary>
        private const string RefusedText =
            "SPSave: a change to your profile (such as an expired quest) waits until your saved raid is resumed or abandoned.";

        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(MainMenuShowOperation), nameof(MainMenuShowOperation.InventoryErrorHandler), new[] { typeof(int), typeof(string) });

        [PatchPrefix]
        private static bool Prefix(int errorCode, string error)
        {
            if (error == null || !error.StartsWith(RefusalPrefix, StringComparison.Ordinal))
            {
                return true;
            }
            Plugin.Log.LogWarning($"The server refused an item event while a saved raid waits ({errorCode}): {error} Shown as a notification, not a critical error.");
            NotificationManager.DisplayWarningNotification(RefusedText);
            return false;
        }
    }
}
