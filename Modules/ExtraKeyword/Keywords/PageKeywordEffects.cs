using System;

namespace BEPKeywordSet
{
    internal interface IPageKeyword
    {
        void Apply(Page_Keywords.PageFace face, LorId source, KeywordBinding entry);
    }

    public sealed class BEPExtraKeyword_Banned : BEPExtraKeyword_Base, IPageKeyword
    {
        void IPageKeyword.Apply(Page_Keywords.PageFace face, LorId source, KeywordBinding entry)
            => face.Banned = true;
    }

    public sealed class BEPExtraKeyword_Reminiscence : BEPExtraKeyword_Base, IPageKeyword
    {
        void IPageKeyword.Apply(Page_Keywords.PageFace face, LorId source, KeywordBinding entry)
            => face.Wait = entry.Number("Wait", 1);
    }

    public sealed class BEPExtraKeyword_GroupCombat : BEPExtraKeyword_Base, IPageKeyword
    {
        void IPageKeyword.Apply(Page_Keywords.PageFace face, LorId source, KeywordBinding entry)
            => face.GroupCount = entry.Number("Count", 1);
    }

    public sealed class BEPExtraKeyword_Choice : BEPExtraKeyword_Base, IPageKeyword
    {
        void IPageKeyword.Apply(Page_Keywords.PageFace face, LorId source, KeywordBinding entry)
            => face.Next = entry.Target(source);
    }

    public sealed class BEPExtraKeyword_Evolution : BEPExtraKeyword_Base, IPageKeyword
    {
        void IPageKeyword.Apply(Page_Keywords.PageFace face, LorId source, KeywordBinding entry)
            => face.Evolution = new Page_Keywords.Evolution_Definition(entry.Number("Uses", 1), entry.Target(source));
    }

    public sealed class BEPExtraKeyword_Incineration : BEPExtraKeyword_Base, IPageKeyword
    {
        void IPageKeyword.Apply(Page_Keywords.PageFace face, LorId source, KeywordBinding entry)
        {
            int cost = entry.Argument("Cost") == null ? 0 : entry.Number("Cost", 0);
            string script = entry.Argument("Script");
            face.Incineration = new Page_Keywords.Incineration_Definition(cost,
                string.IsNullOrEmpty(script) ? Array.Empty<string>() : new[] { script });
        }
    }
}
