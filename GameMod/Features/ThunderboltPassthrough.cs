using HarmonyLib;
using Overload;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using System.Text;

namespace GameMod
{
	// Original Author: Tobias
	// Allows Thunderbolt projectiles to penetrate through ships
	class MPThunderboltPassthrough
	{

		public static bool isAllowed = false;

		private void MaybeExplode(bool damaged_something, Projectile proj)
		{
			bool enablePassthrough = proj.m_type == ProjPrefab.proj_thunderbolt && GameplayManager.IsMultiplayer && isAllowed;

			if (!enablePassthrough)
				proj.Explode(damaged_something);
		}

		internal static IEnumerable<CodeInstruction> TranspileOnTriggerEnter(IEnumerable<CodeInstruction> codes)
		{
			foreach (var code in codes)
			{
				if (code.opcode == OpCodes.Call && code.operand == AccessTools.Method(typeof(Projectile), "Explode"))
				{
					yield return new CodeInstruction(OpCodes.Ldarg_0);
					yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(MPThunderboltPassthrough), "MaybeExplode"));
					continue;
				}

				yield return code;
			}
		}

	}
}
