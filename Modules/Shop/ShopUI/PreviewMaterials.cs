using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using DeviceOfHermes;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace BEPLibraryShop
{
    // Scope the native Card UI's material factories to the graphic copies we create.
    // A prefab may already reference a runtime material from the original library UI.
    // Only a new allocation is evidence that this preview owns the material.
    internal sealed class PreviewMaterials : MonoBehaviour
    {
        private static int scopes;

        internal static RectTransform Create(Transform parent, string name)
        {
            // Awake the scope before parenting, even if the destination is currently inactive.
            var holder = new GameObject(name, typeof(RectTransform), typeof(PreviewMaterials));
            var rect = (RectTransform)holder.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private void Awake() => scopes++;

        private void OnDestroy() => scopes--;

        private static Material Register(Material material, Component producer)
        {
            if (scopes == 0 && !PreviewMaterialOwner.HasAllocations) return material;
            var owner = producer.GetComponent<PreviewMaterialOwner>();
            if (!owner && InPreview(producer))
            {
                owner = producer.gameObject.AddComponent<PreviewMaterialOwner>();
                owner.GuaranteeTeardown();
            }
            if (owner) owner.Track(material);
            return material;
        }

        private static bool InPreview(Component producer)
        {
            if (scopes == 0) return false;
            // This Unity version's GetComponentInParent skips inactive parents.
            for (var parent = producer.transform; parent != null; parent = parent.parent)
                if (parent.GetComponent<PreviewMaterials>()) return true;
            return false;
        }

        [HarmonyPatch(typeof(TMP_SubMeshUI), nameof(TMP_SubMeshUI.GetModifiedMaterial))]
        private static class InactivePreviewSubmesh
        {
            // TMP releases its stencil, then its base OnDisable dirties the graphic and can
            // acquire a fresh stencil for an already invisible submesh. OnEnable recalculates it.
            private static bool Prefix(TMP_SubMeshUI __instance, Material baseMaterial, ref Material __result)
            {
                if (__instance.isActiveAndEnabled || !InPreview(__instance)) return true;
                __result = baseMaterial;
                return false;
            }
        }

        [HarmonyPatch(typeof(TMP_MaterialManager), nameof(TMP_MaterialManager.GetFallbackMaterial))]
        private static class PreviewFallback
        {
            private static void Postfix(Material sourceMaterial, Material __result) =>
                PreviewMaterialOwner.RetainFallback(sourceMaterial, __result);
        }

        [HarmonyPatch]
        private static class NativeAllocations
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                foreach (var type in new[] { typeof(_2dxFX_HSV), typeof(RefineHsv), typeof(_2dxFX_GrayScale) })
                {
                    yield return AccessTools.DeclaredMethod(type, "OnEnable");
                    yield return AccessTools.DeclaredMethod(type, "XUpdate");
                }
                yield return AccessTools.DeclaredMethod(typeof(TextMeshProMaterialSetter), "Awake");
                yield return AccessTools.DeclaredMethod(typeof(TextMeshProMaterialSetter), "InitMaterialProperty");
                yield return AccessTools.DeclaredMethod(typeof(TMP_Text), "CreateMaterialInstance");
                yield return AccessTools.DeclaredMethod(typeof(TMP_SubMeshUI), "CreateMaterialInstance");
                // TMP splits very long descriptions after exhausting a submesh's vertex indices.
                yield return AccessTools.DeclaredMethod(typeof(TextMeshProUGUI), "SetArraySizes");
            }

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var register = typeof(PreviewMaterials).Method(nameof(Register));
                foreach (var instruction in instructions)
                {
                    yield return instruction;
                    if (instruction.opcode != OpCodes.Newobj || !(instruction.operand is ConstructorInfo constructor) ||
                        constructor.DeclaringType != typeof(Material)) continue;
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(OpCodes.Call, register);
                }
            }
        }
    }

    internal sealed class PreviewMaterialOwner : MonoBehaviour
    {
        private static readonly Dictionary<Material, PreviewMaterialOwner> byMaterial =
            new Dictionary<Material, PreviewMaterialOwner>();
        internal static bool HasAllocations => byMaterial.Count != 0;
        private readonly List<Material> allocated = new List<Material>();
        private HashSet<Material> fallbacks;
        private PreviewMaterialOwner inactiveOwner;

        internal void Track(Material material)
        {
            allocated.Add(material);
            byMaterial.Add(material, this);
        }

        internal static void RetainFallback(Material source, Material fallback)
        {
            if (!HasAllocations || !byMaterial.TryGetValue(source, out var owner)) return;
            // Preferred-height calculations can create fallback presets without ever making a
            // submesh to release them. Hold one TMP reference for this preview's private preset.
            if (owner.fallbacks == null) owner.fallbacks = new HashSet<Material>();
            if (owner.fallbacks.Add(fallback))
                TMP_MaterialManager.AddFallbackMaterialReference(fallback);
        }

        internal void GuaranteeTeardown()
        {
            if (gameObject.activeInHierarchy) return;
            // A setter called on an inactive graphic can allocate before its first Awake.
            // Unity only dispatches OnDestroy to components that were active at least once.
            // Activate this listener before attaching it so it follows even a reparented graphic.
            var listener = new GameObject("BEPLibraryShop.MaterialCleanup", typeof(PreviewMaterialOwner));
            listener.GetComponent<PreviewMaterialOwner>().inactiveOwner = this;
            listener.transform.SetParent(transform, false);
        }

        private void Release()
        {
            if (allocated.Count == 0) return;
            if (fallbacks != null)
            {
                foreach (var material in fallbacks)
                    if (material) TMP_MaterialManager.ReleaseFallbackMaterial(material);
                fallbacks.Clear();
            }
            foreach (var material in allocated)
            {
                byMaterial.Remove(material);
                if (material) Destroy(material);
            }
            allocated.Clear();
        }

        private void OnDestroy()
        {
            Release();
            if (!ReferenceEquals(inactiveOwner, null)) inactiveOwner.Release();
        }
    }
}
