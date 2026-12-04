using HarmonyLib;
using Overload;

namespace GameMod
{
    static class ServerPort
    {
        static int PortArg = 0;

        internal static bool ReadPortArg(){
            if (!Core.GameMod.FindArgVal("-port", out string arg) || !int.TryParse(arg, out int val))
                return false;
            PortArg = val;
            return true;
        }

        internal static void ApplyPortArg(ref int port)
        {
            if (port == 0)
                port = PortArg;
        }
    }
}
