using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Xml.Schema;
using GameMod.ModsHandler;
using GameMod.VersionHandling;
using HarmonyLib;
using Overload;
using UnityEngine;

namespace GameMod.Core {
    public class GameMod
    {
        private static Version GameVersion;
        public static bool Modded = false;
        public static bool VREnabled = false;
        public static string ModsLoaded = "";

        public static void Initialize()
        {
            if (GameVersion != null)
            {
                Debug.LogError("[Init] Initialize called but olmod is already initialized");
                return;
            }

            VREnabled = FindArgVal("-vrmode", out var vrmode) && vrmode != "none";

            GameVersion = typeof(GameManager).Assembly.GetName().Version;
            Debug.Log("[Init] initializing " + OlmodVersion.FullVersionString + ", game " + GameVersion);
            Debug.Log("[Init] command line " + String.Join(" ", Environment.GetCommandLineArgs()));
            Config.Init();
            MPInternet.CheckInternetServer();
            FastStartup.ApplyTextureLimit();
            MainMenuRows.Add("DEMOS", Replay.DemosMenu.SEL_DEMOS_MAIN_MENU);
            MainMenuRows.Add("MODS", ModsHandler.Menu.SEL_MAIN_MENU_MODS);
            Harmony.DEBUG = FindArg("-harmonydebug");
            var harmony = new Harmony("olmod.olmod");
            try
            {
                FastStartup.PatchAll(harmony, Assembly.GetExecutingAssembly());
            }
            catch (Exception ex)
            {
                Debug.LogErrorFormat("[Init] initialization failed: {0}", ex);
            }
            Debug.Log("[Init] done initializing " + OlmodVersion.FullVersionString);

            Mods.LoadEnabled(harmony);

            if (Modded)
            {
                OlmodVersion.Modded = true; // Only display modded tag if you're playing modded.
            }

            if (FindArg("-poor-mans-profiler")) {
                PoorMansProfiler.Initialize(harmony);
            }

            MPSpawnExtensionVis.visualizing = FindArg("-spawnpoint-editor");
            if (MPSpawnExtensionVis.visualizing)
            {
                uConsole.RegisterCommand("export-spawns", "Exports spawnpoints from the editor to a .json file in the OLmod directory", new uConsole.DebugCommand(MPSpawnExtensionVis.Export));
            }

            uConsole.RegisterCommand("getval", "Gets the value of a specified variable -- \"getval [static class].[field]\" (classes can be nested to reach instance fields)", new uConsole.DebugCommand(GetVal));

            // sets the console activation character list (seperated by comma)
            if (FindArgVal("-console_key", out string consoleKey))
                if (!String.IsNullOrEmpty(consoleKey)){
                    global::GameMod.Console.ActivationChars = consoleKey.Split(',');
                }

            if (FindArg("-telemetry"))
                TelemetryMod.telemetry_enabled = true;

            if (FindArgVal("-telemetry-ip", out string ip_string)){
                if (!String.IsNullOrEmpty(ip_string))
                {
                    string[] ip_string_parts = ip_string.Split('.');
                    if (ip_string_parts.Length == 4)
                    {
                        bool valid = true;
                        for (int i = 0; i < 3; i++)
                            if (int.TryParse(ip_string_parts[i], out int value))
                                if (value < 0 | value > 255)
                                    valid = false;

                        if (valid)
                            TelemetryMod.telemetry_ip = ip_string;
                        else
                            Debug.LogWarning("[Telemetry] IP contains values outside the [0,255] range: " + ip_string);
                    }

                }
            }

            if (FindArgVal("-telemetry-port", out string port_string))
            {
                if (int.TryParse(port_string, out int port))
                    if (port >= 0 && port < 65535)
                        TelemetryMod.telemetry_port = port;
                    else
                        Debug.LogWarning("[Telemetry] port is outside the allowed [0,65534] range: " + port_string);
                else
                    Debug.LogWarning("[Telemetry] port is not a whole number: " + port_string);
            }
        }

        public static void GetVal()
        {
            string input = uConsole.GetString();

            if (input != null && input != "")
            {
                string[] substrings = input.Split('.');

                try
                {
                    Type type = AccessTools.TypeByName(substrings[0]);
                    if (type == null) { throw new Exception("Base static class doesn't exist"); }
                    FieldInfo field;
                    object val = null;

                    for (int i = 1; i < substrings.Length; i++)
                    {
                        field = AccessTools.Field(type, substrings[i]);
                        if (field != null)
                        {
                            val = field.GetValue(val);
                            type = field.FieldType;
                        }
                        else
                        {
                            throw new Exception("Unable to fetch specified field value (named wrong? spelling error? doesn't exist?)");
                        }
                    }
                    Debug.Log("GetVal: Field value is: " + val);
                } catch (Exception e) { Debug.Log("GetVal: Error checking value - " + e); }
            }
            else
            {
                Debug.Log("GetVal syntax is \"getval [static class].[field]\" (classes can be nested to reach instance fields)");
            }
        }
        
        public static bool FindArg(string arg)
        {
            return Array.IndexOf<string>(Environment.GetCommandLineArgs(), arg) >= 0;
        }

        public static bool FindArgVal(string arg, out string val)
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf<string>(args, arg);
            val = null;
            if (i < 0 || i + 1 >= args.Length)
                return false;
            val = args[i + 1];
            return true;
        }

    }

    static class ServerLocation
    {
        private const string OLMOD_COMPATIBILITY_TOKEN = "OLMOD 0.5.14";

        internal static bool ReportOlmodVersion(ref string __result)
        {
            __result = $"{OLMOD_COMPATIBILITY_TOKEN} ({OlmodVersion.FullVersionString.ToUpperInvariant()})";
            return false;
        }
    }

    // Remove annoying Tobii errors.
    static class TobiiErrors
    {
        internal static bool AllowLogError(object message)
        {
            return !(message is string msg && msg.StartsWith("Could not find any window with process id"));
        }
    }

    // Remove 10 FPS floor for the game time in multiplayer matches.
    static class MPGameTimeFloor
    {
        static float MaybeMin(float a, float b)
        {
            if (GameplayManager.IsMultiplayer)
            {
                return b;
            }

            return Mathf.Min(a, b);
        }

        internal static IEnumerable<CodeInstruction> TranspileGameManagerUpdate(IEnumerable<CodeInstruction> instructions)
        {
            var mpRemove10FPSFloor_MaybeMin_Method = AccessTools.Method(typeof(MPGameTimeFloor), "MaybeMin");

            var found = false;
            foreach (var code in instructions)
            {
                if (!found)
                {
                    if (code.opcode == OpCodes.Call && ((MethodInfo)code.operand).Name == "Min")
                    {
                        code.operand = mpRemove10FPSFloor_MaybeMin_Method;
                        found = true;
                    }
                }
                yield return code;
            }
        }
    }

    // Shenanigans.
    static class NiceWords
    {
        internal static bool AcceptExtraWords(string s, ref bool __result)
        {
            if ((new string[] { "shenanigans", "methinks", "goodnight" }).Contains(s.ToLower()))
            {
                __result = true;
                return false;
            }

            return true;
        }
    }
}
