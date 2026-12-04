using System.Collections.Generic;
using System;
using HarmonyLib;
using Overload;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(PilotManager), "Save")]
    class PilotSave
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> cs)
        {
            return TimeCheatDetector.TranspilePilotSave(cs);
        }
    }

    [HarmonyPriority(Priority.Last)]
    [HarmonyPatch(typeof(PilotManager), "Select", new Type[] { typeof(string) }

)]
    internal class ExtendedConfig_PilotManager_Select
    {
        public static void Prefix(string name)
        {
            ExtendedConfig.LoadPilotExtendedConfig(name);
        }

        public static void Postfix()
        {
            ExtendedConfig.Section_JoystickCurve.ParseSectionData();
        }
    }

    [HarmonyPatch(typeof(PilotManager), "SavePreferences")]
    internal class ExtendedConfig_PilotManager_SavePreferences
    {
        public static void Postfix()
        {
            ExtendedConfig.SaveAfterPreferencesSave();
        }
    }

    [HarmonyPatch(typeof(PilotManager), "Create")]
    internal class ExtendedConfig_PilotManager_Create
    {
        public static void Prefix()
        {
            ExtendedConfig.SaveBeforePilotCreate();
        }

        public static void Postfix(string name, bool copy_prefs, bool copy_config)
        {
            ExtendedConfig.ResetAfterPilotCreate(name, copy_prefs, copy_config);
        }
    }

    [HarmonyPatch(typeof(PilotManager), "Initialize")]
    class MPSoundOcclusion_PilotManager_Initialize
    {
        static void Postfix()
        {
            MPSoundOcclusion.PatchCueManager();
        }
    }

    [HarmonyPatch(typeof(PilotManager), "Select", new Type[] { typeof(string) }

)]
    class Controllers_PilotManager_Select
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return Controllers.InsertReadControlData(codes);
        }
    }
}
