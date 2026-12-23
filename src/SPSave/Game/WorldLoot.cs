using System;
using System.Collections.Generic;
using System.Linq;
using JsonType;

namespace SPSave.Game
{
    /// <summary>
    /// The world's loot in a save. Written as JSON through the game's LootItemSerializer, the format the SPT server
    /// sends raid loot in: flat items that name their container (FlatItem.slotId), rebuilt with
    /// ItemFactory.FlatItemsToTree. It deserializes records with a customization as JsonCorpse, so one list holds both.
    ///
    /// Not the binary ItemDescriptor format: that stores a grid by its index in the item's container list
    /// (GridDescriptor.GridNumber), and an item whose live instance has containers its template lacks (a rig on a
    /// corpse had two on 4.1) lands in the wrong grid on read-back and is lost.
    /// </summary>
    internal static class WorldLoot
    {
        public const string JsonSection = "world.loot.json";

        /// <summary>Builds the loot's items: main thread only.</summary>
        public static List<JsonLootItem> Read(Dictionary<string, byte[]> sections)
        {
            if (!sections.TryGetValue(JsonSection, out var json))
            {
                throw new InvalidOperationException("Save has no world loot.");
            }
            return GameJson.ReadArray<JsonLootItem>(json).Where(entry => entry != null).ToList();
        }

        /// <summary>The list as the game takes it (LocationSettings.Location.Loot).</summary>
        public static LootData ToLootData(List<JsonLootItem> entries)
        {
            var loot = new LootData();
            foreach (var entry in entries)
            {
                loot.Add(entry);
            }
            return loot;
        }

        public static bool Has(Dictionary<string, byte[]> sections)
        {
            return sections.ContainsKey(JsonSection);
        }
    }
}
