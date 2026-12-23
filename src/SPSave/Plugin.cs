using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using SPSave.Game;
using SPTushonka.Reflection.Il2Cpp;

namespace SPSave
{
    // SPT 5.0 (EFT 1.3.5, IL2CPP). The 4.1 version's support for SAIN, ABPS, Pit FireTeam, Raid Review and Boss Notifier
    // isn't in this build: those mods have no 5.0 version to check it against (see CLAUDE.md).
    [BepInPlugin(Guid, "SPSave", Version)]
    [BepInDependency("com.sptushonka.core")]
    public sealed class Plugin : BasePlugin
    {
        public const string Guid = "com.mybutthasarash.spsave";

        /// <summary>The GUID of the first 1.0.0 build; saves made with it list it among their plugins.</summary>
        public const string OldGuid = "com.joelhauser.spsave";
        public const string Version = "2.0.0";

        internal static new ManualLogSource Log;
        internal static ConfigEntry<float> CombatWindowSeconds;
        internal static ConfigEntry<int> AutoSaveMinutes;

        private readonly HotReloadTeardown _teardown = new HotReloadTeardown();

        /// <summary>&lt;game root&gt;\SPSave: saves\&lt;profile id&gt;\raid.spsave, with used-up saves under used\.</summary>
        internal static string SaveRoot => Path.Combine(BepInEx.Paths.GameRootPath, "SPSave");

        internal static string SavePath(string profileId) => Path.Combine(SaveRoot, "saves", profileId, "raid.spsave");

        public override void Load()
        {
            Log = base.Log;
            CombatWindowSeconds = Config.Bind("Saving", "Combat window (seconds)", 30f,
                "A bot that saw or shot at you within this many seconds, or sees you now, means you are in combat: " +
                "saving then counts as dying.");
            AutoSaveMinutes = Config.Bind("Saving", "Autosave every (minutes)", 0,
                new ConfigDescription(
                    "0 = off. Saves the raid in the background every this many minutes (not in combat), so a game crash " +
                    "can be resumed with RECONNECT. Closing the game normally (Alt-F4, the window's X) still scraps the " +
                    "raid. Each autosave costs a short hitch (longer on big maps); the rest runs in the background.",
                    new AcceptableValueRange<int>(0, 60)));

            // The controllers are MonoBehaviours the game has to know before any is attached.
            Il2CppInjection.RegisterAll(typeof(Plugin).Assembly, Log);

            // Listed one by one so SPT's analyzer sees each patch enabled (SPT0013).
            // Recorded once per raid, for the save (weather nodes, wave scenario start times).
            new RaidStartPatch().TryEnable();
            new WeatherNodesPatch().TryEnable();
            new WeatherNodesRsPatch().TryEnable();
            new BossRunPatch().TryEnable();
            new OldWavesRunPatch().TryEnable();

            // Menus: SAVE & QUIT in the pause menu, the reconnect-mode main menu.
            new PauseMenuButtonPatch().TryEnable();
            new MainMenuPatch().TryEnable();
            new BrokenItemsMovePatch().TryEnable();
            new LockRefusalErrorPatch().TryEnable();
            new AccessKeysCheckPatch().TryEnable();
            new CarryLimitsCheckPatch().TryEnable();

            // Resume: the saved profile, world, waves and bots go in while the raid loads.
            new LocalGameMatchingPatch().TryEnable();
            new PrefabPathsPatch().TryEnable();
            new CorpseCustomizationPatch().TryEnable();
            new LocalGameCreatePatch().TryEnable();
            new WaveSpawnGatePatch().TryEnable();
            new BossSpawnGatePatch().TryEnable();
            new FreeSpawnGatePatch().TryEnable();
            new SpawnLootPatch().TryEnable();
            new WorldSpawnLootPatch().TryEnable();
            new SpawnedInSessionPatch().TryEnable();
            new KeycardPatch().TryEnable();
            new GameStartPatch().TryEnable();
            new ZombieMidSessionPatch().TryEnable();

            // Progress carried over from earlier sessions of the raid.
            new BeginStatisticsSessionPatch().TryEnable();

            // Raid end: a Killed/MIA ending behind a black screen, and a normal end discarding its save.
            new ShowBlackImagePatch().TryEnable();
            new RaidEndPatch().TryEnable();

            _teardown.Add(SavePatch.DisableAll);
            _teardown.Add(CaptureController.Remove);
            _teardown.Add(PauseMenuButtonPatch.Remove);
            _teardown.Add(ResumeSession.Reset);

            if (SavePatch.Failed.Count > 0)
            {
                Log.LogError($"SPSave {Version}: {SavePatch.Failed.Count} patch(es) failed ({string.Join(", ", SavePatch.Failed)}). " +
                             "Saving and resuming are off, so no raid can be lost; a waiting save is kept.");
            }
            else
            {
                Log.LogInfo($"SPSave {Version} loaded.");
            }
        }

        public override bool Unload()
        {
            _teardown.Run(Log);
            return true;
        }
    }
}
