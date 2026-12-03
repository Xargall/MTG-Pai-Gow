using System.Collections.Generic;

namespace MtgPaiGow.Core
{
    public class Pack
    {
        public string SetCode { get; }
        public IReadOnlyList<Card> Cards { get; }

        public Pack(string setCode, IReadOnlyList<Card> cards)
        {
            SetCode = setCode;
            Cards = cards;
        }
    }
}
