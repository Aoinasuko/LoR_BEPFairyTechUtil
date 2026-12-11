using System.Collections.Generic;
using System.Linq;
using UI;

namespace BEPFTU.CustomReceptionLine
{
    public static class ReceptionRoutes
    {
        public static IEnumerable<StageClassInfo> AvailableStages(UIInvitationPanel panel)
        {
            return Views(panel).SelectMany(view => view.line.PlayableStages());
        }

        public static bool CanSelect(UIInvitationPanel panel, StageClassInfo stage)
        {
            return stage != null && Views(panel).Any(view => view.line.CanPlayStage(view.line.IndexOf(stage)));
        }

        public static bool Select(UIInvitationPanel panel, StageClassInfo stage)
        {
            return stage != null && Views(panel).Any(view => view.TrySelect(stage));
        }

        private static IEnumerable<Story_Invitation> Views(UIInvitationPanel panel)
        {
            return panel.ActiveControl.GetComponents<Story_Invitation>().Where(view => view.AvailableForList);
        }
    }
}
