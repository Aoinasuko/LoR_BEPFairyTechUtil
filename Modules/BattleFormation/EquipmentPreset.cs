using System;
using System.Collections.Generic;
using System.Xml.Serialization;

namespace BEPSaveBattleFormation
{
    public sealed class PageRef
    {
        [XmlAttribute] public string Package = "";
        [XmlAttribute] public int Id;
        [XmlAttribute] public string FusionId;

        internal static PageRef From(LorId value) => new PageRef { Package = value.packageId, Id = value.id };
        internal static PageRef FromBook(BookModel book)
        {
            var page = From(book.BookId);
            page.FusionId = CompositionBridge.FusionId(book);
            return page;
        }
        internal LorId ToId() => new LorId(Package ?? "", Id);
    }

    public sealed class DeckPreset
    {
        public List<PageRef> Cards = new List<PageRef>();
    }

    public sealed class DonorPreset
    {
        public PageRef Book;
        public int Instance;
        public List<PageRef> Passives = new List<PageRef>();
    }

    public sealed class MemberPreset
    {
        public string Name;
        public PageRef Book;
        public int BookInstance;
        public bool DefaultBook;
        public bool FixedCharacter;
        public bool FixedDeck;
        public int CurrentDeck;
        public List<DeckPreset> Decks = new List<DeckPreset>();
        public List<DonorPreset> Donors = new List<DonorPreset>();
        public List<ExtendedDonor> Extended = new List<ExtendedDonor>();
    }
}
