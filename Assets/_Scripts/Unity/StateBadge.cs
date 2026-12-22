using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MtgPaiGow.Client
{
    /// <summary>The situations the one shared state line can describe. Offline and Error are prepared, nothing sets them yet.</summary>
    public enum StateKind { None, Empty, DisabledCountdown, Offline, Error }

    /// <summary>
    /// One text line for "why can't I do this" states (empty stock with a countdown, later offline and error).
    /// Hidden while the state is None. Usage: <c>var badge = StateBadge.Create(parent, anchor, size); badge.Set(StateKind.DisabledCountdown, "Next in 5:12:30");</c>
    /// </summary>
    public class StateBadge : MonoBehaviour
    {
        private TMP_Text _text;

        /// <summary>Creates the badge as a centred text under <paramref name="parent"/>, hidden at first.</summary>
        public static StateBadge Create(RectTransform parent, Vector2 anchor, Vector2 size)
        {
            var text = MainMenu.AddText("State", parent, UiStyle.Caption, UiStyle.Text, anchor, size);
            var badge = text.gameObject.AddComponent<StateBadge>();
            badge._text = text;
            text.gameObject.SetActive(false);
            return badge;
        }

        /// <summary>Shows <paramref name="text"/> in the colour of the state; None hides the badge.</summary>
        public void Set(StateKind kind, string text)
        {
            _text.text = text;
            _text.color = kind == StateKind.Error ? UiStyle.Danger : kind == StateKind.Offline ? UiStyle.TextDim : UiStyle.Text;
            gameObject.SetActive(kind != StateKind.None);
        }

        /// <summary>Hides the badge.</summary>
        public void Clear() => gameObject.SetActive(false);
    }
}
