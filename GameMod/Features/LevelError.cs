using HarmonyLib;
using Overload;
using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GameMod
{
    static class LevelError
    {
        public static bool loadError = false;

        static void UserLevelError()
        {
            if (Server.IsActive())
                loadError = true;
        }

        // Hook call to UserLevelError() after the call to UnityEngine.Debug.LogErrorFormat("USERLEVEL ERROR: {0}", new object[] { ex.Message })
        internal static IEnumerable<CodeInstruction> TranspileUserLevelLoaderAwake(IEnumerable<CodeInstruction> codes)
        {
            int state = 0;
            foreach (var code in codes)
            {
                if (code.opcode == OpCodes.Ldstr && (string)code.operand == "USERLEVEL ERROR: {0}")
                    state = 1;

                if (state == 1 && code.opcode == OpCodes.Ldarg_0)
                {
                    state = 2;
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(LevelError), "UserLevelError"));
                }

                yield return code;
            }
        }

        internal static bool KillMatchOnLoadError()
        {
            if (Server.IsActive() && loadError)
            {
                // End match, disconnect clients and do minor server cleanup
                loadError = false;
                Debug.LogError("[Levels] server error loading the map, killing the match");
                AccessTools.Method(typeof(NetworkMatch), "NetSystemNotifyMatchOver").Invoke(null, null);
                NetworkMatch.ExitMatchToMainMenu();
                GameManager.m_player_ship = PlayerShip.Instantiate();
                GameManager.m_local_player = GameManager.m_player_ship.c_player;
                AccessTools.Field(typeof(GameplayManager), "m_level_is_loaded").SetValue(null, true);
                AccessTools.Field(typeof(GameplayManager), "m_async_operation").SetValue(null, SceneManager.LoadSceneAsync(String.Empty));
                return false;
            }

            return true;
        }
    }
}
