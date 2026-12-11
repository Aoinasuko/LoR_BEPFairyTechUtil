using System;
using UnityEngine;

namespace BEPKeywordSet
{
    public sealed class ExtendedHand_Definition
    {
        private readonly string english, japanese, iconPath;
        public string Id { get; }
        public string Script { get; }
        internal Type ScriptType { get; }
        public bool CanPlay { get; }
        public bool CanChoose { get; }
        public bool CanIncinerate { get; }
        public Color Tint { get; }
        public string DisplayName => TextDataModel.CurrentLanguage == "jp" ? japanese : english;
        public Sprite Icon => ExtendedHand_Catalog.LoadIcon(iconPath) ?? ExtendedHand_Catalog.MenuIcon;

        internal ExtendedHand_Definition(string id, string english, string japanese, string iconPath,
            bool play, bool choose, bool incinerate, Color tint, string script, Type scriptType)
        {
            Id = id;
            Script = script;
            ScriptType = scriptType;
            this.english = english;
            this.japanese = japanese;
            this.iconPath = iconPath;
            CanPlay = play;
            CanChoose = choose;
            CanIncinerate = incinerate;
            Tint = tint;
        }
    }
}
