using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace BEPKeywordSet
{
    internal static class PageInscription_Integration
    {
        private const string PatchId = "bep.fairytechutil.extrakeyword.pageappend";
        private static bool installed;

        internal static Type GetInscriptionType(this Assembly host, string name) =>
            host.GetType("BEPPageAppend." + name, throwOnError: true);

        internal static void Install()
        {
            if (installed || !BEPFTU.Base.Features.IsActive("PageAppend")) return;
            var host = AppDomain.CurrentDomain.GetAssemblies().Single(a => a.GetName().Name == "BEPFTU.PageAppend");
            var harmony = new Harmony(PatchId);
            try
            {
                PageInscription_Adapter.Install(harmony, host);
                PageInscription_Effects.Install(harmony, host);
                PageInscription_Effects.InstallLore(harmony, host);
                PageInscription_Ingredients.Install(harmony, host);
                PageInscription_WorkbenchPreview.Install(harmony, host);
                installed = true;
            }
            catch (Exception error)
            {
                foreach (var method in harmony.GetPatchedMethods().ToArray())
                    harmony.Unpatch(method, HarmonyPatchType.All, PatchId);
                Debug.LogWarning("[BEPKeywordSet] Page Inscription integration could not be loaded. " + error);
            }
        }
    }
}
