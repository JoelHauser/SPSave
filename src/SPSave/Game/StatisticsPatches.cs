using System;
using System.Reflection;
using Comfort.Common;
using EFT;
using EFT.Counters;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SPTushonka.Reflection.Il2Cpp;
using SPTushonka.Reflection.Patching;

namespace SPSave.Game
{
    /// <summary>
    /// A resumed raid continues the saved raid's statistics session and one-raid quest counters instead of starting new
    /// ones, which is what the game itself does for a map-to-map transit.
    ///
    /// Two things at a raid's start wipe the progress made in it so far, unless the player is in
    /// TransitController.summonedTransits with a count above 0:
    /// - BaseStatisticsManager.BeginStatisticsSession (from Player.Init) clears EftStats.SessionCounters (this raid's kill,
    ///   looting, healing and search XP, kills, ammo used: the raid-end XP and stats come from them), DamageHistory and
    ///   Victims (the kill list on the results screen and for PMC chat responses);
    /// - Player.ManageGameQuests (BaseLocalGame.SpawnLoot, right after GameWorld.SpawnLoot) resets every quest counter that
    ///   only counts within one raid ("kill 5 in one raid").
    /// The 4.1 version answered TransitController.IsTransit; 1.3.5 inlines that method and the second check, so the entry
    /// both of them look up is there instead, only for as long as each step runs. Its map list is empty, so
    /// CheckMapTransitConditions (quests that ask for a transit) finds nothing to count.
    /// </summary>
    internal static class ContinuedSession
    {
        private static string _addedFor;

        /// <summary>The resumed player counts as continuing a raid until <see cref="End"/>.</summary>
        internal static void Begin()
        {
            var id = ResumeSession.Profile?.Id;
            var transits = Singleton<GameWorld>.Instance?.TransitController?.summonedTransits;
            if (id == null || _addedFor != null)
            {
                return;
            }
            if (transits == null)
            {
                Plugin.Log.LogWarning("This raid has no transit controller: its statistics and one-raid quest counters start over.");
                return;
            }
            if (transits.ContainsKey(id))
            {
                // A real transit's entry already does this.
                return;
            }
            transits[id] = new Transit(ResumeSession.Manifest?.ServerId ?? "", 1, new Il2CppStringArray(0), false);
            _addedFor = id;
        }

        internal static void End()
        {
            var id = _addedFor;
            _addedFor = null;
            if (id != null)
            {
                Singleton<GameWorld>.Instance?.TransitController?.summonedTransits?.Remove(id);
            }
        }
    }

    internal sealed class BeginStatisticsSessionPatch : SavePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(BaseStatisticsManager), nameof(BaseStatisticsManager.BeginStatisticsSession));

        private static bool Resumed(BaseStatisticsManager manager)
        {
            return ResumeSession.Active && Il2CppHelpers.Same(manager.Profile, ResumeSession.Profile);
        }

        [PatchPrefix]
        private static void Prefix(BaseStatisticsManager __instance)
        {
            try
            {
                if (Resumed(__instance))
                {
                    ContinuedSession.Begin();
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Carrying on the raid's statistics failed: " + e);
            }
        }

        [PatchPostfix]
        private static void Postfix(BaseStatisticsManager __instance)
        {
            try
            {
                if (!Resumed(__instance))
                {
                    return;
                }
                ContinuedSession.End();
                var stats = __instance.Profile.EftStats;
                Plugin.Log.LogInfo($"Raid statistics carried on from the save: {stats.SessionCounters?.GetAllInt(CounterTag.Exp.BoxIl2Cpp()) ?? 0} session XP so far, " +
                                   $"{stats.SessionCounters?.GetInt(PredefinedCounters.Kills) ?? 0} kills, {stats.Victims?.Count ?? 0} on the kill list.");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Reading the carried-on statistics failed: " + e);
            }
        }
    }
}
