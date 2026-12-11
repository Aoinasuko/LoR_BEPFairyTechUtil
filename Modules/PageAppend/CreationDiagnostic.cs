using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPPageAppend
{
    // A preview/commit can call into patched game methods, including synchronous save callbacks.
    // Keep the context on that call chain and only inspect Harmony or format cards on failure.
    internal sealed class CreationDiagnostic : IDisposable
    {
        [ThreadStatic] private static CreationDiagnostic current;
        [ThreadStatic] internal static int LastReportId;
        private static int sequence;
        internal static Action<string> Write = message => UnityEngine.Debug.LogError(message);
        internal static CreationDiagnostic Current => current;

        private readonly CreationDiagnostic parent;
        private readonly string operation;
        private readonly Dictionary<string, object> details = new Dictionary<string, object>();
        private readonly Queue<string> recent = new Queue<string>(5);
        private readonly List<(Type type, string method, Type[] parameters)> relatedCalls =
            new List<(Type, string, Type[])>();
        private DiceCardXmlInfo basis, material;
        private DiceEdit mode;
        private int baseDie, materialDie;
        private string stage = "begin", targetName;
        private Type targetType;
        private Type[] parameterTypes;
        private bool reported;

        private CreationDiagnostic(string operation)
        {
            parent = current;
            this.operation = operation;
            current = this;
            LastReportId = 0;
        }

        internal static CreationDiagnostic Begin(string operation, DiceCardXmlInfo basis = null,
            DiceCardXmlInfo material = null, DiceEdit mode = DiceEdit.None, int baseDie = -1, int materialDie = -1)
        {
            var attempt = new CreationDiagnostic(operation);
            attempt.Sources(basis, material, mode, baseDie, materialDie);
            return attempt;
        }

        public void Dispose() => current = parent;

        internal void Sources(DiceCardXmlInfo basis, DiceCardXmlInfo material, DiceEdit mode, int baseDie, int materialDie)
        {
            this.basis = basis;
            this.material = material;
            this.mode = mode;
            this.baseDie = baseDie;
            this.materialDie = materialDie;
        }

        internal void Stage(string stage, Type type = null, string method = null, params Type[] parameterTypes)
        {
            if (recent.Count == 5) recent.Dequeue();
            recent.Enqueue(stage);
            this.stage = stage;
            targetType = type;
            targetName = method;
            this.parameterTypes = parameterTypes;
        }

        internal void Detail(string key, object value) => details[key] = value;
        internal void RollbackError(string action, Exception error) => Detail("rollback error (" + action + ")", error);
        internal void RelatedCall(Type type, string method, params Type[] parameters) =>
            relatedCalls.Add((type, method, parameters));

        private static string CardDetails(DiceCardXmlInfo card, int die)
        {
            if (card == null) return "(missing)";
            var dice = card.DiceBehaviourList;
            // Read XML fields directly. Looking up a localized name can re-enter the mod that failed.
            string id = (string.IsNullOrEmpty(card.workshopID) ? "@origin" : card.workshopID) + ":" + card._id;
            var text = new StringBuilder(id).Append(" cost=").Append(card.Spec?.Cost.ToString() ?? "(missing)")
                .Append(" dice=").Append(dice?.Count.ToString() ?? "(missing)").Append(" pageScript=").Append(card.Script);
            if (!string.IsNullOrEmpty(card.workshopName))
                text.Append(" xmlName=").Append(card.workshopName.Replace('\n', ' ').Replace('\r', ' '));
            if (die >= 0 && dice != null && die < dice.Count) text.Append(" dieScript=").Append(dice[die]?.Script);
            return text.ToString();
        }

        internal void Report(string reason, Exception exception = null)
        {
            if (reported) return;
            reported = true;
            int id = Interlocked.Increment(ref sequence);
            var text = new StringBuilder("[PageAppend] [Creation #").Append(id).Append("] operation=").AppendLine(operation)
                .Append("stage=").AppendLine(stage).Append("reason=").AppendLine(reason);
            if (exception != null) text.Append("exception=").AppendLine(ExceptionText(exception));
            try
            {
                text.Append("base=").AppendLine(CardDetails(basis, mode == DiceEdit.None ? -1 : baseDie))
                    .Append("material=").AppendLine(CardDetails(material, mode == DiceEdit.None ? -1 : materialDie))
                    .Append("mode=").Append(mode);
                if (mode != DiceEdit.None)
                    text.Append(" baseDie=").Append((long)baseDie + 1).Append(" materialDie=").Append((long)materialDie + 1)
                        .Append(" (1-based)");
                text.Append(" saveSlot=").AppendLine(CompositionStore.ActiveSlot.ToString());
                foreach (var detail in details) text.Append(detail.Key).Append('=').AppendLine(
                    detail.Value is Exception error ? ExceptionText(error) : detail.Value?.ToString());
                text.Append("recent stages=").AppendLine(string.Join(" -> ", recent));
                AppendPatches(text, exception);
            }
            catch (Exception unavailable) { text.Append("Additional diagnostics unavailable: ").AppendLine(unavailable.Message); }
            // The diagnostic sink must never interrupt the caller or its inventory rollback.
            try { Write(text.ToString()); LastReportId = id; }
            catch (Exception) { LastReportId = 0; }
        }

        private static string ExceptionText(Exception error)
        {
            try { return error.ToString(); }
            catch (Exception) { return error.GetType().FullName + " (exception could not be formatted)"; }
        }

        private void AppendPatches(StringBuilder text, Exception error)
        {
            var targets = new HashSet<MethodBase>();
            var frames = new HashSet<MethodBase>();
            void IncludeTarget(Type type, string name, Type[] parameters)
            {
                // Never attribute a patch from a different overload to the attempted call.
                var matching = AccessTools.GetDeclaredMethods(type).Where(m => m.Name == name);
                if (parameters.Length > 0)
                    matching = matching.Where(m => m.GetParameters().Select(p => p.ParameterType).SequenceEqual(parameters));
                var candidates = matching.Take(2).ToArray();
                if (candidates.Length == 1) targets.Add(candidates[0]);
            }
            if (targetType != null && targetName != null)
            {
                text.Append("target=").Append(targetType.FullName).Append('.').AppendLine(targetName);
                IncludeTarget(targetType, targetName, parameterTypes);
            }
            foreach (var other in relatedCalls) IncludeTarget(other.type, other.method, other.parameters);
            void AddExceptionFrames(Exception cause)
            {
                for (; cause != null; cause = cause.InnerException)
                {
                    foreach (var frame in new StackTrace(cause, false).GetFrames() ?? Array.Empty<StackFrame>())
                    {
                        var method = frame.GetMethod();
                        if (method != null) frames.Add(method);
                        if (method?.DeclaringType != null) targets.Add(method);
                        else
                        {
                            // Mono may report only the dynamic replacement for a patched game method.
                            try
                            {
                                var replacement = Harmony.GetMethodFromStackframe(frame) as MethodInfo;
                                var original = replacement == null ? null : Harmony.GetOriginalMethod(replacement);
                                if (original != null) targets.Add(original);
                            }
                            catch (Exception) { /* Other frames and the explicit target remain available. */ }
                        }
                    }
                }
            }
            AddExceptionFrames(error);
            if (details.TryGetValue("save.exception", out var swallowed)) AddExceptionFrames(swallowed as Exception);
            text.AppendLine("Registered Harmony patches on the target or exception stack (registration alone does not establish cause):");
            int start = text.Length;
            foreach (var target in targets)
            {
                var patches = Harmony.GetPatchInfo(target);
                if (patches == null) continue;
                void Add(string kind, IEnumerable<Patch> list)
                {
                    foreach (var patch in list)
                    {
                        var method = patch.PatchMethod;
                        text.Append("  ").Append(target.DeclaringType?.FullName).Append("::").Append(target)
                            .Append(" <- ").Append(kind).Append(" owner=").Append(patch.owner)
                            .Append(" method=").Append(method.DeclaringType?.FullName).Append('.').Append(method.Name)
                            .Append(" assembly=").Append(method.Module.Assembly.GetName().Name)
                            .Append(" priority=").Append(patch.priority);
                        if (frames.Contains(method)) text.Append(" [on exception stack]");
                        text.AppendLine();
                    }
                }
                Add("Prefix", patches.Prefixes);
                Add("Postfix", patches.Postfixes);
                Add("Transpiler", patches.Transpilers);
                Add("Finalizer", patches.Finalizers);
                Add("ILManipulator", patches.ILManipulators);
            }
            if (start == text.Length) text.AppendLine("  (none found)");
        }
    }
}
