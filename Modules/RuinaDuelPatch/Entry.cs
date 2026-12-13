using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace BEPFTU.RuinaDuelPatch
{
    public sealed class Entry : ModInitializer
    {
        internal const string Id = Base.ModPaths.PackageId + ".ruinaduelpatch";
        internal const string Tag = "[BEPFTU.RuinaDuelPatch] ";
        private static bool scheduled;

        public override void OnInitializeMod()
        {
            if (scheduled) return;
            scheduled = true;
            // Ruina loads mod initializers in user-selected order. Wait until the
            // next Unity frame so both RuinaDuel and Hermes have registered types.
            var runner = new GameObject("BEPFTU.RuinaDuelPatch");
            UnityEngine.Object.DontDestroyOnLoad(runner);
            runner.AddComponent<Bootstrap>();
        }

        internal static void Install()
        {
            if (Bridge.Type("RuinaDuel.Battle.Composition") == null)
            {
                Debug.LogWarning(Tag + "RuinaDuel is selected but its assembly is unavailable.");
                return;
            }
            var harmony = new Harmony(Id);
            try
            {
                GeneratedPages.Install(harmony);
                Accessories.Install(harmony);
                Composition.Install(harmony);
                Extended.Install(harmony);
                Debug.Log(Tag + "Ready. " + Composition.Features);
            }
            catch (Exception e)
            {
                Debug.LogError(Tag + "Failed to install compatibility patches. " + e);
                harmony.UnpatchSelf();
                Singleton<Mod.ModContentManager>.Instance.AddErrorLog(Tag + e.GetBaseException().Message);
            }
        }
    }

    internal sealed class Bootstrap : MonoBehaviour
    {
        private void Start()
        {
            try { Entry.Install(); }
            finally { Destroy(gameObject); }
        }
    }

    // Do not load disabled features or bind the patch to a mod's install path.
    internal static class Bridge
    {
        private static readonly Dictionary<string, Type> types = new Dictionary<string, Type>();
        private static readonly Dictionary<(string, string), MethodInfo> methods =
            new Dictionary<(string, string), MethodInfo>();

        internal static Type Type(string fullName)
        {
            if (types.TryGetValue(fullName, out var type)) return type;
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                type = assembly.GetType(fullName, false);
                if (type != null) return types[fullName] = type;
            }
            return null;
        }

        internal static MethodInfo Method(string fullTypeName, string name)
        {
            var key = (fullTypeName, name);
            if (methods.TryGetValue(key, out var method)) return method;
            var type = Type(fullTypeName) ?? throw new TypeLoadException(fullTypeName);
            return methods[key] = AccessTools.DeclaredMethod(type, name)
                ?? throw new MissingMethodException(fullTypeName, name);
        }

        internal static T Bind<T>(string fullTypeName, string name) where T : Delegate =>
            (T)Method(fullTypeName, name).CreateDelegate(typeof(T));
    }
}
