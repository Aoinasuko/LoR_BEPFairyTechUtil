using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UI;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BEPRaidBattle
{
    internal sealed class BattlePortraits : MonoBehaviour
    {
        private static BattlePortraits current;
        private UICharacterRenderer rendererUI;
        private readonly List<UICharacter> characters = new List<UICharacter>();
        private readonly List<Camera> cameras = new List<Camera>();
        private readonly List<RenderTexture> textures = new List<RenderTexture>();

        [HarmonyPatch(typeof(UICharacterRenderer), nameof(UICharacterRenderer.SetCharacter))]
        private static class EnsureCamera
        {
            private static void Prefix(UICharacterRenderer __instance, int index)
            {
                if (index < UICharacterRenderer.maxCharNum || !RaidBattle.Active) return;
                if (current == null || current.rendererUI != __instance)
                {
                    current = __instance.gameObject.AddComponent<BattlePortraits>();
                    current.rendererUI = __instance;
                }
                current.Ensure(index);
            }
        }

        private void Ensure(int index)
        {
            var template = rendererUI.cameraList[0];
            while (rendererUI.cameraList.Count <= index)
            {
                int slot = rendererUI.cameraList.Count;
                var camera = Object.Instantiate(template, template.transform.parent, false);
                camera.enabled = false;
                camera.name = "Raid Portrait " + slot;
                // The native renderer places the appearance at local x = 10 * index.
                camera.transform.localPosition = template.transform.localPosition + Vector3.right * (10f * slot);
                var texture = new RenderTexture(template.targetTexture.descriptor) { name = camera.name };
                camera.targetTexture = texture;
                cameras.Add(camera);
                textures.Add(texture);
                rendererUI.cameraList.Add(camera);
            }
            while (rendererUI.characterList.Count <= index)
            {
                var character = new UICharacter(null, null);
                characters.Add(character);
                rendererUI.characterList.Add(character);
            }
        }

        // Replace only the compiled 11-slot bounds check. All native skin-loading,
        // portrait sizing and third-party patches still run on the same methods.
        [HarmonyPatch]
        private static class PortraitLimit
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                var type = typeof(UICharacterRenderer);
                yield return AccessTools.Method(type, nameof(UICharacterRenderer.SetCharacter));
                yield return AccessTools.Method(type, nameof(UICharacterRenderer.GetRenderTextureByIndex));
                yield return AccessTools.Method(type, nameof(UICharacterRenderer.GetRenderTextureByIndexAndSize));
                yield return AccessTools.Method(type, nameof(UICharacterRenderer.GetUICharacterByIndex));
                yield return AccessTools.Method(type, nameof(UICharacterRenderer.Redraw));
            }

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                foreach (var instruction in instructions)
                {
                    if (instruction.LoadsConstant(UICharacterRenderer.maxCharNum))
                    {
                        instruction.opcode = OpCodes.Ldarg_0;
                        instruction.operand = null;
                        yield return instruction;
                        yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(BattlePortraits), nameof(Capacity)));
                    }
                    else yield return instruction;
                }
            }
        }

        private static int Capacity(UICharacterRenderer renderer)
        {
            return current != null && current.rendererUI == renderer && RaidBattle.Active
                ? Math.Min(renderer.cameraList.Count, renderer.characterList.Count)
                : UICharacterRenderer.maxCharNum;
        }

        internal static void EndRaid()
        {
            if (current != null && current.gameObject.activeInHierarchy)
                current.StartCoroutine(current.ReleaseAfterRender());
        }

        private IEnumerator ReleaseAfterRender()
        {
            // SetCharacter schedules RenderCam for the following frame.
            yield return null;
            yield return null;
            if (RaidBattle.Active || rendererUI == null) yield break;
            // Leave indices stable if another mod has appended its own slots.
            if (!IsOwnedTail(rendererUI.characterList, characters) || !IsOwnedTail(rendererUI.cameraList, cameras))
                yield break;
            foreach (var character in characters)
            {
                if (character.unitAppearance == null) continue;
                Object.Destroy(character.unitAppearance.gameObject);
                if (!string.IsNullOrEmpty(character.resName))
                    Singleton<AssetBundleManagerRemake>.Instance.ReleaseSdObject(character.resName);
            }
            rendererUI.characterList.RemoveRange(rendererUI.characterList.Count - characters.Count, characters.Count);
            rendererUI.cameraList.RemoveRange(rendererUI.cameraList.Count - cameras.Count, cameras.Count);
            foreach (var camera in cameras)
            {
                if (camera == null) continue;
                camera.targetTexture = null;
                Object.Destroy(camera.gameObject);
            }
            ReleaseTextures();
            cameras.Clear();
            characters.Clear();
        }

        private static bool IsOwnedTail<T>(List<T> slots, List<T> owned) where T : class
        {
            if (slots.Count < owned.Count) return false;
            for (int i = 0; i < owned.Count; i++)
                if (!ReferenceEquals(slots[slots.Count - owned.Count + i], owned[i])) return false;
            return true;
        }

        private void OnDestroy()
        {
            ReleaseTextures();
            if (current == this) current = null;
        }

        private void ReleaseTextures()
        {
            foreach (var texture in textures)
            {
                if (texture == null) continue;
                texture.Release();
                Object.Destroy(texture);
            }
            textures.Clear();
        }
    }
}
