using System;
using System.Text;
using EFT;

namespace SPSave.Game
{
    /// <summary>
    /// Profiles in a save. Written as JSON (GameJson, as ProfileDescriptor.ToJson does), the form SPT sends the server at
    /// every raid end: InventoryDescriptor.OnJSONSerializing flattens the inventory into FlatItem[] that name their
    /// container, and ToInventory rebuilds it with ItemFactory.FlatItemsToTree.
    ///
    /// Not the binary form (WriteEFTProfileDescriptor): it carries the inventory as an ItemDescriptor tree whose grids
    /// are found by index, and ToInventory prefers that tree when present. On 4.1 a rig had one container its template
    /// lacks, so on rebuild every grid's contents moved down one and the first grid's fell out.
    /// </summary>
    internal static class ProfileCodec
    {
        public const string JsonSuffix = ".json";

        public static byte[] Write(ProfileDescriptor descriptor)
        {
            return Encoding.UTF8.GetBytes(GameJson.Write(descriptor));
        }

        public static ProfileDescriptor Read(string sectionName, byte[] bytes)
        {
            return GameJson.Read<ProfileDescriptor>(Encoding.UTF8.GetString(bytes))
                   ?? throw new InvalidOperationException($"{sectionName} is empty.");
        }

        public static bool IsProfileSection(string name)
        {
            return name.StartsWith(RaidCapture.PlayerSection, StringComparison.Ordinal)
                   || name.StartsWith(RaidCapture.BotSectionPrefix, StringComparison.Ordinal);
        }
    }
}
