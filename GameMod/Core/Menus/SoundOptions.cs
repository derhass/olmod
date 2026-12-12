using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using Overload;
using UnityEngine;

namespace GameMod {
    class Menus_UIElement_DrawSoundMenu
    {
        private const float ITEM_SPACING = 48f;

        private static void DrawMenuMusicOption(UIElement uie, ref Vector2 position)
        {
            position.y += ITEM_SPACING;
            uie.SelectAndDrawStringOptionItem(Loc.LS("MENU MUSIC"), position, 10, MenuMusic.ModeName(), MenuMusic.Tooltip());
        }

        private static void DrawAdditionalSoundOptions(UIElement uie, ref Vector2 position)
        {
            position.y += ITEM_SPACING;
            uie.SelectAndDrawStringOptionItem(Loc.LS("AUDIO BUFFER SIZE"), position, 12, AudioBuffer.SizeName(), Loc.LS("A SMALLER BUFFER PLAYS SOUNDS SOONER. USE A LARGER BUFFER IF THE SOUND CRACKLES"));
            position.y += ITEM_SPACING;
            uie.SelectAndDrawSliderItem("AUDIO TAUNT VOLUME", position, 5, MPAudioTaunts.AClient.audio_taunt_volume / 100f);
            position.y += ITEM_SPACING;
            uie.SelectAndDrawStringOptionItem(Loc.LS("AUDIO OCCLUSION STRENGTH"), position, 6, MPSoundOcclusion.GetMMSAudioOcclusionStrength(), Loc.LS("SOUND EFFECTS OUT OF LINE-OF-SIGHT WILL BE FILTERED DEPENDING ON DISTANCE"));
            position.y += ITEM_SPACING;
            uie.SelectAndDrawStringOptionItem(Loc.LS("DIRECTIONAL HOMING WARNINGS"), position, 7, MPDirectionalWarning.GetMMSDirectionalWarnings(), Loc.LS("PLAYS HOMING WARNINGS FROM THE DIRECTION OF THE INCOMING PROJECTILE"));
            position.y += ITEM_SPACING;
            uie.SelectAndDrawStringOptionItem(Loc.LS("DISTINCT MULTIPLAYER KILL SOUNDS"), position, 8, (MPSoundExt.mms_distinct_kill_sound ? "ON" : "OFF"), Loc.LS("PLAY A DISTINCT SOUND EFFECT FOR YOUR OWN KILLS IN MULTIPLAYER"));
            position.y += ITEM_SPACING;
            uie.SelectAndDrawItem("REINITIALIZE AUDIO DEVICE", position + Vector2.left * 175f, 9, false, 0.6f);
            uie.SelectAndDrawItem("AUDIO LATENCY TEST", position + Vector2.right * 175f, LatencyTest.SoundMenuSelection, false, 0.6f);
        }

        // First SelectAndDrawStringOptionItem() after "SPEAKER MODE" string, draw our menu
        internal static IEnumerable<CodeInstruction> TranspileSoundMenu(IEnumerable<CodeInstruction> codes)
        {
            int state = 0;
            int music_state = 0;
            foreach (var code in codes)
            {
                if (code.opcode == OpCodes.Ldc_R4 && (float)code.operand == 62f)
                {
                    code.operand = ITEM_SPACING; // adjusts the menu spacing to be slightly tighter
                }
                if (code.opcode == OpCodes.Ldc_R4 && (float)code.operand == 93f)
                {
                    code.operand = 250f; // offsets the menu up a bit for the extra options
                }
                if (code.opcode == OpCodes.Ldstr && (string)code.operand == "MUSIC VOLUME")
                    music_state = 1;

                if (music_state == 1 && code.opcode == OpCodes.Call && code.operand == AccessTools.Method(typeof(UIElement), "SelectAndDrawSliderItem"))
                {
                    music_state = 2;
                    yield return code;
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(OpCodes.Ldloca_S, 0);
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Menus_UIElement_DrawSoundMenu), "DrawMenuMusicOption"));
                    continue;
                }

                if (code.opcode == OpCodes.Ldstr && (string)code.operand == "SPEAKER MODE")
                    state = 1;

                if (state == 1 && code.opcode == OpCodes.Call && code.operand == AccessTools.Method(typeof(UIElement), "SelectAndDrawStringOptionItem"))
                {
                    state = 2;
                    yield return code;
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(OpCodes.Ldloca_S, 0);
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Menus_UIElement_DrawSoundMenu), "DrawAdditionalSoundOptions"));
                    continue;
                }
                yield return code;
            }
        }
    }

    /// <summary>
    /// https://github.com/overload-development-community/olmod/issues/148
    /// </summary>
    class Menus_MenuManager_SoundOptionsUpdate
    {
        private static void AdditionalSoundOptions(int menu_selection)
        {
            switch (menu_selection)
            {
                case 5:
                    MPAudioTaunts.AClient.audio_taunt_volume = UpdateVolume(MPAudioTaunts.AClient.audio_taunt_volume);
                    break;
                case 6:
                    MPSoundOcclusion.mms_audio_occlusion_strength = (MPSoundOcclusion.mms_audio_occlusion_strength + UIManager.m_select_dir) % 4;
                    if (MPSoundOcclusion.mms_audio_occlusion_strength < 0)
                    {
                        MPSoundOcclusion.mms_audio_occlusion_strength = 3;
                    }
                    MenuManager.PlaySelectSound(1f);
                    break;
                case 7:
                    MPDirectionalWarning.mms_directional_warnings = !MPDirectionalWarning.mms_directional_warnings;
                    MenuManager.PlaySelectSound(1f);
                    break;
                case 8:
                    MPSoundExt.mms_distinct_kill_sound = !MPSoundExt.mms_distinct_kill_sound;
                    MenuManager.PlaySelectSound(1f);
                    break;
                case 9:
                    AudioBuffer.ResetAudioDevice();
                    MenuManager.PlaySelectSound(1f);
                    break;
                case 10:
                    MenuMusic.CycleMode(UIManager.m_select_dir);
                    MenuManager.PlaySelectSound(1f);
                    break;
                case 12:
                    AudioBuffer.CycleSize(UIManager.m_select_dir);
                    MenuManager.PlaySelectSound(1f);
                    break;
                case LatencyTest.SoundMenuSelection:
                    LatencyTest.Open();
                    break;
            }
        }

        public static int UpdateVolume(int cur_volume)
        {
            if (!UIManager.m_menu_use_mouse)
            {
                MenuManager.PlayCycleSound(1f, (float)UIManager.m_select_dir);
                return MenuManager.AdjustVolume(UIManager.m_select_dir, cur_volume);
            }
            if (UIElement.SliderValid)
            {
                if (Input.GetMouseButtonDown(0))
                {
                    MenuManager.PlayCycleSound(1f, UIElement.SliderPos * 5f - 3f);
                }
                return (int)(UIElement.SliderPos * 100f);
            }
            return cur_volume;
        }

        // Handle menu selection just before MenuManager.UnReverseOption
        internal static IEnumerable<CodeInstruction> TranspileSoundOptionsUpdate(IEnumerable<CodeInstruction> codes)
        {
            foreach (var code in codes)
            {
                if (code.opcode == OpCodes.Call && code.operand == AccessTools.Method(typeof(MenuManager), "UnReverseOption"))
                {
                    yield return new CodeInstruction(OpCodes.Ldloc_1) { labels = code.labels };
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Menus_MenuManager_SoundOptionsUpdate), "AdditionalSoundOptions"));
                    code.labels = null;
                }
                yield return code;
            }
        }
    }
}
