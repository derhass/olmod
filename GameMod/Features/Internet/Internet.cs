using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Reflection.Emit;
using System.Text.RegularExpressions;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using Overload;
using UnityEngine;

namespace GameMod {
    class MPInternet
    {
        public static bool ServerEnabled;
        public static IPAddress ServerAddress;
        public static IPAddress FindPasswordAddress(string password, out string msg)
        {
            msg = null;
            var i = password.IndexOf('_'); // allow password suffix with '_'
            string name = i == -1 ? password : password.Substring(0, i);
            /* Allow a host name without any dots...
            if (!name.Contains('.'))
            {
                msg = "Invalid IP/server name";
                return null;
            }
            */
            if (new Regex(@"\d{1,3}([.]\d{1,3}){3}").IsMatch(name) &&
                IPAddress.TryParse(name, out IPAddress adr))
                return adr;
            try
            {
                var adrs = ResolveIPAddress(name);
                return adrs == null || adrs.Length == 0 ? null : adrs[0];
            }
            catch (SocketException ex)
            {
                msg = "Cannot find " + name + ": " + ex.Message;
            }
            catch (Exception ex)
            {
                msg = "Error looking up " + name + ": " + ex.Message;
            }
            return null;
        }
        public static IPAddress[] ResolveIPAddress(string name)
        {
            bool foundV4 = false;
            IPAddress[] addrs = Dns.GetHostAddresses(name); // async is better but would need moving bottom of NetworkMatch.SwitchToLobbyMenu to NetSystemDoTick
            // the game doesn't like IPv6,
            // so for now, try to find a V4 address if there is any
            // The caller of this function simply takes the first element of the array,
            // so we can sort the V4 to the first place if there is one
            if (addrs != null && addrs.Length > 0) {
                for(int i = 0; i< addrs.Length; i++) {
                    if (addrs[i].AddressFamily == AddressFamily.InterNetwork) {
                        // this is a IPv4
                        if (i > 0) {
                            // swap it to first place
                            IPAddress tmp = addrs[0];
                            addrs[0] = addrs[i];
                            addrs[i] = tmp;
                        }
                        foundV4=true;
                        Debug.LogFormat("[Internet] DNS: host {0} is IPv4 {1}",name,addrs[0].ToString());
                        break;
                    }
                }
                if (!foundV4) {
                    // TODO: anlayze what breaks in the V6 case, maybe we can make it work?
                    Debug.LogWarningFormat("[Internet] no IPv4 for {0}, the game might crash on V6 addresses", name);
                }
            } else {
                Debug.LogErrorFormat("[Internet] cannot resolve host name {0}", name);
            }
            return addrs;
        }
        public static string ClientModeName()
        {
            return Enabled ? "INTERNET MATCH" : "LAN MATCH";
        }
        public static void CheckInternetServer()
        {
            if (Core.GameMod.FindArg("-internet") && GameplayManager.IsDedicatedServer())
            {
                Enabled = ServerEnabled = true;
                ServerAddress = IPAddress.Any;
                Debug.Log("[Internet] internet server enabled");
            }
        }

        private static FieldInfo _InternetMatch_Enabled_Field = typeof(GameManager).Assembly.GetType("InternetMatch").GetField("Enabled", BindingFlags.Static | BindingFlags.Public);
        public static bool Enabled
        {
            get
            {
                return (bool)_InternetMatch_Enabled_Field.GetValue(null);
            }
            set
            {
                _InternetMatch_Enabled_Field.SetValue(null, value);
            }
        }

        private static PropertyInfo _MenuManager_mms_match_password_Property = typeof(MenuManager).GetProperty("mms_match_password", BindingFlags.Static | BindingFlags.Public);
        public static string MenuPassword
        {
            get
            {
                return (string)_MenuManager_mms_match_password_Property.GetValue(null, null);
            }
            set
            {
                _MenuManager_mms_match_password_Property.SetValue(null, value, null);
            }
        }

        private static FieldInfo _MenuManager__mms_ip_address_Field = typeof(MenuManager).GetField("_mms_ip_address", BindingFlags.Static | BindingFlags.Public);
        public static string MenuIPAddress
        {
            get
            {
                return (string)_MenuManager__mms_ip_address_Field.GetValue(null);
            }
            set
            {
                _MenuManager__mms_ip_address_Field.SetValue(null, value);
            }
        }

        //  create connection to server and use it for sending and receiving
        /*
        public static int ListenPortMod(int value)
        {
            if (!MPInternet.Enabled)
                return value;
            return 8001; // Exception if olproxy is running...
        }
        */

        private static FieldInfo _BroadcastState_m_receiveClient_Field = typeof(BroadcastState).GetField("m_receiveClient", BindingFlags.NonPublic | BindingFlags.Instance);
        internal static bool BindServerSocket(BroadcastState __instance) {
            if (!MPInternet.ServerEnabled)
                return true;

            var client = new UdpClient();
            var ep = new IPEndPoint(IPAddress.Any, 8001);

            try
            {
                client.Client.Bind(ep);
            }
            catch (Exception ex)
            {
                Debug.Log("[Internet] server setup failed " + ex.ToString());
                Application.Quit();
            }

            _BroadcastState_m_receiveClient_Field.SetValue(__instance, client);

            return false;
        }

        internal static bool SendToClientStates(byte[] buffer, int bufferSize, IDictionary ___m_clientStates, UdpClient ___m_receiveClient)
        {
            if (!MPInternet.ServerEnabled)
                return true;
            foreach (var key in ___m_clientStates.Keys)
            {
                var addr = key as IPEndPointProcessId;
                ___m_receiveClient.Send(buffer, bufferSize, addr.endPoint);
            }
            return false;
        }

        // -host support, allows multiple servers with same ip but different hostnames
        static string HostArg;

        internal static bool ReadHostArg()
        {
            return Core.GameMod.FindArgVal("-host", out HostArg);
        }

        internal static void IgnoreWrongHostMatches(List<DistributedMatchUp.Match> candidates, DistributedMatchUp.Match backfillSeedMatch)
        {
            if (HostArg == null || backfillSeedMatch != null)
                return;
            List<DistributedMatchUp.Match> delReqs = new List<DistributedMatchUp.Match>();
            foreach (var req in candidates)
                foreach (var player in JArray.Parse(req.matchData["mm_players"].stringValue))
                {
                    JObject attrs = (player as JObject)["PlayerAttributes"] as JObject;
                    if (!attrs.TryGetValue("password", out JToken passwordAttrToken) || passwordAttrToken == null)
                        continue;
                    var passwordAttr = passwordAttrToken as JObject;
                    var passwordAttrType = (string)passwordAttr["attributeType"];
                    if (passwordAttrType != "STRING" && passwordAttrType != "STRING_LIST")
                        continue;
                    string password = (string)(passwordAttrType == "STRING_LIST" ? ((JArray)passwordAttr["valueAttribute"])[0] : passwordAttr["valueAttribute"]);
                    if (password == "")
                        continue;
                    var i = password.IndexOf('_'); // allow password suffix with '_'
                    string name = i == -1 ? password : password.Substring(0, i);
                    if (!name.Equals(HostArg, StringComparison.InvariantCultureIgnoreCase))
                    {
                        Debug.LogFormat("[Internet] {0}: {1}: match with the wrong host ignored: {2}", DateTime.Now.ToString(), HostArg, name);
                        delReqs.Add(req);
                        break;
                    }
                }
            foreach (var req in delReqs)
                candidates.Remove(req);
        }

        // InternalSendPacket does not handle potential socket exceptions
        // these Exceptions occur if the peer sends an ICMP failure when the port is not open,
        // In case of such a socket error, we abort the connection attempt.
        // Note that in theory, since UDP is connection-less, we could just ignore
        // the exception and go on, and a later attempt may succeed. However, this
        // is useless, as the async receive callback will also get the exception
        // and will bail out, so we're never able to receive an answer
        internal static Exception AbortOnSocketException(Exception __exception) {
            if (__exception != null) {
                if (__exception.GetType() == typeof(SocketException)) {
                    if (MPInternet.Enabled) {
                        NetworkMatch.CreateGeneralUIPopup("ERROR connecting to server", __exception.Message, 5.0f);
                        NetworkMatch.ExitMatchToMainMenu();
                    }
                    return null;
                }
            }
            // forward all other exceptions
            return __exception;
        }

        // The receiveCallback delegate does not handle exceptions
        // These exceptions are catched _somewhere_ and do not end up
        // in the logfile, but the recieve callback dies when an
        // exception occurs. However, the main thread waits for
        // BrodcastState.m_readLoopExit == true to be set by
        // the receiveCallback, which won't happen in that case.
        // This patch ensures that this is done in the exception case.
        // The code is ultra-ugly due to all the reflection as it
        // involves two compiler-generated classes.
        private static FieldInfo _BroadcastState_m_readLoopExit = typeof(BroadcastState).GetField("m_readLoopExit", BindingFlags.NonPublic | BindingFlags.Instance);

        // helper function to find the types for the anon classes
        private static Type FindBroadcastStateType(string name)
        {
            foreach (var x in typeof(BroadcastState).GetNestedTypes(BindingFlags.NonPublic)) {
                if (x.Name.Contains(name)) {
                    return x;
                }
            }
            return null;
        }

        // the traget method for the harmony patch
        internal static MethodBase FindReceiveCallback()
        {
            var x = FindBroadcastStateType("c__AnonStorey1");
            if (x != null) {
                var m = AccessTools.Method(x, "<>m__0");
                if (m != null)
                    return m;
            }
            Debug.LogError("[Internet] BroadcastState receiveCallback: target method not found");
            return null;
        }

        // the actual patch
        internal static Exception SignalReadLoopExit(object __instance, Exception __exception) {
            if (__exception != null) {
                Debug.LogErrorFormat("[Internet] BroadcastState receiveCallback died, telling the main thread");
                try {
                    Type anon0 = FindBroadcastStateType("c__AnonStorey0");
                    Type anon1 = FindBroadcastStateType("c__AnonStorey1");
                    FieldInfo _f_ref_field = AccessTools.Field(anon1, "<>f__ref$0");
                    FieldInfo _this_field = AccessTools.Field(anon0, "$this");
                    object f_ref = _f_ref_field.GetValue(__instance);
                    BroadcastState bs = (BroadcastState)_this_field.GetValue(f_ref);
                   _BroadcastState_m_readLoopExit.SetValue(bs, true);
                } catch(Exception ex) {
                    Debug.LogErrorFormat("[Internet] cannot inform the main thread: {0}", ex.ToString());
                }
            }
            return null;
        }

        // helper function to find the types for the anon classes
        private static Type FindNetworkMatchType(string name)
        {
            foreach (var x in typeof(NetworkMatch).GetNestedTypes(BindingFlags.NonPublic)) {
                if (x.Name.Contains(name)) {
                    return x;
                }
            }
            return null;
        }

        // the traget method for the harmony patch
        internal static MethodBase FindMatchmakingPasswordCallback()
        {
            var x = FindNetworkMatchType("c__AnonStoreyF");
            if (x != null) {
                var m = AccessTools.Method(x, "<>m__1");
                if (m != null)
                    return m;
            }
            Debug.LogError("[Internet] TryLocalMatchmaking: target method not found");
            return null;
        }

        public static string TransformPassword(string pw)
        {
            if (pw != null && MPInternet.Enabled) {
                // ignore IP/hostname for password comparison
                int pos = pw.IndexOf('_');
                if (pos >= 0) {
                    // there is a password, use it (including the underscore)
                    pw = pw.Substring(pos);
                    //Debug.LogFormat("TryLocalMatchmaking: using \"{0}\" as passowrd", pw);
                } else {
                    pw = "EMPTY"; // without underscore, so no client could have sent it
                    //Debug.LogFormat("TryLocalMatchmaking: game with no password, using \"{0}\" internally", pw);
                }
            }
            return pw;
        }

        internal static IEnumerable<CodeInstruction> TranspileMatchmakingPassword(IEnumerable<CodeInstruction> codes)
        {
            var our_Method = AccessTools.Method(typeof(MPInternet), "TransformPassword");
            foreach (var code in codes)
            {
                // Loc 5 is the password, we modify it before it gets stored
                if (code.opcode == OpCodes.Stloc_S && ((LocalBuilder)code.operand).LocalIndex == 5) {
                    yield return new CodeInstruction(OpCodes.Call, our_Method);
                }
                yield return code;
            }
        }

        // the traget method for the harmony patch
        internal static MethodBase FindInternetMatchPasswordAddress()
        {
            var x = typeof(GameManager).Assembly.GetType("InternetMatch");
            if (x != null) {
                var m = AccessTools.Method(x, "FindPasswordAddress");
                if (m != null) {
                    return m;
                }
            }
            Debug.LogError("[Internet] InternetMatch.FindPasswordAddress: target method not found");
            return null;
        }
        internal static IEnumerable<CodeInstruction> TranspileFindPasswordAddress(IEnumerable<CodeInstruction> codes)
        {
            int state = 0;
            var our_Method = AccessTools.Method(typeof(MPInternet), "ResolveIPAddress");
            foreach (var code in codes)
            {
                if (state == 0 && code.opcode == OpCodes.Ldstr && ((string)code.operand) == "Invalid IP address or server name") {
                    state = 1;
                    yield return code;
                } else if (state == 1 && code.opcode == OpCodes.Ret) {
                    state = 2;
                    // omit this return, pop the return value from the stack again instead
                    yield return new CodeInstruction(OpCodes.Pop);
                } else if (state == 2 && code.opcode == OpCodes.Call && ((MemberInfo)code.operand).Name == "GetHostAddresses") {
                    state = 3;
                    // call our ResolveIPAddress instead of Dns.GetHostAddresses
                    yield return new CodeInstruction(OpCodes.Call, our_Method);
                } else {
                    yield return code;
                }
            }
        }

        // prevent exception with invalid JSON data
        internal static MethodBase FindMatchmakingDataCallback()
        {
            foreach (var x in typeof(NetworkMatch).GetNestedTypes(BindingFlags.NonPublic)) {
                if (x.Name.Contains("TryLocalMatchmaking"))
                {
                    var m = AccessTools.Method(x, "<>m__0");
                    if (m != null) {
                        return m;
                    }
                }
            }
            Debug.LogError("[Internet] HandleInvalidMatchmakingData: target method not found");
            return null;
        }

        internal static IEnumerable<CodeInstruction> TranspileSkipNullPlayerId(IEnumerable<CodeInstruction> instructions)
        {
            int state = 0;
            Label jumpTarget = new Label();
            LocalBuilder theVar = null;
            List<CodeInstruction> instructionsAfter = new List<CodeInstruction>();

            foreach (var code in instructions) {
                if (state == 0) {
                    // find Ldstr "PlayerId"
                    if (code.opcode == OpCodes.Ldstr && (string)code.operand == "PlayerId") {
                        state++;
                    }
                } else if (state == 1) {
                    // find the Stloc.s after the PlayerId was retrieved
                    if (code.opcode == OpCodes.Stloc_S) {
                        theVar = (LocalBuilder)code.operand;
                        state++;
                    }
                } else if (state == 2) {
                    // this is the first instruction we will put into instructionsAfter
                    state++;
                } else if (state == 3) {
                    // find Ldstr "private_initiator
                    if (code.opcode == OpCodes.Ldstr && (string)code.operand == "private_initiator") {
                        state++;
                    }
                } else if (state == 4) {
                    // the next Brtrue will contain the target label for the end of loop
                    // where the loop counter is incremented...
                    if (code.opcode == OpCodes.Brtrue) {
                        jumpTarget = (Label)code.operand;
                        state++;
                    }
                }
                if (state >= 3) {
                    instructionsAfter.Add(code);
                } else {
                    yield return code;
                }
            }
            if (state == 5) {
                // we stopped after the Stloc.s for the PlayerID;
                // check if it is null and jump to end of loop if so
                yield return new CodeInstruction(OpCodes.Ldloc_S, theVar);
                yield return new CodeInstruction(OpCodes.Brfalse, jumpTarget);
            } else {
                Debug.LogErrorFormat("[Internet] HandleInvalidMatchmakingData: transpiler failed at state {0}", state);
            }
            // emit the remaining instructions
            foreach (var code in instructionsAfter) {
                yield return code;
            }
        }
    }

    /*
    [HarmonyPatch]
    class MPInternetRecvInfo
    {
        static MethodBase TargetMethod()
        {
            return typeof(BroadcastState).GetNestedType("ReceivedPacketInfo", BindingFlags.NonPublic).GetConstructor(new [] { typeof(bool), typeof(IPEndPoint), typeof(byte[]) });
        }
        
        private static void Prefix()
        {
            Debug.Log("Received packet");
        }
    }
    */
}
