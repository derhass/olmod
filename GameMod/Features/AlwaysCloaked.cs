using System;
using HarmonyLib;
using Overload;

namespace GameMod {
    public class MPAlwaysCloaked {
        public static bool mms_always_cloaked { get; set; }

        public static string GetMMSAlwaysCloaked()
        {
            return MenuManager.GetToggleSetting(Convert.ToInt32(mms_always_cloaked));
        }

        public static bool Enabled { get; set; } = false;

        /// <summary>
        /// Make ships cloaked on spawn when mod enabled.
        /// </summary>
        internal static void OnPlayerUpdate(Player __instance) {
            if (GameplayManager.IsMultiplayer && NetworkManager.IsServer() && NetworkMatch.m_match_state == MatchState.PLAYING && MPAlwaysCloaked.Enabled && __instance != null && !__instance.Networkm_cloaked) {
                __instance.Networkm_cloaked = true;
                __instance.CallRpcActivateCloak(float.MaxValue);
                __instance.CallTargetAddHUDMessage(__instance.connectionToClient, Loc.LSN("EVERYONE IS ALWAYS CLOAKED!"), -1, true);
            }
        }

        /// <summary>
        /// Disallow cloak from spawning when mod enabled.
        /// </summary>
        internal static void OnRandomAllowedSuperSpawn() {
            if (MPAlwaysCloaked.Enabled) {
                for (int index = 0; index < RobotManager.m_multiplayer_spawnable_supers.Count; index++) {
                    var super = RobotManager.m_multiplayer_spawnable_supers[index];
                    if (super.type == (int)SuperType.CLOAK) {
                        super.percent = 0;
                        RobotManager.m_multiplayer_spawnable_supers[index] = super;
                    }
                }
            }
        }
    }
}
