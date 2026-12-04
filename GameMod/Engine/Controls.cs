using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using System.Reflection;
using HarmonyLib;
using Overload;
using UnityEngine.Networking;
using UnityEngine;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(Controls), "InitControl")]
    internal class ControlsExt_Controls_InitControl
    {
        static void Prefix()
        {
            ControlsExt.AllocateInputArrays();
        }
    }

    [HarmonyPatch]
    internal class ControlsExt_PatchArraySizes
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            return ControlsExt.ArraySizeTargetMethods();
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return ControlsExt.TranspileArraySizes(codes);
        }
    }

    [HarmonyPatch(typeof(Controls), "ClearMatchingControls")]
    internal class ControlsExt_Controls_ClearMatchingControls
    {
        static bool Prefix(int mask, RWInput rwi)
        {
            return ControlsExt.ClearMatchingControls(mask, rwi);
        }
    }

    [HarmonyPatch(typeof(Controls), "SetInputJoystick")]
    internal class ControlsExt_Controls_SetInputJoystick
    {
        static bool Prefix(int idx, bool alt, RWInput rwi)
        {
            return ControlsExt.SetInputJoystick(idx, alt, rwi);
        }
    }

    [HarmonyPatch(typeof(Controls), "OnControllerConnected")]
    internal class ExtendedConfig_Controls_OnControllerConnected
    {
        static void Postfix()
        {
            ExtendedConfig.ReselectPilotOnControllerConnected();
        }
    }

    [HarmonyPatch(typeof(Controls), "SaveControlData")]
    class Controllers_Controls_SaveControlData
    {
        static void Postfix(string filename)
        {
            Controllers.WriteModControlData(filename);
        }
    }

    [HarmonyPatch(typeof(Controls), "SaveControlData")]
    internal class ExtendedConfig_Controls_SaveControlData
    {
        public static void Postfix()
        {
            ExtendedConfig.SaveAfterControlDataSave();
        }
    }

    [HarmonyPatch(typeof(Controls), "OnControllerConnected")]
    class Controllers_Controls_OnControllerConnected
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return Controllers.InsertConnectHelpers(codes);
        }
    }

    [HarmonyPatch(typeof(Controls), "ReadControlData")]
    internal class ReadControlData
    {
        private static void Postfix()
        {
            MPAnticheat.UnbindJoystick8Buttons();
        }
    }

    [HarmonyPatch(typeof(Controls), "UpdateKey")]
    class MPInstareap_Controls_UpdateKey
    {
        static bool Prefix(CCInput cc_type)
        {
            return MPInstareap.ControlsUpdateKeyPrefix(cc_type);
        }
    }

    [HarmonyPatch(typeof(Controls), "UpdateKey")]
    class MPObserverControlsUpdateKey
    {
        static bool Prefix(CCInput cc_type)
        {
            return MPObserver.BeforeUpdateKey(cc_type);
        }

        static void Postfix(CCInput cc_type)
        {
            MPObserver.AfterUpdateKey(cc_type);
        }
    }

    [HarmonyPatch(typeof(Controls), "UpdateDevice")]
    class Controls_UpdateDevice
    {
        static bool Prepare()
        {
            return MenuDriver.Enabled;
        }

        static void Postfix()
        {
            MenuDriver.InjectPress();
        }
    }
}
