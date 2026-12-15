using System;
using System.Linq;
using GameSave;
using DeviceOfHermes;
using HarmonyLib;
using UnityEngine;

namespace BEPPageAppend
{
    // Ruina catches disk and projection exceptions and emits them via Debug.LogError.
    // Listen only while this request synchronously saves. Successful saves stay silent.
    internal sealed class CreationSaveLog
    {
        private readonly CreationDiagnostic attempt;
        private int errorCount;

        internal static CreationDiagnostic Attempt =>
            CompositionStore.ObserveSteamSave == null ? null : CreationDiagnostic.Current;

        private CreationSaveLog(CreationDiagnostic attempt) { this.attempt = attempt; }

        internal static CreationSaveLog Start()
        {
            var attempt = CreationDiagnostic.Current;
            if (attempt == null) return null;
            attempt.Stage("save", typeof(SaveManager), nameof(SaveManager.SavePlayData));
            var trace = new CreationSaveLog(attempt);
            try { Application.logMessageReceived += trace.Observe; }
            catch (Exception ex) { attempt.Detail("save.logListener", ex.Message); }
            return trace;
        }

        private void Observe(string message, string stack, LogType type)
        {
            if (attempt != CreationDiagnostic.Current || (type != LogType.Error && type != LogType.Exception) || errorCount >= 3 ||
                message == "--game save failed--" || message == "save failed") return;
            string observed = Limit(message, 4096) + (string.IsNullOrEmpty(stack) ? "" : "\n" + Limit(stack, 2048));
            attempt.Detail("save.observedUnityError." + (++errorCount), observed);
            // The game's catch block can erase the Exception object before our prefix runs.
            // Only include save methods actually named by the logged Mono or Unity stack frames.
            var frames = observed.Split('\n').Select(line => line.Trim()).ToArray();
            void IncludeFrame(Type declaringType, string method)
            {
                string name = declaringType.FullName;
                if (frames.Any(line => line.StartsWith("at " + name + "." + method + " (", StringComparison.Ordinal) ||
                    line.StartsWith(name + ":" + method + " (", StringComparison.Ordinal) ||
                    (line.StartsWith("at (wrapper ", StringComparison.Ordinal) && line.Contains("<" + name + "::" + method + ">("))))
                    attempt.RelatedCall(declaringType, method);
            }
            IncludeFrame(typeof(LibraryModel), nameof(LibraryModel.GetSaveData));
            IncludeFrame(typeof(SaveManager), nameof(SaveManager.SavePlayData));
            IncludeFrame(typeof(PlatformManager), nameof(PlatformManager.SavePlayData));
            IncludeFrame(typeof(PlatformCore_steam), nameof(PlatformCore_steam.SavePlayData));
        }

        private static string Limit(string value, int length) =>
            value == null || value.Length <= length ? value : value.Substring(0, length) + "…";

        internal void Finish(bool? managerResult, bool? steamResult)
        {
            try { Application.logMessageReceived -= Observe; }
            catch (Exception ex) { attempt.Detail("save.logListener", ex.Message); }
            if (managerResult == true && steamResult != false) return;
            attempt.Detail("SaveManager.SavePlayData.result", managerResult?.ToString() ?? "threw before returning");
            attempt.Detail("PlatformCore_steam.SavePlayData.callback", steamResult?.ToString() ?? "not observed");
            // The native disabled-save branch returns false without emitting any error.
            if (managerResult == false && !steamResult.HasValue)
            {
                try
                {
                    var field = typeof(SaveManager).Field("_saveEnable");
                    if (field != null) attempt.Detail("SaveManager._saveEnable", field.GetValue(Singleton<SaveManager>.Instance));
                }
                catch (Exception ex) { attempt.Detail("save.stateLookup", ex.Message); }
            }
        }
    }
}
