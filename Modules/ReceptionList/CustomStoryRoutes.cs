using System;
using System.Collections.Generic;
using System.Linq;
using UI;

namespace BEPFTU.ReceptionList
{
    // The map module is independently optional. Bind only an already-loaded assembly so
    // opening the list cannot activate a disabled feature through assembly resolution.
    internal static class CustomStoryRoutes
    {
        private static readonly Type Api = AppDomain.CurrentDomain.GetAssemblies()
            .FirstOrDefault(assembly => assembly.GetName().Name == "BEPFTU.CustomReceptionLine")
            ?.GetType("BEPFTU.CustomReceptionLine.ReceptionRoutes");
        private static readonly Func<UIInvitationPanel, IEnumerable<StageClassInfo>> Stages =
            Bind<Func<UIInvitationPanel, IEnumerable<StageClassInfo>>>("AvailableStages");
        private static readonly Func<UIInvitationPanel, StageClassInfo, bool> CanSelect =
            Bind<Func<UIInvitationPanel, StageClassInfo, bool>>("CanSelect");
        private static readonly Func<UIInvitationPanel, StageClassInfo, bool> Choose =
            Bind<Func<UIInvitationPanel, StageClassInfo, bool>>("Select");

        private static T Bind<T>(string name) where T : class
        {
            var method = Api?.GetMethod(name);
            return method == null ? null : (T)(object)Delegate.CreateDelegate(typeof(T), method);
        }

        internal static IEnumerable<StageClassInfo> AvailableStages(UIInvitationPanel panel) =>
            Stages?.Invoke(panel) ?? Enumerable.Empty<StageClassInfo>();
        internal static bool Owns(UIInvitationPanel panel, StageClassInfo stage) => CanSelect?.Invoke(panel, stage) == true;
        internal static bool Select(UIInvitationPanel panel, StageClassInfo stage) => Choose?.Invoke(panel, stage) == true;
    }
}
