using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SPSave.Core
{
    /// <summary>
    /// SPSave's own JSON (manifest, raid state, server calls). System.Text.Json, not the game's Newtonsoft: that is an
    /// IL2CPP copy which can't see plugin classes. Fields are included because the state classes are plain fields;
    /// NaN and infinity are allowed so one odd float in a raid can't fail a save.
    /// </summary>
    public static class SaveJson
    {
        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
        {
            IncludeFields = true,
            WriteIndented = true,
            NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals
        };

        public static byte[] Write<T>(T value) => JsonSerializer.SerializeToUtf8Bytes(value, Options);

        public static T Read<T>(byte[] utf8) => JsonSerializer.Deserialize<T>(utf8, Options);

        public static string WriteText<T>(T value) => Encoding.UTF8.GetString(Write(value));

        public static T ReadText<T>(string text) => JsonSerializer.Deserialize<T>(text, Options);
    }
}
