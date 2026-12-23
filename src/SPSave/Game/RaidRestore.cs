using System;
using System.Collections.Generic;
using System.Linq;
using Comfort.Common;
using EFT;
using EFT.HealthSystem;
using EFT.Interactive;
using EFT.InventoryLogic;
using EFT.Weather;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SPSave.Core;
using SPTushonka.Reflection.Il2Cpp;
using UnityEngine;

namespace SPSave.Game
{
    /// <summary>
    /// Puts the saved raid back once the game has started and the player exists: position, pose, stamina, health
    /// effects that the profile can't carry, doors, weather and time of day. The profile, loot and timer were
    /// substituted earlier by ResumePatches.
    /// </summary>
    internal static class RaidRestore
    {
        internal static void Apply(BaseLocalGame<EftGamePlayerOwner> game)
        {
            var state = ResumeSession.State;
            var world = Singleton<GameWorld>.Instance;
            var player = world.MainPlayer;
            var notes = new List<string>();

            Run("player", notes, () => Place(player, state.Player));
            Run("effects", notes, () => notes.Add(RestoreEffects(player.ActiveHealthController, state.Player.Effects)));
            Run("doors", notes, () => notes.Add(RestoreDoors(state.Doors)));
            Run("search", notes, () => notes.Add(RestoreSearch(player, state.Player)));
            Run("weather", notes, () => notes.Add(RestoreWeather()));
            Run("time of day", notes, () => notes.Add(RestoreTimeOfDay(world, state.Clock)));
            // A save being ended (Killed/MIA) ends a frame after the start: its bots would never be seen.
            if (ResumeSession.Outcome == null)
            {
                Run("bots", notes, () => notes.Add(BotRestore.Spawn(game.TryCast<IBotGame>(), state)));
            }
            else
            {
                notes.Add($"bots not brought back: the raid ends as {ResumeSession.Outcome}");
            }

            Plugin.Log.LogInfo("Raid restored: " + string.Join("; ", notes.Where(n => !string.IsNullOrEmpty(n))));
        }

        internal static string RestoreTimeOfDay(GameWorld world, ClockState clock)
        {
            if (clock == null || clock.GameTimeTicks <= 0 || world.GameDateTime == null)
            {
                return "time of day not saved";
            }
            world.GameDateTime.ResetForce(new DateTime(clock.GameTimeTicks, DateTimeKind.Utc).ToIl2Cpp());
            return "time of day " + clock.GameTime;
        }

        private static void Place(Player player, PlayerState saved)
        {
            if (saved.Position != null && saved.Position.Length == 3)
            {
                player.Teleport(new Vector3 { x = saved.Position[0], y = saved.Position[1], z = saved.Position[2] }, false);
            }
            if (saved.Rotation != null && saved.Rotation.Length == 2)
            {
                player.Rotation = new Vector2 { x = saved.Rotation[0], y = saved.Rotation[1] };
            }
            player.MovementContext.SetPoseLevel(saved.PoseLevel, force: true);
            var physical = player.Physical;
            if (physical != null)
            {
                if (physical.Stamina != null) physical.Stamina.Current = saved.Stamina;
                if (physical.HandsStamina != null) physical.HandsStamina.Current = saved.HandsStamina;
                if (physical.Oxygen != null) physical.Oxygen.Current = saved.Oxygen;
            }
        }

        /// <summary>
        /// Bleeds, fractures and intoxication are IRestorable and come back with the profile's health. These are the
        /// ones the profile drops; anything else that was active (stun, flash, pain from a fracture) is left to the game.
        /// </summary>
        internal static string RestoreEffects(ActiveHealthController health, List<EffectState> saved)
        {
            if (health == null || saved == null)
            {
                return null;
            }
            int added = 0, skipped = 0;
            foreach (var effect in saved)
            {
                if (!Enum.TryParse<EBodyPart>(effect.BodyPart, out var part))
                {
                    skipped++;
                    continue;
                }
                var times = EffectTiming.For(effect.State, effect.TimeLeft, effect.WorkStateTime);
                if (!times.Restore)
                {
                    continue;
                }
                bool done;
                switch (effect.Type)
                {
                    case nameof(ActiveHealthController.Contusion):
                        done = Add<ActiveHealthController.Contusion>(health, part, times, effect, null);
                        break;
                    case nameof(ActiveHealthController.Tremor):
                        done = Add<ActiveHealthController.Tremor>(health, part, times, effect, null);
                        break;
                    case nameof(ActiveHealthController.TunnelVision):
                        done = Add<ActiveHealthController.TunnelVision>(health, part, times, effect, null);
                        break;
                    case nameof(ActiveHealthController.PainKiller):
                        var maxDuration = effect.MaxDuration > 0f ? effect.MaxDuration : times.Work ?? 0f;
                        done = Add<ActiveHealthController.PainKiller>(health, part, times, effect,
                            painKiller => painKiller.StoreValues(effect.ItemTemplateId, maxDuration));
                        break;
                    default:
                        continue;
                }
                if (done) added++; else skipped++;
            }
            return $"{added} effects re-added" + (skipped > 0 ? $", {skipped} skipped" : "");
        }

        private static bool Add<T>(ActiveHealthController health, EBodyPart part, EffectTimes times, EffectState saved, Action<T> init)
            where T : ActiveHealthController.Effect, new()
        {
            var active = health._effects;
            for (var i = 0; i < active.Count; i++)
            {
                if (active[i].BodyPart == part && active[i].TryCast<T>() != null)
                {
                    return false;
                }
            }
            health.AddEffect<T>(part, Seconds(times.Delay), Seconds(times.Work),
                Seconds(saved.ResidueStateTime > 0f ? saved.ResidueStateTime : (float?)null), Seconds(saved.Strength), init);
            return true;
        }

        private static Il2CppSystem.Nullable<float> Seconds(float? value)
        {
            return value == null ? new Il2CppSystem.Nullable<float>() : new Il2CppSystem.Nullable<float>(value.Value);
        }

        /// <summary>
        /// Marks the world's containers searched and their items known as they were at the save, quietly:
        /// UncoverItem and DiscoverItem raise no "searched"/"found" events, so quest counters don't fire again.
        /// </summary>
        private static string RestoreSearch(Player player, PlayerState saved)
        {
            var search = player.SearchController?.TryCast<PlayerSearchController>();
            var active = player.SearchController?.TryCast<ActiveSearchController>();
            if (search == null || ResumeSession.Loot == null)
            {
                return "search state not restored (no search controller)";
            }
            var world = new Dictionary<string, Item>(StringComparer.Ordinal);
            foreach (var entry in ResumeSession.Loot)
            {
                foreach (var item in Il2CppHelpers.WithContents(entry.Item))
                {
                    world[item.Id] = item;
                }
            }
            int searched = 0, known = 0;
            foreach (var id in saved.Searched ?? new List<string>())
            {
                var searchable = world.TryGetValue(id, out var item) ? item.TryCast<SearchableItem>() : null;
                if (searchable != null && !search.IsSearched(searchable))
                {
                    search.UncoverItem(searchable);
                    searched++;
                }
            }
            if (active != null)
            {
                foreach (var id in saved.Known ?? new List<string>())
                {
                    if (world.TryGetValue(id, out var item) && item.CurrentAddress != null && !active.IsItemKnown(item, item.CurrentAddress))
                    {
                        active.DiscoverItem(item);
                        known++;
                    }
                }
            }
            return $"{searched} containers searched, {known} items known";
        }

        /// <summary>WorldInteractiveObject.SetInitialSyncState is the late-join path: state and angle, no interaction events.</summary>
        private static string RestoreDoors(List<DoorState> saved)
        {
            var byId = new Dictionary<string, WorldInteractiveObject>(StringComparer.Ordinal);
            foreach (var obj in LocationScene.GetAllObjects<WorldInteractiveObject>(false).ToManagedList())
            {
                if (obj != null && !string.IsNullOrEmpty(obj.Id) && !byId.ContainsKey(obj.Id))
                {
                    byId.Add(obj.Id, obj);
                }
            }
            int changed = 0, missing = 0;
            const EDoorState settled = EDoorState.Locked | EDoorState.Shut | EDoorState.Open;
            foreach (var door in saved ?? new List<DoorState>())
            {
                if (!byId.TryGetValue(door.Id, out var obj))
                {
                    missing++;
                    continue;
                }
                var state = (EDoorState)door.State;
                if ((state & settled) == 0)
                {
                    continue;
                }
                var breach = door.Broken && obj.TryCast<Door>()?.IsBroken == false;
                if (obj.DoorState == (state & settled) && !breach)
                {
                    continue;
                }
                obj.SetInitialSyncState(new WorldInteractiveObject.InteractiveObjectStatusInfo(door.Id, state, 0f) { IsBroken = door.Broken });
                changed++;
            }
            return $"{changed} doors changed" + (missing > 0 ? $", {missing} not found" : "");
        }

        /// <summary>
        /// Sets the saved curve the way WeatherController.SetWeatherNodes does, without calling it: other mods
        /// (Forecaster) rewrite the nodes passed to SetWeatherNodes.
        /// </summary>
        private static string RestoreWeather()
        {
            var nodes = ResumeSession.Weather;
            var controller = WeatherController.Instance;
            if (nodes == null || nodes.Length == 0 || controller == null)
            {
                return controller == null ? "no weather on this map" : "no weather saved";
            }
            var curve = new WeatherCurve(nodes).Cast<IWeatherCurve>();
            var usual = controller.TryCast<WeatherControllerMono>();
            if (usual != null)
            {
                usual.backendWeatherCurve = curve;
            }
            else
            {
                var other = controller.TryCast<WeatherControllerRs>();
                if (other == null)
                {
                    return "weather NOT restored: unknown weather controller";
                }
                other._backendWeatherCurve = curve;
            }
            var debug = controller.WeatherDebug;
            if (debug != null)
            {
                debug.Enabled = false;
                debug.CopyParams(curve);
            }
            WeatherNodesPatch.Last = nodes;
            return $"weather {nodes.Length} nodes";
        }

        private static void Run(string what, List<string> notes, Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                notes.Add(what + " FAILED");
                Plugin.Log.LogError($"Restoring {what} failed: {e}");
            }
        }
    }
}
