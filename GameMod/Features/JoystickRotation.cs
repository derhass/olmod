using HarmonyLib;
using System.Collections.Generic;
using Overload;
using System.Reflection.Emit;
using System.Reflection;
using UnityEngine;
using UnityEngine.Networking;
using System;

namespace GameMod
{
    /// <summary>
    ///  Goal:    allowing to access the same max speed and the same speed gain that max turn ramping on high provides
    ///           
    ///  Author:  luponix 
    ///  Created: 2021-07-22
    /// </summary>
    class JoystickRotationFix
    {

        public static bool alt_turn_ramp_mode = false;                                      // defines which behaviour the local player uses, gets loaded/saved through MPSetup.cs in .xprefsmod
        public static Dictionary<uint, int> client_settings = new Dictionary<uint, int>();  // used to store the turn ramp mode setting of the active players on the server
        public static bool server_support = true;                                           // indicates wether the current server supports the changed behaviour, has to be true outside of games to make the ui option accessible


        static PlayerShip _inst;

        internal static void RememberShip(PlayerShip __instance)
        {
            _inst = __instance;
        }

        public static float MaybeResetToInput(float original, float changed)
        {
            return MaybeChangeRotation() ? changed : original;
        }

        public static float MaybeScaleUpRotation()
        {
            return MaybeChangeRotation() ? PlayerShip.m_ramp_max[_inst.c_player.m_player_control_options.opt_joy_ramp] : 1f;
        }

        public static bool MaybeChangeRotation()
        {
            // (Server) if this is the server lookup the current players setting with _inst
            if (GameplayManager.IsDedicatedServer())
            {
                if (client_settings.ContainsKey(_inst.netId.Value))
                {
                    client_settings.TryGetValue(_inst.netId.Value, out int val);
                    return val == 1;
                }
                return false;
            }
            // (Client)
            return alt_turn_ramp_mode && server_support;
        }

        public class SetTurnRampModeMessage : MessageBase
        {
            public int mode;
            public uint netId;
            public override void Serialize(NetworkWriter writer)
            {
                writer.Write(mode);
                writer.Write(netId);
            }
            public override void Deserialize(NetworkReader reader)
            {
                mode = reader.ReadInt32();
                netId = reader.ReadUInt32();
            }
        }


        /// ///////////////////////////////////// SERVER ///////////////////////////////////// ///
        private static void OnSetJoystickRampMode(NetworkMessage rawMsg)
        {
            var msg = rawMsg.ReadMessage<SetTurnRampModeMessage>();
            if (client_settings.ContainsKey(msg.netId)) client_settings.Remove(msg.netId);
            client_settings.Add(msg.netId, msg.mode);
        }

        internal static void RegisterServerHandler()
        {
            if (GameplayManager.IsDedicatedServer())
            {
                NetworkServer.RegisterHandler(MessageTypes.MsgSetTurnRampMode, OnSetJoystickRampMode);
            }
        }

        internal static void ClearClientSettings()
        {
            client_settings.Clear();
        }


        /// ///////////////////////////////////// CLIENT ///////////////////////////////////// ///
        internal static void SendTurnRampModeToServer()
        {
            if (GameplayManager.IsDedicatedServer()) return;
            if (Client.GetClient() == null)
            {
                Debug.Log("[Controls] ramping: SendPlayerLoadoutToServer has no client");
                return;
            }
            Client.GetClient().Send(MessageTypes.MsgSetTurnRampMode,
                new SetTurnRampModeMessage
                {
                    mode = alt_turn_ramp_mode ? 1 : 0,
                    netId = GameManager.m_local_player.netId.Value
                });
        }

        internal static void ResetServerSupport()
        {
            server_support = true;
        }

        /// ///////////////////////////////////// CLIENT UI ///////////////////////////////////// ///
        internal static void ProcessTurnRampModeButtonPress()
        {
            alt_turn_ramp_mode = !alt_turn_ramp_mode;
            // also send the updated state to the server if the client is currently in a game
            if (GameplayManager.IsMultiplayerActive)
            {
                if (Client.GetClient() == null)
                {
                    Debug.Log("[Controls] ramping: ControlsOptionsUpdate has no client");
                    return;
                }
                Client.GetClient().Send(MessageTypes.MsgSetTurnRampMode, new SetTurnRampModeMessage { mode = alt_turn_ramp_mode ? 1 : 0, netId = GameManager.m_local_player.netId.Value });
            }
        }
    }
}


