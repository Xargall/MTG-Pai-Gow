using System.Collections.Generic;
using System.Threading.Tasks;

namespace MtgPaiGow.Core
{
    // Where cards come from. Core only knows this interface; Unity supplies the real
    // implementation (Scryfall today, maybe our own backend later) without Core changing.
    public interface ICardSource
    {
        Task<IReadOnlyList<Card>> GetSetCardsAsync(string setCode);
    }
}
