using System;
using System.Collections;
using System.Reflection;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Il2Cpp;
using SPTushonka.Reflection.Patching;
using UnityEngine;
using UnityEngine.Events;

namespace SPSave.Game
{
    /// <summary>
    /// SAVE &amp; QUIT in the in-raid pause menu (Escape). The in-raid menu is MenuScreen in its minimized layout
    /// (RaidMainMenuScreenController → ShowInRaid → ChangeScreenInGameStatus(true)), which shows only the stock LEAVE
    /// (_disconnectButton) and the hide button. The new button is a clone of LEAVE, so its font, frame, hover and
    /// sound are the game's own (Joel: every piece of UI must look like stock EFT); only its label is ours.
    /// DefaultUIButton.OnClick is a per-instance event that Unity doesn't serialize, so the clone gets none of LEAVE's
    /// listeners.
    /// </summary>
    internal sealed class PauseMenuButtonPatch : SavePatch
    {
        private const string ObjectName = "SPSaveSaveAndQuit";
        private const string Label = "Save & quit";

        private static GameObject _button;

        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(MenuScreen), nameof(MenuScreen.ChangeScreenInGameStatus));

        [PatchPostfix]
        private static void Postfix(MenuScreen __instance, bool minimized)
        {
            try
            {
                var show = minimized && CaptureController.Current != null && !CaptureController.Quitting && !CaptureController.ScavRaid &&
                           CaptureController.RaidRunning &&
                           ResumeSession.Phase != ResumePhase.Finishing && ResumeSession.Phase != ResumePhase.Resolving;
                var button = Find(__instance, create: show);
                if (button != null)
                {
                    button.gameObject.SetActive(show);
                    Arrange(__instance, button, show);
                }
                // A resume not yet finished (the loading fade): LEAVE would end it as Left through GameEnd and send the
                // saved profile to the server (local/end), although the save isn't used up yet (DESIGN.md). It is
                // only the length of the fade; closing the game then keeps the save and the lock.
                if (minimized && ResumeSession.Phase == ResumePhase.Finishing && __instance._disconnectButton != null)
                {
                    __instance._disconnectButton.gameObject.SetActive(false);
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Pause menu button failed: " + e);
            }
        }

        /// <summary>Hot reload: takes the button away and puts RESUME back.</summary>
        internal static void Remove()
        {
            if (_button == null)
            {
                return;
            }
            var keeper = _button.GetComponent<PauseMenuLayout>();
            var button = _button.GetComponent<DefaultUIButton>();
            if (keeper != null && keeper.Screen != null && button != null)
            {
                Arrange(keeper.Screen, button, show: false);
            }
            UnityEngine.Object.Destroy(_button);
            _button = null;
        }

        /// <summary>
        /// The pause menu's parent doesn't stack its children (0.8.0's clone landed exactly on LEAVE), and LEAVE sits
        /// at the top of the screen, so SAVE &amp; QUIT goes one stock step below LEAVE, where RESUME
        /// (_hideScreenButton) was, and RESUME moves down by that same step. The step is the game's own LEAVE→RESUME
        /// distance, so the column keeps the stock spacing. LEAVE stays where it was.
        /// The buttons share MenuScreen as parent, so the arithmetic is in its local space (canvas units), and
        /// RESUME's home is its own anchoredPosition. 1.0.1 kept world positions, which go stale when the screen size
        /// changes (2026-11-10).
        /// </summary>
        internal static void Arrange(MenuScreen screen, DefaultUIButton button, bool show)
        {
            var resume = Rect(screen._hideScreenButton);
            var layout = button.GetComponent<PauseMenuLayout>();
            if (resume == null || layout == null)
            {
                return;
            }
            if (!show)
            {
                resume.anchoredPosition = layout.ResumeHome;
                return;
            }
            Targets(screen, layout, resume, out var saveQuit, out var resumeAt);
            button.transform.localPosition = saveQuit;
            resume.localPosition = resumeAt;
        }

        internal static RectTransform Rect(Component c)
        {
            return c != null ? c.transform.TryCast<RectTransform>() : null;
        }

        /// <summary>One column under LEAVE, evenly spaced, in the parent's local space.</summary>
        internal static void Targets(MenuScreen screen, PauseMenuLayout layout, RectTransform resume, out Vector3 saveQuit, out Vector3 resumeAt)
        {
            var leave = screen._disconnectButton.transform.localPosition;
            // RESUME's local position at home: an anchoredPosition shift moves localPosition by the same amount.
            var shift = layout.ResumeHome - resume.anchoredPosition;
            var home = resume.localPosition;
            home.x += shift.x;
            home.y += shift.y;
            var step = home - leave;
            saveQuit = leave + step;
            resumeAt = saveQuit + step;
        }

        private static void LogLayout(DefaultUIButton leave, DefaultUIButton resume)
        {
            static string Describe(Component c)
            {
                if (c == null)
                {
                    return "none";
                }
                var rect = Rect(c);
                var parent = c.transform.parent;
                var group = parent != null ? parent.GetComponent<UnityEngine.UI.LayoutGroup>() : null;
                return c.name + " under " + (parent != null ? parent.name : "-") +
                       (group != null ? " (layout group)" : " (no layout group)") +
                       " at " + c.transform.localPosition.ToString() + (rect != null ? " size " + rect.rect.size.ToString() : "");
            }
            Plugin.Log.LogInfo("Pause menu layout: LEAVE " + Describe(leave) + "; RESUME " + Describe(resume));
        }

        private static DefaultUIButton Find(MenuScreen screen, bool create)
        {
            var leave = screen._disconnectButton;
            if (leave == null)
            {
                return null;
            }
            var parent = leave.transform.parent;
            var existing = parent.Find(ObjectName);
            if (existing != null)
            {
                return existing.GetComponent<DefaultUIButton>();
            }
            var resume = screen._hideScreenButton;
            if (!create || Rect(resume) == null)
            {
                return null;
            }
            var clone = UnityEngine.Object.Instantiate(leave.gameObject, parent);
            _button = clone;
            clone.name = ObjectName;
            clone.transform.SetSiblingIndex(leave.transform.GetSiblingIndex() + 1);
            var layout = clone.AddComponent<PauseMenuLayout>();
            layout.ResumeHome = Rect(resume).anchoredPosition;
            layout.Screen = screen;
            LogLayout(leave, resume);
            var button = clone.GetComponent<DefaultUIButton>();
            button.SetRawText(Label, leave.HeaderSize);
            button.OnClick.AddListener((UnityAction)(Action)(() => CaptureController.Current?.RequestFromMenu()));
            Plugin.Log.LogInfo("Added SAVE & QUIT to the pause menu.");
            return button;
        }
    }

    /// <summary>
    /// On the SAVE &amp; QUIT clone: RESUME's stock place, and a check each time the menu opens, a frame later and again
    /// after 0.3 s, that RESUME is where Arrange put it (another mod may lay the menu out too). Puts it back if not and
    /// logs what it found. Runs only while the pause menu opens.
    /// </summary>
    public sealed class PauseMenuLayout : MonoBehaviour
    {
        /// <summary>RESUME's stock anchoredPosition, so moving it never accumulates. Unlike a world position it holds
        /// when the screen size changes.</summary>
        internal Vector2 ResumeHome;
        internal MenuScreen Screen;
        private bool _reported;

        public PauseMenuLayout(IntPtr ptr) : base(ptr) { }

        public void OnEnable()
        {
            if (Screen != null)
            {
                StartCoroutine(Check().ToIl2Cpp());
            }
        }

        private IEnumerator Check()
        {
            yield return null;
            Verify("a frame after opening");
            yield return new WaitForSecondsRealtime(0.3f);
            Verify("0.3 s after opening");
        }

        private void Verify(string when)
        {
            var resume = Screen != null ? PauseMenuButtonPatch.Rect(Screen._hideScreenButton) : null;
            var button = GetComponent<DefaultUIButton>();
            if (resume == null || button == null || !gameObject.activeInHierarchy)
            {
                return;
            }
            PauseMenuButtonPatch.Targets(Screen, this, resume, out var saveQuit, out var resumeAt);
            if ((resume.localPosition - resumeAt).sqrMagnitude < 1f && (transform.localPosition - saveQuit).sqrMagnitude < 1f)
            {
                return;
            }
            if (!_reported)
            {
                _reported = true;
                Plugin.Log.LogWarning($"Pause menu: something moved the buttons ({when}): RESUME at {resume.localPosition.ToString()} " +
                                      $"(expected {resumeAt.ToString()}), SAVE & QUIT at {transform.localPosition.ToString()} (expected {saveQuit.ToString()}). Put back.");
            }
            PauseMenuButtonPatch.Arrange(Screen, button, show: true);
        }
    }
}
