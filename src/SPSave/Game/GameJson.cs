using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using EFT;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Newtonsoft.Json;

namespace SPSave.Game
{
    /// <summary>
    /// The game's own JSON for the game's own types: what its ToJson and ParseJsonTo do (JsonConvert with
    /// EftJsonConverters.Converters), through the overloads that take a type, because generic calls into the IL2CPP
    /// Newtonsoft can fail at run time. Arrays go entry by entry, so no array type has to exist for them natively.
    /// </summary>
    internal static class GameJson
    {
        internal static string Write(Il2CppObjectBase value)
        {
            return JsonConvert.SerializeObject(value.Cast<Il2CppSystem.Object>(), EftJsonConverters.Converters);
        }

        internal static T Read<T>(string json) where T : Il2CppObjectBase
        {
            return JsonConvert.DeserializeObject(json, Il2CppType.Of<T>(), EftJsonConverters.Converters)?.TryCast<T>();
        }

        internal static byte[] WriteArray<T>(IReadOnlyList<T> values) where T : Il2CppObjectBase
        {
            var text = new StringBuilder("[");
            for (var i = 0; i < values.Count; i++)
            {
                if (i > 0)
                {
                    text.Append(',');
                }
                text.Append(Write(values[i]));
            }
            return Encoding.UTF8.GetBytes(text.Append(']').ToString());
        }

        /// <summary>The entries of a JSON array as text, for reading them one at a time. No game types: any thread.</summary>
        internal static List<string> Split(byte[] utf8)
        {
            using var document = JsonDocument.Parse(utf8);
            var entries = new List<string>(document.RootElement.GetArrayLength());
            foreach (var entry in document.RootElement.EnumerateArray())
            {
                entries.Add(entry.GetRawText());
            }
            return entries;
        }

        internal static List<T> ReadArray<T>(byte[] utf8) where T : Il2CppObjectBase
        {
            var values = new List<T>();
            foreach (var entry in Split(utf8))
            {
                values.Add(Read<T>(entry));
            }
            return values;
        }
    }
}
