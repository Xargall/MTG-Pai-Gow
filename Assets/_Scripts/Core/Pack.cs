using System.Collections.Generic;

namespace MtgPaiGow.Core
{
    public class Pack
    {
        public string SetCode { get; }
        public IReadOnlyList<Card> Cards { get; }

        /// <summary>True for a Wonder Pick offer made of special cards only.</summary>
        public bool IsPromo { get; }

        public Pack(string setCode, IReadOnlyList<Card> cards, bool isPromo = false)
        {
            IsPromo = isPromo;
            SetCode = setCode;
            Cards = cards;
        }
    }
}
