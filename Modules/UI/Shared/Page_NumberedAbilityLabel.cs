using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace BEPKeywordSet
{
    // A label may share a line with another keyword or its own effect. Matches are
    // restricted to leading tags so references in the author's prose stay intact.
    internal sealed class Page_NumberedAbilityLabel
    {
        private readonly Regex keyword;
        private readonly bool keepTriggerGroups;
        internal static readonly Regex Metadata = new Regex(@"^(?:追憶|Reminiscence|択一|Choice|進化|Evolution|禁書|Banned|基礎威力|Base Power|対群|Group Combat)(?:[ \t　:：]|$)");

        internal Page_NumberedAbilityLabel(string names, bool keepTriggerGroups = false, bool hasTarget = false, bool signed = false)
        {
            this.keepTriggerGroups = keepTriggerGroups;
            string number = hasTarget ? "(?:[0-9０-９]+|[XＸ])" : "[0-9０-９]+";
            if (signed) number = "(?:[+＋−－-]?" + number + "|[XＸ])";
            string target = hasTarget ? @"(?:[ \t　]*[:：].*)?" : "";
            keyword = new Regex(@"^(?:" + names + @")(?:[ \t　]+" + number + ")?" + target + "$");
        }

        private string Rewrite(string text, string label, ref bool needsLabel, ref bool inGroup)
        {
            if (text.IndexOf('[') < 0) return text;
            var output = new StringBuilder(text.Length);
            for (int start = 0; start < text.Length;)
            {
                int newline = text.IndexOf('\n', start);
                int end = newline < 0 ? text.Length : newline;
                if (end > start && text[end - 1] == '\r') end--;
                int next = newline < 0 ? text.Length : newline + 1;
                int copied = start, cursor = SkipSpaces(text, start, end), before = output.Length;
                bool removed = false, kept = false;
                while (cursor < end && text[cursor] == '[')
                {
                    int close = EndOfTag(text, cursor, end);
                    if (close < 0) break;
                    string tag = text.Substring(cursor + 1, close - cursor - 1);
                    int after = SkipSpaces(text, close + 1, end);
                    if (keyword.IsMatch(tag))
                    {
                        output.Append(text, copied, cursor - copied);
                        if (needsLabel || (keepTriggerGroups && !inGroup))
                        {
                            output.Append(label);
                            copied = close + 1;
                            kept = true;
                        }
                        else
                        {
                            copied = after;
                            removed = true;
                        }
                        needsLabel = false;
                        inGroup = true;
                    }
                    else
                    {
                        kept = true;
                        // [On Use] starts another effect. [Choice] and [Reminiscence N]
                        // describe the page and leave the preceding trigger in force.
                        if (keepTriggerGroups && !Metadata.IsMatch(tag)) inGroup = false;
                    }
                    cursor = after;
                }
                if (removed && !kept && cursor == end) output.Length = before;
                else output.Append(text, copied, next - copied);
                start = next;
            }
            return output.ToString();
        }

        // A localized destination name can itself contain brackets, e.g. [Evolution 2: Dash [II]].
        internal static int EndOfTag(string text, int opening, int limit)
        {
            int depth = 1;
            for (int i = opening + 1; i < limit; i++)
            {
                if (text[i] == '[') depth++;
                else if (text[i] == ']' && --depth == 0) return i;
            }
            return -1;
        }

        private static int SkipSpaces(string text, int cursor, int end)
        {
            while (cursor < end && (text[cursor] == ' ' || text[cursor] == '\t' || text[cursor] == '　')) cursor++;
            return cursor;
        }

        internal string Apply(string text, string label, bool combined)
        {
            // Ruina uses an empty printed description as its signal to load the script text.
            if (string.IsNullOrEmpty(text)) return text;
            bool separateHeading = combined && !keepTriggerGroups;
            bool needsLabel = !separateHeading, inGroup = false;
            string body = Rewrite(text, label, ref needsLabel, ref inGroup);
            if (!separateHeading && !needsLabel) return body;
            return body.Length == 0 ? label : label + "\n" + body;
        }

        internal void Apply(List<string> rows, string label, bool combined)
        {
            bool separateHeading = combined && !keepTriggerGroups;
            bool needsLabel = !separateHeading, inGroup = false;
            for (int i = 0; i < rows.Count; i++)
            {
                if (string.IsNullOrEmpty(rows[i])) continue;
                string body = Rewrite(rows[i], label, ref needsLabel, ref inGroup);
                if (body.Length == 0) rows.RemoveAt(i--);
                else rows[i] = body;
            }
            if (separateHeading || needsLabel) rows.Insert(0, label);
        }
    }
}
