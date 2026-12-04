using HarmonyLib;
using Overload;
using UnityEngine;
using UnityEngine.Networking;

namespace GameMod {

    static class MPIPLogging {
        internal static void LogPlayerConnected(NetworkMessage msg) {
            if (Overload.NetworkManager.IsServer()) {
                if (NetworkMatch.m_players.ContainsKey(msg.conn.connectionId)) {
                    var player = NetworkMatch.m_players[msg.conn.connectionId];
                    Debug.Log($"[Server] player connected: {player.m_name} from {msg.conn.address}");
                }
            }
        }
    }
}
