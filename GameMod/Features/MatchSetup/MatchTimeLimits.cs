using HarmonyLib;
using Overload;

namespace GameMod
{
    class MPMatchTimeLimits
    {
        public static int mms_match_time_limit = 60;

        public static int MatchTimeLimit = 600;

        internal static bool FormatTimeLimit(ref string __result)
        {
            if (MPMatchTimeLimits.mms_match_time_limit == 0)
            {
                __result = "NONE";
            }
            else
            {
                __result = (MPMatchTimeLimits.mms_match_time_limit / 60).ToString() + " MINUTE" + ((MPMatchTimeLimits.mms_match_time_limit > 60) ? "S" : "");
            }
            return false;
        }
    }

}
