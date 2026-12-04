using HarmonyLib;
using Overload;
using UnityEngine;

namespace GameMod
{
    class DisableProfanityFilter
    {
        /// <summary>
        /// Author: luponix
        /// Created: 2022-03-07
        /// Removes the effects of the Profanity filter by returning the string immediatly
        /// and shifts the responsibility to the clients
        /// </summary>

        public static bool profanity_filter = false;

        internal static bool SkipProfanityFilter(string s, ref string __result)
        {
            if (GameplayManager.IsDedicatedServer() | !profanity_filter)
            {
                __result = s;
                return false;
            }
            return true;
        }

        internal static void FilterChatMessage(ref string msg)
        {
            msg = StringParse.ProfanityFilter(msg);
        }
    }
}
