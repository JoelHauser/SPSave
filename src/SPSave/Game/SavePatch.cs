using System;
using System.Collections.Generic;
using SPTushonka.Reflection.Patching;

namespace SPSave.Game
{
    /// <summary>
    /// Every SPSave patch: SPT's ModulePatch under SPSave's own Harmony id. One that fails to apply is logged and
    /// counted; Plugin then refuses to save (a raid saved without the resume hooks couldn't be brought back).
    /// </summary>
    internal abstract class SavePatch : ModulePatch
    {
        private static readonly List<SavePatch> Active = new List<SavePatch>();

        /// <summary>Patches that didn't apply, by name.</summary>
        internal static readonly List<string> Failed = new List<string>();

        protected SavePatch() : base(Plugin.Guid) { }

        internal void TryEnable()
        {
            try
            {
                Enable();
                Active.Add(this);
            }
            catch (Exception e)
            {
                Failed.Add(GetType().Name);
                Plugin.Log.LogError($"Patch {GetType().Name} failed: {e.InnerException?.Message ?? e.Message}");
            }
        }

        internal static void DisableAll()
        {
            for (var i = Active.Count - 1; i >= 0; i--)
            {
                try
                {
                    Active[i].Disable();
                }
                catch (Exception e)
                {
                    Plugin.Log.LogWarning($"Patch {Active[i].GetType().Name} couldn't be taken off: {e.Message}");
                }
            }
            Active.Clear();
            Failed.Clear();
        }
    }
}
