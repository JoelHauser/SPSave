using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Comfort.Common;
using EFT;
using EFT.Bots;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using JsonType;
using SPTushonka.Reflection.Il2Cpp;
using SPTushonka.Reflection.Patching;

namespace SPSave.Game
{
    // Every patch here does nothing unless a resume is in progress. All of them run during raid loading or start,
    // never per frame.

    /// <summary>
    /// Starts a resume: swaps in the saved profile at the start of LocalGameMatching, before it preloads
    /// Session.Profile.GetAllPrefabPaths(). Swapping later (LocalGameCreate, the first B1 build) left the saved gear's
    /// models unloaded: no weapon, a broken character.
    /// </summary>
    internal sealed class LocalGameMatchingPatch : SavePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(TarkovApplication), nameof(TarkovApplication.LocalGameMatching));

        [PatchPrefix]
        private static void Prefix(TarkovApplication __instance, bool inTransition)
        {
            if (inTransition)
            {
                ResumeSession.Reset();
                return;
            }
            ResumeSession.TryBegin(__instance);
        }
    }

    /// <summary>
    /// A restored corpse is spawned by GameWorld.SpawnLoot with reinitBody, so Corpse.InitBody loads a bundle for every
    /// entry of its customization. The Voice entry has no model ("Prefab" is a voice name), CustomizationSolver.GetBundle
    /// answers null, and ObjectsFactory.ConvertResourceInfo throws on it: one NullReferenceException per corpse
    /// (2026-11-08, Woods: 5 corpses, 5 errors). A dying bot's corpse never takes this path. InitBody gets a copy
    /// without the entries that have no bundle (1.3.5 inlines LoadCustomizationResources, 4.1's target, into it).
    /// </summary>
    internal sealed class CorpseCustomizationPatch : SavePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(EFT.Interactive.Corpse), nameof(EFT.Interactive.Corpse.InitBody));

        [PatchPrefix]
        private static void Prefix(ref BodyCustomization customization)
        {
            if (!ResumeSession.Active || customization == null)
            {
                return;
            }
            try
            {
                var solver = Singleton<CustomizationSolver>.Instance;
                if (solver == null)
                {
                    return;
                }
                var visible = new BodyCustomization();
                foreach (var part in ResumeSession.PartsWithModel(customization, solver))
                {
                    visible[part.Part] = part.Id;
                }
                customization = visible;
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Preparing a saved corpse's body failed: " + e);
            }
        }
    }

    /// <summary>
    /// Restored corpses need their heads and clothing loaded; in a normal raid that happened when the bot spawned.
    /// They join the player's preload (LocalGameMatching) while a resume is loading.
    /// </summary>
    internal sealed class PrefabPathsPatch : SavePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(Profile), nameof(Profile.GetAllPrefabPaths));

        [PatchPostfix]
        private static void Postfix(Profile __instance, ref Il2CppSystem.Collections.Generic.IEnumerable<ResourceKey> __result)
        {
            if (!ResumeSession.Loading || !Il2CppHelpers.Same(__instance, ResumeSession.Profile))
            {
                return;
            }
            try
            {
                var all = __result.ToManagedList();
                all.AddRange(ResumeSession.CorpseBundles());
                all.AddRange(ResumeSession.BotBundles());
                __result = all.ToIl2CppList().Cast<Il2CppSystem.Collections.Generic.IEnumerable<ResourceKey>>();
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Adding the saved corpses' and bots' models to the preload failed: " + e);
            }
        }
    }

    /// <summary>
    /// A raid that ends normally (extract, death, Leave, timer) can't be resumed: any save made during it is
    /// discarded, matched by the raid's serverId. Save &amp; Quit closes the game without ending the raid, so its save
    /// survives. A save waiting to be resumed belongs to an earlier raid and has a different serverId, so leaving a
    /// resumed raid before taking control keeps it.
    /// </summary>
    internal sealed class RaidEndPatch : SavePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(LocalGame), nameof(LocalGame.Stop));

        [PatchPrefix]
        private static void Prefix(LocalGame __instance, ExitStatus exitStatus)
        {
            // A running autosave stops first (it waits for the worker): it must not lock after the raid ended, and
            // whatever it wrote is retired below with the rest.
            CaptureController.CancelAutosave("the raid ended");
            if (CaptureController.Quitting)
            {
                return;
            }
            try
            {
                var serverId = __instance._raidSettings?.serverId;
                var path = Plugin.SavePath(__instance.Profile.Id);
                var sections = Core.SnapshotFile.LoadNewestValid(path, out _, null);
                if (string.IsNullOrEmpty(serverId) || sections == null ||
                    !sections.TryGetValue(RaidCapture.ManifestSection, out var bytes))
                {
                    return;
                }
                var manifest = Core.SaveJson.Read<Manifest>(bytes);
                if (manifest?.ServerId != serverId)
                {
                    return;
                }
                var retired = Core.SnapshotFile.Retire(path, DateTime.UtcNow);
                LockClient.Unlock();
                Plugin.Log.LogInfo($"Raid ended normally ({exitStatus}), so its save can't be resumed; moved to {retired}.");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Checking for a save to discard at raid end failed: " + e);
            }
        }
    }

    /// <summary>
    /// Fresh spawns in a resumed raid. With the saved waves restored (Waves) they go ahead, and each boss or PMC wave
    /// is logged with the raid time, to check the schedule. Without them (a save from before 0.4.0, or a failed
    /// restore) they are held: the server's waves would start again from zero.
    /// Every fresh spawn passes one of three BotsController methods: old waves and ABPS's scav trickle
    /// (ActivateBotsByWave(SpawnWave)), boss, PMC and quest waves (ActivateBotsByWave(BossLocationSpawn), the
    /// BossSpawnScenario action in LocalGame.Create), and ActivateBotsWithoutWave. Restored bots don't.
    ///
    /// Not B1's BotAmount = NoBots: that also leaves BotsController._canSpawn false, so it never subscribes to OnKill,
    /// OnBeingHit and the grenade events, and restored bots wouldn't react to being shot.
    /// </summary>
    internal static class FreshSpawnGate
    {
        private static int _held;

        internal static bool Allow(string what, bool log = false)
        {
            if (!ResumeSession.HoldFreshSpawns)
            {
                if (log && ResumeSession.Phase != ResumePhase.None)
                {
                    var seconds = Singleton<AbstractGame>.Instance?.GameTimer?.PastTime.TotalSeconds ?? 0d;
                    Plugin.Log.LogInfo($"Resumed raid: {what} spawning at raid time {seconds:F0} s.");
                }
                return true;
            }
            if (_held++ == 0)
            {
                Plugin.Log.LogInfo($"Holding fresh bot spawns in this resumed raid (first: {what}).");
            }
            return false;
        }

        internal static void Reset() => _held = 0;
    }

    internal sealed class WaveSpawnGatePatch : SavePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(BotsController), nameof(BotsController.ActivateBotsByWave), new[] { typeof(SpawnWave) });

        [PatchPrefix]
        private static bool Prefix(SpawnWave wave, ref Il2CppSystem.Threading.Tasks.Task __result)
        {
            if (FreshSpawnGate.Allow($"wave {wave?.WildSpawnType} x{wave?.BotsCount}"))
            {
                return true;
            }
            __result = Il2CppSystem.Threading.Tasks.Task.CompletedTask;
            return false;
        }
    }

    internal sealed class BossSpawnGatePatch : SavePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(BotsController), nameof(BotsController.ActivateBotsByWave), new[] { typeof(BossLocationSpawn) });

        [PatchPrefix]
        private static bool Prefix(BossLocationSpawn wave) => FreshSpawnGate.Allow($"boss wave {wave?.BossType}", log: true);
    }

    internal sealed class FreeSpawnGatePatch : SavePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(BotsController), nameof(BotsController.ActivateBotsWithoutWave));

        [PatchPrefix]
        private static bool Prefix(int count) => FreshSpawnGate.Allow($"{count} bots without a wave");
    }

    /// <summary>The saved world replaces the server's freshly generated loot before it is spawned.</summary>
    internal sealed class SpawnLootPatch : SavePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(BaseLocalGame<EftGamePlayerOwner>), nameof(BaseLocalGame<EftGamePlayerOwner>.SpawnLoot));

        [PatchPrefix]
        private static void Prefix(LocationSettings.Location location)
        {
            if (ResumeSession.Loading && ResumeSession.Loot != null)
            {
                location.Loot = WorldLoot.ToLootData(ResumeSession.Loot);
            }
        }
    }

    /// <summary>
    /// GameWorld.SpawnLoot(initial: true) marks every item found in raid; the saved flags go back afterwards. The player's
    /// ManageGameQuests runs next (BaseLocalGame.SpawnLoot) and must not reset the one-raid quest counters: from here
    /// until the game starts the player counts as continuing a raid (ContinuedSession).
    /// </summary>
    internal sealed class WorldSpawnLootPatch : SavePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(GameWorld), nameof(GameWorld.SpawnLoot));

        [PatchPostfix]
        private static void Postfix(bool initial)
        {
            if (!ResumeSession.Loading || !initial)
            {
                return;
            }
            try
            {
                ResumeSession.RestoreFoundInRaid();
                ContinuedSession.Begin();
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Finishing the saved loot failed: " + e);
            }
        }
    }

    /// <summary>
    /// BaseLocalGame.PlayerFactory clears found-in-raid on the player's items at spawn; not on a resumed profile.
    /// LocalGame.CreateBotByProfile sets every item on a bot to (side == Savage); a restored bot keeps its saved flags.
    /// </summary>
    internal sealed class SpawnedInSessionPatch : SavePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(Profile), nameof(Profile.SetSpawnedInSession));

        [PatchPrefix]
        private static bool Prefix(Profile __instance, bool value)
        {
            if (ResumeSession.IsRestoredBot(__instance))
            {
                return false;
            }
            return value || !ResumeSession.Active || !Il2CppHelpers.Same(__instance, ResumeSession.Profile);
        }
    }

    /// <summary>
    /// The Labs keycard was used when the raid first started; don't use it up again. BaseLocalGame.Run looks for the key
    /// this map uses up in the player's items and removes it. The game has TryGetUsedLocationItemRequirement built into
    /// Run, so the patch is on what that calls. Menus, invites and transits ask the same method: only answered while a
    /// resume is loading.
    /// </summary>
    internal sealed class KeycardPatch : SavePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(LocationAccessRequirementsUtility), nameof(LocationAccessRequirementsUtility.TryFindSatisfiedRequirement));

        [PatchPrefix]
        private static bool Prefix(ref bool __result)
        {
            if (!ResumeSession.Active)
            {
                return true;
            }
            __result = false;
            return false;
        }
    }

    /// <summary>
    /// The game starts (BaseLocalGame.SessionRun, 4.1's vmethod_6): the timer starts, skill fatigue is zeroed, and the
    /// entry point is overwritten from the spawn point. Keep the saved entry point and fatigue, set the clock to the time
    /// played, then restore the rest of the raid.
    /// </summary>
    internal sealed class GameStartPatch : SavePatch
    {
        private static Dictionary<Skill, float> _fatigue;

        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(BaseLocalGame<EftGamePlayerOwner>), nameof(BaseLocalGame<EftGamePlayerOwner>.SessionRun), Type.EmptyTypes);

        [PatchPrefix]
        private static void Prefix(BaseLocalGame<EftGamePlayerOwner> __instance)
        {
            if (!ResumeSession.Loading)
            {
                return;
            }
            try
            {
                ContinuedSession.End();
                var saved = ResumeSession.Profile.Info.EntryPoint;
                if (!string.IsNullOrEmpty(saved))
                {
                    __instance._entryPoint = saved;
                }
                _fatigue = new Dictionary<Skill, float>();
                foreach (var skill in __instance.Profile.Skills.Skills)
                {
                    _fatigue[skill] = skill.PointsEarned;
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Keeping the entry point and skill fatigue failed: " + e);
            }
        }

        [PatchPostfix]
        private static void Postfix(BaseLocalGame<EftGamePlayerOwner> __instance)
        {
            if (!ResumeSession.Loading)
            {
                return;
            }
            Step("skill fatigue", () =>
            {
                foreach (var pair in _fatigue ?? new Dictionary<Skill, float>())
                {
                    pair.Key.SetPointsEarnedInSession(pair.Value, true);
                }
                _fatigue = null;
            });
            Step("raid clock", () => SetClock(__instance.GameTimer, ResumeSession.State?.Clock));
            Step("wave timers", () =>
            {
                if (ResumeSession.WavesRestored)
                {
                    Waves.AlignToRaidClock();
                }
            });
            Step("raid", () => RaidRestore.Apply(__instance));
            Step("last steps", () =>
            {
                if (ResumeSession.Outcome != null)
                {
                    ResolveBlackout.Begin();
                    ResolveController.Attach(__instance.GameWorld);
                }
                else
                {
                    ReadyController.Attach(__instance.GameWorld);
                }
            });
        }

        /// <summary>
        /// The raid timer has just started from zero; it now reads the time already played, so the clock and the
        /// "run-through" rule are right. Set on the timer itself: starting it again would raise its started event twice.
        /// </summary>
        private static void SetClock(GameTimer timer, ClockState clock)
        {
            if (timer == null || clock == null || clock.SessionSeconds <= 0)
            {
                return;
            }
            var past = Math.Max(0d, Math.Min(clock.PastSeconds, clock.SessionSeconds));
            var start = DateTimeExtensions.UtcNow.ToManaged() - TimeSpan.FromSeconds(past);
            timer._start = ((DateTime?)start).ToIl2Cpp();
            timer._escape = ((DateTime?)(start + TimeSpan.FromSeconds(clock.SessionSeconds))).ToIl2Cpp();
            timer.SessionTime = ((TimeSpan?)TimeSpan.FromSeconds(clock.SessionSeconds)).ToIl2Cpp();
            Plugin.Log.LogInfo($"Raid clock set: {timer.PastTime.ToManaged().TotalSeconds:F0} s played of {clock.SessionSeconds:F0} s (saved {past:F0} s).");
        }

        private static void Step(string what, Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"Restoring the raid: {what} failed: {e}");
            }
        }
    }
}
