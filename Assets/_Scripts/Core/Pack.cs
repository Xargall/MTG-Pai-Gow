using System.Collections.Generic;

namespace MtgPaiGow.Core
{
    public class Pack
    {
        public string SetCode { get; }
        public IReadOnlyList<Card> Cards { get; }

        /// <summary>The tokens of a booster, on top of its cards (design/tokens.md); a list of their own, because
        /// decks, rewards and Wonder Pick only deal with cards.</summary>
        public IReadOnlyList<Card> Tokens { get; }

        /// <summary>True for a Wonder Pick offer made of special cards only.</summary>
        public bool IsPromo { get; }

        public Pack(string setCode, IReadOnlyList<Card> cards, bool isPromo = false, IReadOnlyList<Card> tokens = null)
        {
            Tokens = tokens ?? new Card[0];
            IsPromo = isPromo;
            SetCode = setCode;
            Cards = cards;
        }
    }
}
