using System.Collections.Generic;
using EFT;
using EFT.InventoryLogic;
using Il2CppInterop.Runtime.InteropTypes;
using SPTushonka.Reflection.Il2Cpp;

namespace SPSave.Game
{
    internal static class Il2CppHelpers
    {
        /// <summary>The same game object: two managed wrappers can stand for one, so references don't tell.</summary>
        internal static bool Same(Il2CppObjectBase a, Il2CppObjectBase b)
        {
            return a != null && b != null && a.Pointer == b.Pointer;
        }

        /// <summary>The item and everything inside it.</summary>
        internal static List<Item> WithContents(Item root)
        {
            if (root == null)
            {
                return new List<Item>();
            }
            var collection = root.TryCast<ContainerCollection>();
            return collection == null ? new List<Item> { root } : ItemExtensions.GetAllItemsFromCollection(collection).ToManagedList();
        }

        /// <summary>Everything on a profile's player.</summary>
        internal static List<Item> PlayerItems(Profile profile)
        {
            return profile?.Inventory == null ? new List<Item>() : profile.Inventory.GetPlayerItems(EPlayerItems.All).ToManagedList();
        }

    }
}
