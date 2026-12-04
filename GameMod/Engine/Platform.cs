using HarmonyLib;
using Overload;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(Platform), "DeleteUserData")]
    internal class ExtendedConfig_Platform_DeleteUserData
    {
        static void Postfix(string filename)
        {
            ExtendedConfig.DeleteWithUserData(filename);
        }
    }
}
