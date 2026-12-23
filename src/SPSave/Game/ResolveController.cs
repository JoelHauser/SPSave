using System;
using System.Collections;
using Comfort.Common;
using EFT;
using EFT.UI;
using SPSave.Core;
using SPTushonka.Reflection.Il2Cpp;
using UnityEngine;

namespace SPSave.Game
{
    /// <summary>
    /// Ends a resumed raid at once as Killed or MIA (Abandon, a combat save) through the game's own exits, so
    /// Player.OnGameSessionEnd runs: session XP into the level, death/MIA counters, quest exit and fail conditions.
    /// The save holds the profile from before all of that; sending it to the server as is would skip it (C1,
    /// docs/C-SERVER-API.md).
    /// Killed: ActiveHealthController.Kill raises DiedEvent, which runs the player's death handling and
    /// BaseLocalGame.InitiateGameStopping (death panel, Stop(Killed, 5 s)), as any death does.
    /// MIA: Stop(MissingInAction), the call the raid timer makes when it runs out.
    /// Takes the place of ReadyController: the save is used up before the raid ends.
    /// </summary>
    public sealed class ResolveController : MonoBehaviour
    {
        public ResolveController(IntPtr ptr) : base(ptr) { }

        internal static void Attach(GameWorld world)
        {
            if (world != null && world.GetComponent<ResolveController>() == null)
            {
                world.gameObject.AddComponent<ResolveController>();
            }
        }

        public void Start()
        {
            ResumeSession.Phase = ResumePhase.Resolving;
            StartCoroutine(Run().ToIl2Cpp());
        }

        private IEnumerator Run()
        {
            // One frame, so this isn't issued from inside the game's start. The screen stays black throughout
            // (ResolveBlackout); the raid is never shown.
            yield return null;
            End();
            Destroy(this);
        }

        private static void End()
        {
            var outcome = ResumeSession.Outcome;
            var game = Singleton<AbstractGame>.Instance?.TryCast<BaseLocalGame<EftGamePlayerOwner>>();
            var player = Singleton<GameWorld>.Instance?.MainPlayer;
            if (game == null || player == null || outcome == null)
            {
                Plugin.Log.LogError($"Can't end the saved raid: game {game != null}, player {player != null}, outcome {outcome}. The save is kept.");
                // Not left black with no way out: show the raid; the player can Leave from the menu.
                ResumeSession.Reset();
                MonoBehaviourSingleton<PreloaderUI>.Instance?.FadeBlackScreen(0.5f, -0.3f);
                return;
            }

            // First, as on Ready: the save is used up whatever happens next.
            try
            {
                var retired = SnapshotFile.Retire(ResumeSession.SavePath, DateTime.UtcNow);
                Plugin.Log.LogInfo($"Save used up ({outcome}) and moved to {retired}.");
                Plugin.Log.LogInfo(LockClient.Unlock() ? "Profile unlocked on the server." : "The server didn't confirm the unlock; it unlocks at raid end.");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Using up the save failed: " + e);
            }

            // playTime and the death panel's time count from SessionStartTime: include the time played before.
            var clock = ResumeSession.State?.Clock;
            if (clock != null)
            {
                game.SessionStartTime = (DateTimeExtensions.Now.ToManaged() - TimeSpan.FromSeconds(clock.PastSeconds)).ToIl2Cpp();
            }

            var map = ResumeSession.Manifest?.Map;
            ResumeSession.GoLive();
            Plugin.Log.LogInfo($"Ending the saved raid on {map} as {outcome}.");
            if (outcome == ExitStatus.Killed)
            {
                player.ActiveHealthController.Kill(EDamageType.Undefined);
            }
            else
            {
                game.Stop(player.ProfileId, ExitStatus.MissingInAction, null, 0f);
            }
        }
    }
}
