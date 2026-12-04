using System.Reflection;
using HarmonyLib;
using Overload;

namespace GameMod.Hooks
{
    [HarmonyPatch()]
    class CustomLevelMaterials
    {
        static MethodInfo TargetMethod()
        {
            return CustomLevelResources.CustomLevelMaterialsTargetMethod();
        }

        static void Postfix(string name, ref string __result)
        {
            CustomLevelResources.CustomLevelMaterialsPostfix(name, ref __result);
        }
    }

    [HarmonyPatch()]
    class CustomLevelPrefabs
    {
        static MethodInfo TargetMethod()
        {
            return CustomLevelResources.CustomLevelPrefabsTargetMethod();
        }

        static void Postfix(string name, ref string __result)
        {
            CustomLevelResources.CustomLevelPrefabsPostfix(name, ref __result);
        }
    }
}
