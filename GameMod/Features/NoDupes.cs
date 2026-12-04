using Overload;

namespace GameMod {
    /// <summary>
    /// Prevents stock items from being picked up by multiple pilots in the same frame.
    /// </summary>
    static class MPNoDupes {
        public static bool IsItemStillAvailable(Item __instance) {
            return __instance.m_type != ItemType.NONE;
        }

        public static void SetItemTypeToNoneAndDestroy(Item item) {
            item.m_type = ItemType.NONE;
            UnityEngine.Object.Destroy(item.c_go);
        }
    }
}
