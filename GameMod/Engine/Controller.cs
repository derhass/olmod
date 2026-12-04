using HarmonyLib;
using Joystick = Rewired.Joystick;
using Overload;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(Overload.Controller), MethodType.Constructor, new [] { typeof(Joystick) }

)]
    class ControllerNameRemapper_ControllerCtorRenamePatch {
        private static void Postfix(Overload.Controller __instance) {
            ControllerNameRemapper.ApplyRename(__instance);
        }
    }

    [HarmonyPatch(typeof(Controller), "GetAxis")]
    class JoystickCurveEditor_OverloadController_GetAxis
    {
        static bool Prefix(ref float __result, Controller __instance, int controller_num, int control_num)
        {
            return JoystickCurveEditor.ApplyCurve(ref __result, __instance, controller_num, control_num);
        }
    }
}
