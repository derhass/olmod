using Overload;

namespace GameMod
{
    // fixes that when swapping to a different controller overload's menu code doesnt check,
    // wether the currently selected axis is out of bounds for the new controller which would otherwise result in a freeze
    class AxisCountFix
    {
        public static void MaybeAdjustAxisSelection(int controller)
        {
            if (Controls.m_controllers[controller].m_joystick.axisCount <= MenuManager.m_calibration_current_axis)
                MenuManager.m_calibration_current_axis = 0;
        }
    }
}