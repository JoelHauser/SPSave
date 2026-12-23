using System.Reflection;
using Comfort.Common;
using EFT;
using EFT.Weather;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace SPSave.Game
{
    /// <summary>Attaches the capture controller once per raid. Not the hideout: it has a GameWorld but no IBotGame.</summary>
    internal sealed class RaidStartPatch : SavePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(GameWorld), nameof(GameWorld.OnGameStarted));

        [PatchPostfix]
        private static void Postfix(GameWorld __instance)
        {
            if (!Singleton<IBotGame>.Instantiated)
            {
                return;
            }
            try
            {
                CaptureController.Attach(__instance);
            }
            catch (System.Exception e)
            {
                Plugin.Log.LogError("Attaching to the raid failed; it can't be saved: " + e);
            }
        }
    }

    /// <summary>
    /// Keeps the weather nodes the raid runs on. WeatherController builds its curve from them and does not keep the
    /// array, so this is the one piece of state recorded during play: a reference copy, once or twice per raid
    /// (BaseLocalGame.InitWeather, then the backend's weather). Nothing runs per frame. 1.3.5 has two controllers: the
    /// usual one (WeatherControllerMono) and WeatherControllerRs.
    /// </summary>
    internal sealed class WeatherNodesPatch : SavePatch
    {
        internal static Il2CppReferenceArray<WeatherNode> Last;

        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(WeatherControllerMono), nameof(WeatherControllerMono.SetWeatherNodes));

        [PatchPostfix]
        private static void Postfix(Il2CppReferenceArray<WeatherNode> nodes)
        {
            Last = nodes;
        }
    }

    internal sealed class WeatherNodesRsPatch : SavePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(WeatherControllerRs), nameof(WeatherControllerRs.SetWeatherNodes));

        [PatchPostfix]
        private static void Postfix(Il2CppReferenceArray<WeatherNode> nodes)
        {
            WeatherNodesPatch.Last = nodes;
        }
    }
}
