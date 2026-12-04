using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using System.Text;
using HarmonyLib;
using Overload;
using UnityEngine;
using UnityEngine.Networking;

namespace GameMod
{
    class MPSuddenDeath
    {
        public static bool SuddenDeathMenuEnabled = false;
        public static bool SuddenDeathMatchEnabled = false;
        public static bool InOvertime = false;

        public static int GetTimer()
        {
            if (NetworkMatch.m_match_time_limit_seconds == int.MaxValue || !SuddenDeathMatchEnabled)
            {
                return NetworkMatch.m_match_time_remaining;
            }

            return Math.Abs(NetworkMatch.m_match_time_limit_seconds - (int)NetworkMatch.m_match_elapsed_seconds);
        }

        internal static void AfterInitBeforeEachMatch()
        {
            MPSuddenDeath.InOvertime = false;
        }

        internal static bool BeforeMaybeEndTimer()
        {
            if (
                NetworkMatch.m_match_elapsed_seconds > NetworkMatch.m_match_time_limit_seconds
                && (NetworkMatch.GetMode() == MatchMode.MONSTERBALL || NetworkMatch.GetMode() == CTF.MatchModeCTF)
                && MPSuddenDeath.SuddenDeathMatchEnabled
                && NetworkMatch.m_team_scores[(int)MpTeam.TEAM0] == NetworkMatch.m_team_scores[(int)MpTeam.TEAM1]
            )
            {
                if (!MPSuddenDeath.InOvertime)
                {
                    Debug.Log("[Match] sudden death");
                    MPSuddenDeath.InOvertime = true;
                    MPHUDMessage.SendToAll("Sudden Death!");

                }
                return false;
            }

            return true;
        }
    }

    public class SuddenDeathCustomMsg
    {
        public const short MsgSuddenDeath = 126;
    }

    public class SuddenDeathMessage : MessageBase
    {
        public override void Serialize(NetworkWriter writer)
        {
            writer.Write(m_message);
        }
        public override void Deserialize(NetworkReader reader)
        {
            m_message = reader.ReadString();
        }

        public string m_message;
    }

    

}
